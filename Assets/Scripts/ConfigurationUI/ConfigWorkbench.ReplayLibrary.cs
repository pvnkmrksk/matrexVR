using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private static string pendingReturnRecordingDir;
        private static int pendingReturnRecordingTab;

        private bool replayLibraryMode, libraryRunning;
        private int recordingDetailTab;
        private bool readmeRawMarkdownMode;
        private int libraryGeneration;
        private float libraryNextFreshnessCheck;
        private bool libraryFreshnessRunning;
        private string libraryDirectoryToken;
        private string libraryRoot, libraryCache, librarySelected, libraryMessage;
        private string[] libraryRoots;
        private readonly Dictionary<string, RecordingLibrary.Entry> libraryEntries = new Dictionary<string, RecordingLibrary.Entry>(StringComparer.Ordinal);
        private readonly HashSet<string> libraryExternal = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> libraryChecked = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<RecordingLibrary.Entry> libraryVisible = new List<RecordingLibrary.Entry>();

        private sealed class LibraryUpdate
        {
            public int Version;
            public List<RecordingLibrary.Entry> Initial;
            public RecordingLibrary.Entry Entry;
            public string Message;
            public bool Done;
            public bool FreshnessResult;
            public bool NeedsRefresh;
            public string DirectoryToken;
            public string SelectedDirectory;
        }

        private readonly ConcurrentQueue<LibraryUpdate> libraryUpdates = new ConcurrentQueue<LibraryUpdate>();
        private CancellationTokenSource libraryCancellation;
        private IVisualElementScheduledItem libraryPoll;
        private Task<string> libraryPicker;
        private int libraryPickerGeneration;
        private ListView libraryList;
        private ScrollView libraryDetails;
        private RecordingLibrary.Entry libraryDetailEntry;
        private string libraryDetailPath;
        private int libraryDetailRenderedTab = -1;
        private bool libraryDetailRenderedRawMode;
        private Label libraryState, libraryEmpty, libraryFinalizationState;
        private TextField librarySearch;
        private Button libraryBrowse, libraryRefresh;
        private Texture2D libraryThumbnail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPendingRecordingReturn()
        {
            pendingReturnRecordingDir = null;
            pendingReturnRecordingTab = 0;
        }

        internal static void RequestReturnToRecordings(string directoryPath, int tab = 0)
        {
            pendingReturnRecordingDir = directoryPath;
            pendingReturnRecordingTab = tab;
        }

        internal bool ConsumePendingReturnToRecordings(out string directoryPath, out int tab)
        {
            directoryPath = pendingReturnRecordingDir;
            tab = pendingReturnRecordingTab;
            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                pendingReturnRecordingDir = null;
                pendingReturnRecordingTab = 0;
                return false;
            }
            pendingReturnRecordingDir = null;
            pendingReturnRecordingTab = 0;
            return true;
        }

        internal void OpenRecordingsWithSelection(string directoryPath, int detailTab = 0)
        {
            recordingDetailTab = Mathf.Clamp(detailTab, 0, 2);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                try
                {
                    string canonical = RecordingLibrary.CanonicalDirectory(directoryPath);
                    librarySelected = canonical;
                    if (Directory.Exists(canonical))
                        libraryExternal.Add(canonical);
                }
                catch { }
            }
            ShowRecordingLibrary();
        }

        private void ClearLibraryThumbnail()
        {
            if (libraryThumbnail != null) Destroy(libraryThumbnail);
            libraryThumbnail = null;
        }

        private void AddLibraryThumbnail(RecordingLibrary.Entry entry, VisualElement target)
        {
            string thumbnail = Path.Combine(entry.DirectoryPath, "thumbnail.png");
            try
            {
                if (!File.Exists(thumbnail) || new FileInfo(thumbnail).Length > 2 * 1024 * 1024) return;
                byte[] bytes = File.ReadAllBytes(thumbnail);
                if (bytes.Length < 24 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71) return;
                long width = ((long)bytes[16] << 24) | ((long)bytes[17] << 16) | ((long)bytes[18] << 8) | bytes[19];
                long height = ((long)bytes[20] << 24) | ((long)bytes[21] << 16) | ((long)bytes[22] << 8) | bytes[23];
                if (width < 1 || height < 1 || width > 2048 || height > 2048 || width * height > 2 * 1024 * 1024) return;
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!texture.LoadImage(bytes, true)) { Destroy(texture); return; }
                libraryThumbnail = texture;
                var preview = new Image
                {
                    name = "recording-library-thumbnail",
                    image = texture,
                    scaleMode = ScaleMode.ScaleToFit,
                    tooltip = "First recorded stimulus frame saved in thumbnail.png."
                };
                preview.style.height = 148;
                preview.style.maxWidth = 320;
                preview.style.marginBottom = 10;
                target.Add(preview);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void LeaveRecordingLibrary()
        {
            replayLibraryMode = false;
            StopLibraryWork();
            libraryPoll?.Pause();
            ClearLibraryThumbnail();
        }

        private void StopLibraryWork()
        {
            libraryGeneration++;
            libraryChecked.Clear();
            libraryCancellation?.Cancel();
            libraryCancellation?.Dispose();
            libraryCancellation = null;
            libraryRunning = false;
            libraryFreshnessRunning = false;
        }

        private void ShowRecordingLibrary()
        {
            RequireApplied();
            CloseModal();
            StopLibraryWork();
            replayLibraryMode = true;
            homeMode = experimentIndexMode = metadataMode = jsonMode = advancedMode = false;
            selected = Workspace.Sequence;
            path.Clear();
            libraryRoot = RuntimePaths.RunDataRoot;
            libraryRoots = RuntimePaths.GetReplayLibraryRoots();
            libraryCache = Path.Combine(Application.temporaryCachePath, "MatrexRecordingLibrary");
            BuildNavigation();
            BuildContent();
            StartLibraryScan();
        }

        private void BuildRecordingLibrary()
        {
            var sheet = Resources.Load<StyleSheet>("ConfigurationUI/recording-library");
            if (sheet != null && !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
            WorkbenchTypography.Apply(body);

            body.Add(SessionLabel("Recordings & Dataset Replay", "title"));
            body.Add(SessionLabel("Inspect finalized runs, read self-documenting dataset guides, and launch read-only Same-Build Replay.", "studio-subtitle"));

            var tools = Row("recording-library-tools");
            tools.style.maxWidth = StyleKeyword.None;
            tools.style.width = Length.Percent(100);
            body.Add(tools);
            librarySearch = new TextField
            {
                name = "recording-library-search",
                tooltip = "Filter by study title, folder ID, animal ID, tracking backend, or recorded scene."
            };
            librarySearch.textEdition.placeholder = "Search recordings by study, animal ID, or date…";
            tools.Add(librarySearch);
            librarySearch.RegisterValueChangedCallback(_ => { RefreshLibraryRows(); RefreshLibraryDetails(force: true); RefreshLibraryFooter(); });

            libraryRefresh = StudioButton("Refresh", "loop", StartLibraryScan, "quiet");
            libraryRefresh.name = "recording-library-refresh";
            tools.Add(libraryRefresh);

            libraryBrowse = StudioButton("Browse Folder…", "file", BrowseLibraryFolder, "quiet");
            libraryBrowse.name = "recording-library-browse";
            tools.Add(libraryBrowse);

            libraryState = SessionLabel(libraryMessage ?? "Scanning local recordings…", "recording-library-state");
            libraryState.name = "recording-library-state";
            body.Add(libraryState);

            var split = Row("recording-library-split");
            split.style.alignItems = Align.Stretch;
            split.style.maxWidth = StyleKeyword.None;
            split.style.width = Length.Percent(100);
            body.Add(split);

            var local = new VisualElement();
            local.AddToClassList("recording-library-local");
            split.Add(local);
            local.Add(SessionLabel("SAVED SESSIONS", "apparatus-eyebrow"));
            string rootDirectory = libraryRoot ?? RuntimePaths.RunDataRoot;
            var location = SessionLabel(rootDirectory, "recording-library-root");
            location.name = "recording-library-root";
            location.tooltip = rootDirectory + "\nUse 'Browse Folder…' to inspect recordings stored elsewhere.";
            local.Add(location);

            if (libraryRoots?.Length > 1)
            {
                var previous = SessionLabel("Includes recordings from nearby MATREX builds", "recording-library-root");
                previous.tooltip = string.Join("\n", libraryRoots.Skip(1));
                local.Add(previous);
            }

            libraryEmpty = SessionLabel("No recordings found yet. Run an experiment or browse to a saved recording folder.", "recording-library-empty");
            local.Add(libraryEmpty);

            libraryList = new ListView(libraryVisible, 88, () => new VisualElement(), BindLibraryRow)
            {
                name = "recording-library-list",
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
            };
            libraryList.style.flexGrow = 1;
            local.Add(libraryList);
            libraryList.selectionChanged += selection =>
            {
                var entry = selection.OfType<RecordingLibrary.Entry>().FirstOrDefault();
                if (entry != null)
                {
                    librarySelected = entry.DirectoryPath;
                    RefreshLibraryDetails(force: true);
                    RefreshLibraryFooter();
                }
            };

            libraryDetailEntry = null;
            libraryDetailPath = null;
            libraryDetailRenderedTab = -1;
            libraryDetails = new ScrollView { name = "recording-library-details", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            libraryDetails.AddToClassList("recording-library-details");
            split.Add(libraryDetails);

            var external = WorkbenchComponents.AdvancedDisclosure("Open recording by folder path", false, name: "recording-library-external-path");
            external.style.maxWidth = StyleKeyword.None;
            var input = Row();
            external.Add(input);
            var folder = new TextField { name = "recording-library-folder-path", tooltip = "Paste a saved run or recording root directory path." };
            folder.textEdition.placeholder = "/path/to/RunData/20261205_120000";
            folder.style.flexGrow = 1;
            input.Add(folder);
            input.Add(StudioButton("Inspect folder", "file", () => InspectExternalFolder(folder.value), "quiet"));
            body.Add(external);

            RefreshLibraryRows();
            RefreshLibraryDetails(force: true);
            libraryPoll?.Pause();
            libraryPoll = root.schedule.Execute(PollRecordingLibrary).Every(100);
            RefreshLibraryFooter();
        }

        private void StartLibraryScan() => StartLibrarySearch(null);

        private void StartLibrarySearch(string browsedFolder)
        {
            if (!replayLibraryMode) return;
            StopLibraryWork();
            libraryCancellation = new CancellationTokenSource();
            var token = libraryCancellation.Token;
            int version = libraryGeneration;
            string cache = libraryCache, priority = librarySelected;
            libraryRoots = RuntimePaths.GetReplayLibraryRoots(libraryRoot);
            string[] roots = libraryRoots.Concat(libraryExternal).ToArray();
            libraryRunning = true;
            libraryMessage = browsedFolder == null ? "Scanning local recordings…" : "Finding recordings in the selected folder…";
            RefreshLibraryFooter();
            Task.Run(() =>
            {
                try
                {
                    string message = "Choose a saved run to inspect or replay.";
                    var entries = RecordingLibrary.Discover(roots, token).ToList();
                    string selectedDir = null;
                    if (browsedFolder != null)
                    {
                        if (entries.Any(entry => entry.DirectoryPath == browsedFolder)) selectedDir = browsedFolder;
                        else selectedDir = RecordingLibrary.Discover(browsedFolder, token).FirstOrDefault()?.DirectoryPath;
                        if (selectedDir == null) message = "No saved pose recordings found in the selected folder.";
                    }
                    libraryUpdates.Enqueue(new LibraryUpdate
                    {
                        Version = version,
                        Initial = entries,
                        DirectoryToken = LibraryDirectoryToken(roots),
                        SelectedDirectory = selectedDir
                    });
                    priority = selectedDir ?? priority;
                    foreach (var entry in entries.OrderBy(e => e.DirectoryPath == priority ? 0 : 1))
                    {
                        token.ThrowIfCancellationRequested();
                        libraryUpdates.Enqueue(new LibraryUpdate
                        {
                            Version = version,
                            Entry = entry.Error == null ? RecordingLibrary.Inspect(entry.DirectoryPath, cache, token, previewOnly: true) : entry
                        });
                    }
                    libraryUpdates.Enqueue(new LibraryUpdate { Version = version, Done = true, Message = message });
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    libraryUpdates.Enqueue(new LibraryUpdate { Version = version, Done = true, Message = "Library could not finish scanning: " + error.Message });
                }
            });
        }

        private void BrowseLibraryFolder()
        {
            if (libraryPicker != null) return;
            libraryPickerGeneration = libraryGeneration;
            libraryPicker = ReplayFolderPicker.ChooseLibraryAsync(librarySelected == null ? libraryRoot : Path.GetDirectoryName(librarySelected));
            RefreshLibraryFooter();
        }

        private void InspectExternalFolder(string directory)
        {
            if (!replayLibraryMode || string.IsNullOrWhiteSpace(directory)) return;
            string folder;
            try { folder = RecordingLibrary.CanonicalDirectory(directory.Trim().Trim('"')); }
            catch (ArgumentException error) { RefreshLibraryFooter(error.Message); return; }
            if (!Directory.Exists(folder)) { RefreshLibraryFooter("The selected folder is unavailable."); return; }
            libraryExternal.Add(folder);
            StartLibrarySearch(folder);
        }

        private void PollRecordingLibrary()
        {
            if(!replayLibraryMode)return;
            if(libraryPicker!=null&&libraryPicker.IsCompleted)
            {
                var picker=libraryPicker;libraryPicker=null;
                if(libraryPickerGeneration==libraryGeneration)
                {
                    if(picker.IsFaulted)libraryMessage=picker.Exception.GetBaseException().Message;
                    else if(!picker.IsCanceled&&!string.IsNullOrWhiteSpace(picker.Result))InspectExternalFolder(picker.Result);
                }
                RefreshLibraryFooter();
            }
            // Metadata arriving while a row is being clicked must not recycle it
            // before the pointer-up completes the selection.
            if(IsEditPointerHeld())return;bool changed=false;
            while(libraryUpdates.TryDequeue(out var update))
            {
                if(update.Version!=libraryGeneration)continue;
                if(update.FreshnessResult){libraryFreshnessRunning=false;if(update.NeedsRefresh){StartLibraryScan();return;}continue;}
                if(update.Initial!=null)
                {
                    libraryDirectoryToken=update.DirectoryToken;
                    if(update.SelectedDirectory!=null)librarySelected=update.SelectedDirectory;
                    var keep=new HashSet<string>(update.Initial.Select(e=>e.DirectoryPath),StringComparer.Ordinal);
                    foreach(string key in libraryEntries.Keys.Where(key=>!keep.Contains(key)).ToArray())libraryEntries.Remove(key);
                    foreach(var entry in update.Initial)if(!libraryEntries.ContainsKey(entry.DirectoryPath))libraryEntries[entry.DirectoryPath]=entry;
                }
                if(update.Entry!=null)
                {libraryChecked.Add(update.Entry.DirectoryPath);if(update.Entry.Omit)libraryEntries.Remove(update.Entry.DirectoryPath);else libraryEntries[update.Entry.DirectoryPath]=update.Entry;}
                if(update.Message!=null)libraryMessage=update.Message;if(update.Done)libraryRunning=false;changed=true;
            }
            if(changed){RefreshLibraryRows();RefreshLibraryDetails();RefreshLibraryFooter();}
            RefreshLibraryFooter();CheckLibraryFreshness();
        }

        private static string LibraryDirectoryToken(IEnumerable<string> roots)
        {
            return string.Join("\n", RecordingLibrary.DiscoveryDirectories(roots).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => p + "\t" + Directory.GetLastWriteTimeUtc(p).Ticks));
        }

        private void CheckLibraryFreshness()
        {
            if (libraryRunning || libraryFreshnessRunning || libraryPicker != null || Time.realtimeSinceStartup < libraryNextFreshnessCheck) return;
            libraryNextFreshnessCheck = Time.realtimeSinceStartup + 5;
            libraryFreshnessRunning = true;
            int version = libraryGeneration;
            string priorToken = libraryDirectoryToken;
            string[] roots = libraryRoots.Concat(libraryExternal).ToArray();
            var entries = libraryEntries.Values.Where(e => e.Indexed && e.FreshnessToken != null)
                .Select(e => Tuple.Create(e.DirectoryPath, e.FreshnessToken)).ToArray();
            Task.Run(() =>
            {
                bool refresh;
                try { refresh = LibraryDirectoryToken(roots) != priorToken || entries.Any(entry => RecordingLibrary.GetFreshnessToken(entry.Item1) != entry.Item2); }
                catch { refresh = true; }
                libraryUpdates.Enqueue(new LibraryUpdate { Version = version, FreshnessResult = true, NeedsRefresh = refresh });
            });
        }

        private void RefreshLibraryRows()
        {
            if (libraryList == null) return;
            string search = librarySearch?.value?.Trim() ?? "";
            libraryVisible.Clear();
            libraryVisible.AddRange(libraryEntries.Values.Where(entry => !entry.Omit && MatchesLibrarySearch(entry, search))
                .OrderByDescending(e => e.Id, StringComparer.Ordinal));
            libraryList.RefreshItems();
            int selectedIndex = libraryVisible.FindIndex(entry => entry.DirectoryPath == librarySelected);
            if (selectedIndex < 0 && libraryVisible.Count > 0)
            {
                selectedIndex = 0;
                librarySelected = libraryVisible[0].DirectoryPath;
            }
            if (selectedIndex >= 0) libraryList.SetSelectionWithoutNotify(new[] { selectedIndex });
            else libraryList.ClearSelection();
            RefreshLibraryEmptyState();
        }

        private void RefreshLibraryEmptyState()
        {
            if(libraryEmpty==null||libraryList==null)return;
            bool empty=libraryVisible.Count==0;
            libraryEmpty.text=libraryRunning?"Reading saved recordings…":!string.IsNullOrWhiteSpace(librarySearch?.value)?"No recordings match your search.":"No recordings found yet. Run an experiment or browse to a saved recording folder.";
            libraryEmpty.style.display=empty?DisplayStyle.Flex:DisplayStyle.None;
            // Hide ListView's built-in 'List is empty' placeholder during indexing.
            libraryList.style.display=empty?DisplayStyle.None:DisplayStyle.Flex;
        }

        private static bool MatchesLibrarySearch(RecordingLibrary.Entry entry, string search)
        {
            if (search.Length == 0) return true;
            string text = (entry.SearchText ?? "") + " " + LibraryHumanTitle(entry);
            return text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string LibraryHumanTitle(RecordingLibrary.Entry entry)
        {
            if (entry == null) return "Saved Recording";
            string expName = (string)entry.Summary?["metadata"]?["experimentName"];
            if (!string.IsNullOrWhiteSpace(expName) &&
                !string.Equals(expName, entry.Id, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(expName, "SequenceConfig", StringComparison.OrdinalIgnoreCase))
                return expName.Trim();

            string seqTitle = (string)entry.Summary?["metadata"]?["sequenceConfigTitle"];
            if (!string.IsNullOrWhiteSpace(seqTitle) &&
                !string.Equals(seqTitle, "SequenceConfig", StringComparison.OrdinalIgnoreCase))
                return seqTitle.Trim();

            if (!string.IsNullOrWhiteSpace(entry.Title) &&
                !string.Equals(entry.Title, entry.Id, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(entry.Title, "SequenceConfig", StringComparison.OrdinalIgnoreCase))
                return entry.Title.Trim();

            var firstBlockTitle = (entry.Summary?["metadata"]?["sequenceTitles"] as JArray)?.FirstOrDefault()?.ToString();
            if (!string.IsNullOrWhiteSpace(firstBlockTitle))
                return firstBlockTitle.Trim();

            var firstScene = (entry.Summary?["observed"]?["sceneNames"] as JArray)?.FirstOrDefault()?.ToString()
                ?? (entry.Summary?["metadata"]?["plannedSceneNames"] as JArray)?.FirstOrDefault()?.ToString();
            if (!string.IsNullOrWhiteSpace(firstScene))
                return ExperimentBlocks.HumanSceneName(firstScene) + " Session";

            return entry.Title ?? entry.Id ?? "Saved Recording";
        }

        private void BindLibraryRow(VisualElement holder, int index)
        {
            holder.Clear();
            var entry = libraryVisible[index];
            holder.AddToClassList("recording-library-row");
            holder.Add(SessionLabel(LibraryHumanTitle(entry), "recording-library-name"));
            holder.Add(SessionLabel(entry.DateLabel + " · " + entry.Id, "recording-library-date"));
            string detail = entry.Error != null
                ? "Unavailable · " + entry.Error
                : !entry.Indexed
                    ? "Indexing saved recording…"
                    : entry.ChangedDuringScan
                        ? "Recording changed during indexing · Refresh to retry"
                        : LibrarySpan(entry) + " · " + LibraryCycles(entry) + " · " + LibraryHumanScenes(entry);
            holder.Add(SessionLabel(detail, "recording-library-row-meta"));
            holder.tooltip = entry.DirectoryPath;
        }

        private bool LibrarySelectionFinishing
        {
            get
            {
                var recorder = MasterDataLogger.Instance;
                return recorder != null && RecordingLibrary.IsFinalizingRecording(librarySelected, recorder.directoryPath, recorder.IsFinalizing);
            }
        }

        private bool LibrarySelectionReady =>
            SelectedLibraryEntry?.CanReplay == true && libraryChecked.Contains(librarySelected) && libraryPicker == null && !LibrarySelectionFinishing;

        private RecordingLibrary.Entry SelectedLibraryEntry =>
            librarySelected != null && libraryEntries.TryGetValue(librarySelected, out var entry) ? entry : null;

        private static string LibraryFinalizationCaption(RecordingLibrary.Entry entry)
        {
            if(entry.Finalized)return "Finalized recording summary";
            if(entry.ChangedDuringScan)return "Changing recording · refresh before replay";
            if(entry.RecordingState=="error")return "Finalization reported an error · review the saved evidence";
            if(entry.RecordingState=="open")return "Recording summary is open · completion not established";
            if(entry.RecordingState=="finalized")return entry.PreviewOnly?"Recording finalized · preview uses the available files":"Recording finalized · summary reindexed from current files";
            return "Summary from recorded files · finalization not established";
        }

        private void RefreshLibraryDetails() => RefreshLibraryDetails(false);

        private void RefreshLibraryDetails(bool force)
        {
            if (libraryDetails == null) return;
            var entry = SelectedLibraryEntry;
            if (!force &&
                ReferenceEquals(libraryDetailEntry, entry) &&
                libraryDetailRenderedTab == recordingDetailTab &&
                libraryDetailRenderedRawMode == readmeRawMarkdownMode &&
                libraryDetails.childCount > 0)
                return;

            var state = entry != null && libraryDetailPath == entry.DirectoryPath && libraryDetailRenderedTab == recordingDetailTab
                ? WorkbenchViewState.Capture(libraryDetails)
                : null;

            libraryDetailEntry = entry;
            libraryDetailPath = entry?.DirectoryPath;
            libraryDetailRenderedTab = recordingDetailTab;
            libraryDetailRenderedRawMode = readmeRawMarkdownMode;
            libraryDetails.Clear();
            libraryFinalizationState = null;
            ClearLibraryThumbnail();

            if (entry == null)
            {
                libraryDetails.Add(SessionLabel("Select a recording from the list to inspect its summary and dataset documentation.", "recording-library-copy"));
                return;
            }

            // Hero Header with Immediate Replay + Plots + Copy Path Actions
            var heroRow = Row();
            heroRow.style.alignItems = Align.FlexStart;
            heroRow.style.justifyContent = Justify.SpaceBetween;
            heroRow.style.flexWrap = Wrap.Wrap;

            var titleStack = new VisualElement { style = { flexGrow = 1, flexBasis = 260, marginRight = 12 } };
            var detailTitle = SessionLabel(LibraryHumanTitle(entry), "recording-library-detail-title");
            detailTitle.name = "recording-detail-title";
            titleStack.Add(detailTitle);
            titleStack.Add(SessionLabel($"{entry.DateLabel}  ·  {entry.Id}", "recording-library-date"));
            heroRow.Add(titleStack);

            var heroActions = Row();
            heroActions.style.flexWrap = Wrap.Wrap;
            var copyPathBtn = StudioButton("Copy Path", "copy", () =>
            {
                GUIUtility.systemCopyBuffer = entry.DirectoryPath;
                RefreshLibraryFooter("Copied recording folder path to clipboard.");
            }, "quiet");
            copyPathBtn.tooltip = entry.DirectoryPath;
            heroActions.Add(copyPathBtn);

            if (entry.Indexed && entry.Error == null)
            {
                var plotsBtn = StudioButton("Trajectory Plots", "radio", () =>
                {
                    long origin = 0;
                    try { var archive = new ReplaySessionArchive(entry.DirectoryPath); origin = archive.OriginTicks; } catch { }
                    RecordedDashboardLink.Open(entry.DirectoryPath, origin);
                }, "quiet");
                plotsBtn.tooltip = "Open external interactive trajectory and heading analysis plots.";
                heroActions.Add(plotsBtn);
            }

            var heroReplayBtn = StudioButton("Replay Run", "play", OpenLibrarySelection, "primary");
            heroReplayBtn.name = "recording-detail-replay";
            heroReplayBtn.SetEnabled(LibrarySelectionReady);
            heroReplayBtn.tooltip = "Open read-only Same-Build Replay for this recording.";
            heroActions.Add(heroReplayBtn);
            heroRow.Add(heroActions);
            libraryDetails.Add(heroRow);

            if (entry.Error != null)
            {
                libraryDetails.Add(SessionLabel(entry.Error, "recording-library-warning"));
                return;
            }
            if (!entry.Indexed)
            {
                libraryDetails.Add(SessionLabel("Reading recorded metadata and pose rows. Original recording files are never modified.", "recording-library-copy"));
                return;
            }

            var summary = entry.Summary;
            var facts = Row("recording-library-facts");
            libraryDetails.Add(facts);
            AddLibraryFact(facts, "Recorded span", LibrarySpan(entry));
            AddLibraryFact(facts, "Sequence cycles", LibraryCycles(entry, false));
            AddLibraryFact(facts, "Observed rigs", JoinLibraryValues(summary?["observed"]?["rigIds"]));
            AddLibraryFact(facts, "Lifecycle", entry.Finalized || entry.RecordingState == "finalized" ? "Finalized" : (entry.RecordingState ?? "Indexed"));

            libraryFinalizationState = SessionLabel("Finishing recording… Waiting for remaining data and media files before replay.", "recording-library-warning");
            libraryFinalizationState.name = "recording-library-finalization";
            libraryFinalizationState.style.display = LibrarySelectionFinishing ? DisplayStyle.Flex : DisplayStyle.None;
            libraryDetails.Add(libraryFinalizationState);

            // 3 Full-Height Detail Tabs
            string readmeText = ReadDatasetReadmeText(entry);
            var tabBar = Row("settings-tabs");
            tabBar.AddToClassList("recording-detail-tabs");
            var tabDefs = new (int idx, string label, string icon)[]
            {
                (0, "Summary", "person"),
                (1, string.IsNullOrEmpty(readmeText) ? "Dataset Guide" : "Dataset Guide (README)", "file"),
                (2, "Files & Manifest", "code")
            };
            foreach (var td in tabDefs)
            {
                int tabIndex = td.idx;
                var tabBtn = StudioButton(td.label, td.icon, () =>
                {
                    recordingDetailTab = tabIndex;
                    RefreshLibraryDetails(force: true);
                }, recordingDetailTab == tabIndex ? "tab-active" : "quiet");
                tabBtn.name = "recording-tab-" + tabIndex;
                tabBar.Add(tabBtn);
            }
            libraryDetails.Add(tabBar);

            if (recordingDetailTab == 0)
            {
                BuildRecordingSummaryTab(entry, summary);
            }
            else if (recordingDetailTab == 1)
            {
                BuildRecordingReadmeTab(readmeText);
            }
            else
            {
                BuildRecordingFilesTab(entry, summary);
            }

            state?.Restore(libraryDetails, () => replayLibraryMode && ReferenceEquals(libraryDetailEntry, entry) && libraryDetailRenderedTab == recordingDetailTab);
        }

        private void BuildRecordingSummaryTab(RecordingLibrary.Entry entry, JToken summary)
        {
            AddLibraryThumbnail(entry, libraryDetails);
            libraryDetails.Add(SessionLabel(LibraryFinalizationCaption(entry), "recording-library-copy"));

            var contextCard = WorkbenchComponents.SectionCard("Executed Protocol & Scenes", null, "sequence", wide: true);
            contextCard.style.maxWidth = StyleKeyword.None;
            string paradigm = (string)summary?["metadata"]?["sequenceConfigTitle"];
            if (!string.IsNullOrWhiteSpace(paradigm))
                contextCard.Add(WorkbenchComponents.FormRow("Protocol", new Label(paradigm), compact: true));
            if (summary?["metadata"]?["sequenceTitles"] is JArray titles && titles.Count > 0)
                contextCard.Add(WorkbenchComponents.FormRow("Steps", new Label(JoinLibraryValues(titles)), compact: true));
            contextCard.Add(WorkbenchComponents.FormRow("Observed environments", new Label(LibraryHumanScenes(entry)), isLast: true, compact: true));
            libraryDetails.Add(contextCard);

            var animalCard = WorkbenchComponents.SectionCard("Animals & Tracking Inputs", null, "person", wide: true);
            animalCard.style.maxWidth = StyleKeyword.None;
            var animals = summary?["metadata"]?["configuredAnimals"] as JArray ?? new JArray();
            for (int i = 0; i < animals.Count; i++)
            {
                if (!(animals[i] is JObject animal)) continue;
                string vr = (string)animal["VR"] ?? ("VR" + (i + 1));
                string desc = LibraryOrUnknown(animal["AnimalID"], "ID unspecified") + "  ·  " + LibraryOrUnknown(animal["SpeciesName"], "species unspecified");
                animalCard.Add(WorkbenchComponents.FormRow(vr, new Label(desc), compact: true));
            }
            if (animals.Count == 0)
                animalCard.Add(SessionLabel("Animal metadata unavailable", "recording-library-copy"));

            animalCard.Add(WorkbenchComponents.FormRow("Tracking backend", new Label(JoinLibraryValues(summary?["metadata"]?["backends"], true)), compact: true));
            var presentations = summary?["observed"]?["presentationsByRig"] as JObject;
            if (presentations != null)
            {
                string presSummary = string.Join(" · ", presentations.Properties().Select(p => p.Name + ": " + p.Value));
                animalCard.Add(WorkbenchComponents.FormRow("Presentations", new Label(presSummary), isLast: true, compact: true));
            }
            libraryDetails.Add(animalCard);

            var warnings = summary?["warnings"] as JArray ?? new JArray();
            if (warnings.Count > 0)
            {
                var warnCard = WorkbenchComponents.SectionCard($"Diagnostics & Notes ({warnings.Count})", null, "settings", wide: true);
                warnCard.style.maxWidth = StyleKeyword.None;
                foreach (var w in warnings)
                    warnCard.Add(SessionLabel("• " + w, "recording-library-warning"));
                libraryDetails.Add(warnCard);
            }
        }

        private string ReadDatasetReadmeText(RecordingLibrary.Entry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.DirectoryPath)) return null;
            string readmePath = Path.Combine(entry.DirectoryPath, "README.md");
            try
            {
                if (!File.Exists(readmePath)) return null;
                var info = new FileInfo(readmePath);
                if (info.Length <= 0 || info.Length > 256 * 1024) return null;
                string text = File.ReadAllText(readmePath);
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private void BuildRecordingReadmeTab(string readmeText)
        {
            if (string.IsNullOrWhiteSpace(readmeText))
            {
                libraryDetails.Add(SessionLabel("No README.md file was found in this recording directory.", "recording-library-copy"));
                return;
            }

            var actionsBar = Row();
            actionsBar.style.justifyContent = Justify.SpaceBetween;
            actionsBar.style.marginBottom = 10;

            var viewSwitch = WorkbenchComponents.SegmentedControl(
                new[] { "Formatted Guide", "Raw Markdown" },
                readmeRawMarkdownMode ? 1 : 0,
                idx =>
                {
                    readmeRawMarkdownMode = idx == 1;
                    RefreshLibraryDetails(force: true);
                },
                "readme-view-mode");
            actionsBar.Add(viewSwitch);

            var copyBtn = StudioButton("Copy Markdown", "copy", () =>
            {
                GUIUtility.systemCopyBuffer = readmeText;
                RefreshLibraryFooter("Copied dataset README.md to clipboard.");
            }, "quiet");
            copyBtn.name = "copy-dataset-readme";
            copyBtn.tooltip = "Copy the complete self-documenting README.md Markdown text.";
            actionsBar.Add(copyBtn);
            libraryDetails.Add(actionsBar);

            if (readmeRawMarkdownMode)
            {
                var viewer = new TextField
                {
                    name = "recording-library-readme-viewer",
                    value = readmeText,
                    multiline = true,
                    isReadOnly = true,
                    verticalScrollerVisibility = ScrollerVisibility.Auto
                };
                viewer.AddToClassList("dataset-readme-viewer");
                viewer.style.maxHeight = StyleKeyword.None;
                viewer.style.minHeight = 420;
                libraryDetails.Add(viewer);
                return;
            }

            var guideHost = new VisualElement { name = "recording-library-readme" };
            BuildFormattedMarkdownReadme(guideHost, readmeText);
            libraryDetails.Add(guideHost);
        }

        private void BuildFormattedMarkdownReadme(VisualElement host, string markdown)
        {
            string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
            int i = 0;
            VisualElement activeCard = null;

            VisualElement EnsureCard(string heading, string sub = null)
            {
                activeCard = WorkbenchComponents.SectionCard(heading, sub, null, wide: true);
                activeCard.style.maxWidth = StyleKeyword.None;
                host.Add(activeCard);
                return activeCard;
            }

            while (i < lines.Length)
            {
                string rawLine = lines[i];
                string trimmed = rawLine.Trim();

                if (string.IsNullOrEmpty(trimmed))
                {
                    i++;
                    continue;
                }

                // Fenced code blocks
                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    string lang = trimmed.Substring(3).Trim();
                    var codeSb = new StringBuilder();
                    i++;
                    while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                    {
                        if (codeSb.Length > 0) codeSb.Append('\n');
                        codeSb.Append(lines[i]);
                        i++;
                    }
                    if (i < lines.Length) i++;

                    string codeText = codeSb.ToString();
                    var codeWrap = new VisualElement();
                    codeWrap.style.backgroundColor = new Color(.043f, .059f, .078f);
                    codeWrap.style.borderTopWidth = codeWrap.style.borderBottomWidth =
                        codeWrap.style.borderLeftWidth = codeWrap.style.borderRightWidth = 1;
                    codeWrap.style.borderTopColor = codeWrap.style.borderBottomColor =
                        codeWrap.style.borderLeftColor = codeWrap.style.borderRightColor = new Color(.16f, .22f, .29f);
                    codeWrap.style.borderTopLeftRadius = codeWrap.style.borderTopRightRadius =
                        codeWrap.style.borderBottomLeftRadius = codeWrap.style.borderBottomRightRadius = 7;
                    codeWrap.style.paddingLeft = codeWrap.style.paddingRight = 12;
                    codeWrap.style.paddingTop = codeWrap.style.paddingBottom = 10;
                    codeWrap.style.marginTop = 6;
                    codeWrap.style.marginBottom = 10;

                    var codeHead = Row();
                    codeHead.style.justifyContent = Justify.SpaceBetween;
                    codeHead.style.minHeight = 24;
                    codeHead.Add(SessionLabel(string.IsNullOrEmpty(lang) ? "CODE" : lang.ToUpperInvariant(), "apparatus-eyebrow"));
                    codeHead.Add(StudioButton("Copy snippet", "copy", () =>
                    {
                        GUIUtility.systemCopyBuffer = codeText;
                        RefreshLibraryFooter("Copied snippet to clipboard.");
                    }, "mini"));
                    codeWrap.Add(codeHead);

                    var codeLbl = new Label(codeText);
                    codeLbl.style.whiteSpace = WhiteSpace.Normal;
                    codeLbl.style.fontSize = 11;
                    codeLbl.style.color = new Color(.84f, .92f, .97f);
                    codeWrap.Add(codeLbl);
                    (activeCard ?? host).Add(codeWrap);
                    continue;
                }

                // Headings
                if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                {
                    var h1 = SessionLabel(CleanMarkdownInline(trimmed.Substring(2)), "ui-card-title");
                    h1.style.fontSize = 16;
                    h1.style.marginBottom = 6;
                    host.Add(h1);
                    i++;
                    continue;
                }
                if (trimmed.StartsWith("## ", StringComparison.Ordinal))
                {
                    EnsureCard(CleanMarkdownInline(trimmed.Substring(3)));
                    i++;
                    continue;
                }
                if (trimmed.StartsWith("### ", StringComparison.Ordinal))
                {
                    var sub = WorkbenchComponents.GroupEyebrow(CleanMarkdownInline(trimmed.Substring(4)));
                    (activeCard ?? EnsureCard("Details")).Add(sub);
                    i++;
                    continue;
                }

                // Markdown Pipe Tables -> Clean 2-col FormRows or Multi-column Table Rows!
                if (trimmed.StartsWith("|", StringComparison.Ordinal) && trimmed.EndsWith("|", StringComparison.Ordinal))
                {
                    var tableRows = new List<string[]>();
                    while (i < lines.Length)
                    {
                        string tLine = lines[i].Trim();
                        if (!tLine.StartsWith("|", StringComparison.Ordinal) || !tLine.EndsWith("|", StringComparison.Ordinal))
                            break;
                        string inner = tLine.Substring(1, Math.Max(0, tLine.Length - 2));
                        string[] cells = inner.Split('|').Select(c => c.Trim()).ToArray();
                        bool isSeparator = cells.All(c => Regex.IsMatch(c, @"^:?-{2,}:?$"));
                        if (!isSeparator)
                            tableRows.Add(cells);
                        i++;
                    }

                    if (tableRows.Count > 0)
                    {
                        var targetContainer = activeCard ?? EnsureCard("Summary");
                        int colCount = tableRows[0].Length;
                        bool isKeyValue = colCount == 2 &&
                            string.Equals(CleanMarkdownInline(tableRows[0][0]), "Field", StringComparison.OrdinalIgnoreCase);

                        int startRow = isKeyValue ? 1 : 0;
                        for (int r = startRow; r < tableRows.Count; r++)
                        {
                            var rowCells = tableRows[r];
                            bool lastRow = r == tableRows.Count - 1;
                            if (colCount == 2)
                            {
                                var valLbl = RichMarkdownLabel(rowCells[1]);
                                valLbl.style.maxWidth = StyleKeyword.None;
                                valLbl.style.flexShrink = 1;
                                valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
                                var fRow = WorkbenchComponents.FormRow(
                                    CleanMarkdownInline(rowCells[0]),
                                    valLbl,
                                    isLast: lastRow,
                                    compact: true);
                                fRow.style.maxWidth = StyleKeyword.None;
                                targetContainer.Add(fRow);
                            }
                            else
                            {
                                var gridRow = Row();
                                gridRow.style.alignItems = Align.FlexStart;
                                gridRow.style.paddingTop = gridRow.style.paddingBottom = 6;
                                if (!lastRow)
                                {
                                    gridRow.style.borderBottomWidth = 1;
                                    gridRow.style.borderBottomColor = new Color(.58f, .64f, .72f, r == 0 ? .22f : .10f);
                                }
                                for (int c = 0; c < rowCells.Length; c++)
                                {
                                    var cellLbl = r == 0
                                        ? SessionLabel(CleanMarkdownInline(rowCells[c]), "ui-form-label-desc")
                                        : RichMarkdownLabel(rowCells[c]);
                                    if (r == 0) cellLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                                    cellLbl.style.flexGrow = c == rowCells.Length - 1 ? 1.6f : 1f;
                                    cellLbl.style.flexBasis = 0;
                                    cellLbl.style.marginRight = c == rowCells.Length - 1 ? 0 : 10;
                                    gridRow.Add(cellLbl);
                                }
                                targetContainer.Add(gridRow);
                            }
                        }
                    }
                    continue;
                }

                // Bullet item or paragraph
                var target = activeCard ?? host;
                string itemText = trimmed.StartsWith("- ", StringComparison.Ordinal)
                    ? "•  " + trimmed.Substring(2)
                    : trimmed;
                var para = RichMarkdownLabel(itemText);
                para.style.marginTop = 2;
                para.style.marginBottom = 5;
                target.Add(para);
                i++;
            }
        }

        private static string CleanMarkdownInline(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("**", "").Replace("`", "").Replace("\\|", "|").Trim();
        }

        private static Label RichMarkdownLabel(string markdownSpan)
        {
            string escaped = (markdownSpan ?? "").Replace("\\|", "|").Replace("<", "‹").Replace(">", "›");
            escaped = Regex.Replace(escaped, @"\*\*(.+?)\*\*", "<b>$1</b>");
            escaped = Regex.Replace(escaped, @"`([^`]+)`", "<color=#99F6E4>$1</color>");
            var lbl = new Label(escaped) { enableRichText = true };
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.fontSize = 12;
            lbl.style.color = new Color(.84f, .89f, .94f);
            return lbl;
        }

        private void BuildRecordingFilesTab(RecordingLibrary.Entry entry, JToken summary)
        {
            var filesCard = WorkbenchComponents.SectionCard("Archived Files & Row Integrity", entry.DirectoryPath, "code", wide: true, name: "recording-library-files");
            filesCard.style.maxWidth = StyleKeyword.None;
            var fileList = (summary?["files"] as JArray ?? new JArray()).OfType<JObject>().ToList();
            for (int i = 0; i < fileList.Count; i++)
            {
                var file = fileList[i];
                string rel = (string)file["relativePath"] ?? "file";
                string role = (string)file["role"] ?? "artifact";
                string size = LibraryBytes((long?)file["bytes"] ?? 0);
                string rowsInfo = (bool?)file["rowsInspected"] == false
                    ? "binary / metadata artifact"
                    : $"{file["playableRows"]} playable · {file["rejectedRows"]} rejected · {file["excludedRows"]} excluded";
                var rightMeta = new Label($"{size}  ·  {rowsInfo}");
                rightMeta.AddToClassList("ui-form-label-desc");
                var row = WorkbenchComponents.FormRow(rel, rightMeta, $"Role: {role}", isLast: i == fileList.Count - 1, compact: true);
                row.style.maxWidth = StyleKeyword.None;
                filesCard.Add(row);
            }
            if (fileList.Count == 0)
                filesCard.Add(SessionLabel("File manifest entries are unavailable for this recording.", "recording-library-copy"));
            libraryDetails.Add(filesCard);

            var provCard = WorkbenchComponents.SectionCard("Timing & Provenance Notes", null, "settings", wide: true, name: "recording-library-evidence");
            provCard.style.maxWidth = StyleKeyword.None;
            provCard.Add(SessionLabel("Span is elapsed wall-clock time including acquisition gaps. Sequence cycles count distinct recorded CurrentTrial indices.", "recording-library-copy"));
            provCard.Add(SessionLabel("Planned scenes: " + JoinLibraryValues(summary?["metadata"]?["plannedSceneNames"]), "recording-library-copy"));
            libraryDetails.Add(provCard);
        }

        private void OpenLibrarySelection()
        {
            var entry = SelectedLibraryEntry;
            if (entry == null || !LibrarySelectionReady) return;
            RequireApplied();
            Workspace.SaveAll();
            EnsureMetadata();
            SaveMetadata();
            LeaveRecordingLibrary();
            ReplayController.OpenSession(entry.DirectoryPath);
        }

        private void RefreshLibraryFooter(string message = null)
        {
            if (!replayLibraryMode) return;
            if (message != null) libraryMessage = message;
            RefreshLibraryEmptyState();
            bool finishing = LibrarySelectionFinishing;
            string messageText = finishing
                ? "Finishing recording… This run will be playable as soon as writers drain. Other recordings can be opened now."
                : libraryMessage ?? "Choose a recording.";
            if (libraryState != null) libraryState.text = messageText;
            if (libraryFinalizationState != null) libraryFinalizationState.style.display = finishing ? DisplayStyle.Flex : DisplayStyle.None;
            if (status != null)
            {
                status.text = messageText;
                status.RemoveFromClassList("error");
                status.RemoveFromClassList("warning");
            }
            if (footerRunTarget != null) footerRunTarget.style.display = DisplayStyle.None;
            if (start != null)
            {
                var label = start.Q<Label>();
                if (label != null) label.text = "Replay selected";
                start.tooltip = "Save current setup and launch read-only Same-Build Replay for the selected recording.";
                start.SetEnabled(LibrarySelectionReady);
            }
            save?.SetEnabled(!rawPending && HasUnsavedChanges);
            undo?.SetEnabled(false);
            redo?.SetEnabled(false);
            libraryBrowse?.SetEnabled(libraryPicker == null);
            libraryRefresh?.SetEnabled(!libraryRunning && libraryPicker == null);
        }

        private void AddLibraryFact(VisualElement parent, string name, string value)
        {
            var box = new VisualElement();
            box.AddToClassList("recording-library-fact");
            box.Add(SessionLabel(name, "recording-library-date"));
            box.Add(SessionLabel(value, "recording-library-fact-value"));
            parent.Add(box);
        }

        private static string LibrarySpan(RecordingLibrary.Entry entry)
        {
            double? seconds = (double?)entry.Summary?["wallClockSpanSeconds"];
            return seconds.HasValue ? LibraryDuration(seconds.Value) : "Span unknown";
        }

        private static string LibraryDuration(double seconds)
        {
            var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return ((long)span.TotalHours).ToString("00", CultureInfo.InvariantCulture) + span.ToString(@"\:mm\:ss", CultureInfo.InvariantCulture);
        }

        private static string LibraryCycles(RecordingLibrary.Entry entry, bool suffix = true)
        {
            var value = entry.Summary?["observed"]?["sequenceCycleCount"];
            return value == null || value.Type == JTokenType.Null
                ? "Cycles unknown"
                : value + (suffix ? ((long?)value == 1 ? " sequence cycle" : " sequence cycles") : "");
        }

        private static string LibraryScenes(RecordingLibrary.Entry entry) =>
            JoinLibraryValues(entry.Summary?["observed"]?["sceneNames"]);

        private static string LibraryHumanScenes(RecordingLibrary.Entry entry)
        {
            var scenes = (entry.Summary?["observed"]?["sceneNames"] as JArray ?? new JArray())
                .Select(v => v.ToString())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(ExperimentBlocks.HumanSceneName)
                .Distinct()
                .ToArray();
            return scenes.Length == 0 ? "Unavailable" : string.Join(" · ", scenes);
        }

        private static string JoinLibraryValues(JToken values, bool backends = false)
        {
            var text = (values as JArray ?? new JArray())
                .Select(v => backends && TrackerBackend.TryParse(v.ToString(), out var mode) ? TrackerBackend.DisplayName(mode) : v.ToString())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToArray();
            return text.Length == 0 ? "Unavailable" : string.Join(" · ", text);
        }

        private static string LibraryOrUnknown(JToken value, string fallback) =>
            string.IsNullOrWhiteSpace(value?.ToString()) ? fallback : value.ToString();

        private static string LibraryBytes(long bytes) =>
            bytes >= 1024 * 1024
                ? (bytes / (1024d * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MiB"
                : (bytes / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " KiB";
    }
}
