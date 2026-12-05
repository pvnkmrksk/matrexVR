using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool replayLibraryMode,libraryRunning;
        private int libraryGeneration;
        private float libraryNextFreshnessCheck;
        private bool libraryFreshnessRunning;
        private string libraryDirectoryToken;
        private string libraryRoot,libraryCache,librarySelected,libraryMessage;
        private string[] libraryRoots;
        private readonly Dictionary<string,RecordingLibrary.Entry> libraryEntries=new Dictionary<string,RecordingLibrary.Entry>(StringComparer.Ordinal);
        private readonly HashSet<string> libraryExternal=new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> libraryChecked=new HashSet<string>(StringComparer.Ordinal);
        private readonly List<RecordingLibrary.Entry> libraryVisible=new List<RecordingLibrary.Entry>();
        private sealed class LibraryUpdate { public int Version;public List<RecordingLibrary.Entry> Initial;public RecordingLibrary.Entry Entry;public string Message;public bool Done;public bool FreshnessResult;public bool NeedsRefresh;public string DirectoryToken;public string SelectedDirectory; }
        private readonly ConcurrentQueue<LibraryUpdate> libraryUpdates=new ConcurrentQueue<LibraryUpdate>();
        private CancellationTokenSource libraryCancellation;
        private IVisualElementScheduledItem libraryPoll;
        private Task<string> libraryPicker;
        private int libraryPickerGeneration;
        private ListView libraryList;
        private ScrollView libraryDetails;
        private RecordingLibrary.Entry libraryDetailEntry;
        private string libraryDetailPath;
        private Label libraryState,libraryEmpty,libraryFinalizationState;
        private TextField librarySearch;
        private Button libraryBrowse,libraryRefresh;
        private Texture2D libraryThumbnail;
        private void ClearLibraryThumbnail()
        {if(libraryThumbnail!=null)Destroy(libraryThumbnail);libraryThumbnail=null;}
        private void AddLibraryThumbnail(RecordingLibrary.Entry entry)
        {
            string thumbnail=Path.Combine(entry.DirectoryPath,"thumbnail.png");
            try
            {
                if(!File.Exists(thumbnail)||new FileInfo(thumbnail).Length>2*1024*1024)return;
                byte[] bytes=File.ReadAllBytes(thumbnail);
                if(bytes.Length<24||bytes[0]!=137||bytes[1]!=80||bytes[2]!=78||bytes[3]!=71)return;
                // Bound PNG dimensions before decoding compressed pixel data.
                long width=((long)bytes[16]<<24)|((long)bytes[17]<<16)|((long)bytes[18]<<8)|bytes[19];
                long height=((long)bytes[20]<<24)|((long)bytes[21]<<16)|((long)bytes[22]<<8)|bytes[23];
                if(width<1||height<1||width>2048||height>2048||width*height>2*1024*1024)return;
                var texture=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!texture.LoadImage(bytes,true)){Destroy(texture);return;}
                libraryThumbnail=texture;
                var preview=new Image {name="recording-library-thumbnail",image=texture,scaleMode=ScaleMode.ScaleToFit,tooltip="First recorded stimulus view. This thumbnail is read from the saved run."};
                preview.style.height=160;preview.style.maxWidth=360;preview.style.marginBottom=12;libraryDetails.Add(preview);
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        private void LeaveRecordingLibrary()
        {
            replayLibraryMode=false;StopLibraryWork();libraryPoll?.Pause();ClearLibraryThumbnail();
        }
        private void StopLibraryWork()
        {libraryGeneration++;libraryChecked.Clear();libraryCancellation?.Cancel();libraryCancellation?.Dispose();libraryCancellation=null;libraryRunning=false;libraryFreshnessRunning=false;}
        private void ShowRecordingLibrary()
        {
            RequireApplied();CloseModal();StopLibraryWork();replayLibraryMode=true;homeMode=experimentIndexMode=metadataMode=jsonMode=advancedMode=false;
            selected=Workspace.Sequence;path.Clear();libraryRoot=RuntimePaths.RunDataRoot;
            libraryRoots=RuntimePaths.GetReplayLibraryRoots();
            libraryCache=Path.Combine(Application.temporaryCachePath,"MatrexRecordingLibrary");
            BuildNavigation();BuildContent();StartLibraryScan();
        }
        private void BuildRecordingLibrary()
        {
            var sheet=Resources.Load<StyleSheet>("ConfigurationUI/recording-library");if(sheet!=null&&!root.styleSheets.Contains(sheet))root.styleSheets.Add(sheet);
            body.Add(SessionLabel("Replay recordings","title"));
            body.Add(SessionLabel("Choose a local recording, review its saved context, and replay it. Browse opens a recording stored elsewhere.","studio-subtitle"));
            var tools=Row("recording-library-tools");body.Add(tools);
            librarySearch=new TextField {name="recording-library-search",tooltip="Filter recording names, IDs, animals, backends or recorded scenes."};librarySearch.textEdition.placeholder="Search recordings";tools.Add(librarySearch);
            librarySearch.RegisterValueChangedCallback(_=>{RefreshLibraryRows();RefreshLibraryDetails();RefreshLibraryFooter();});
            libraryRefresh=StudioButton("Refresh","loop",StartLibraryScan,"quiet");libraryRefresh.name="recording-library-refresh";tools.Add(libraryRefresh);
            libraryBrowse=StudioButton("Browse…","file",BrowseLibraryFolder,"quiet");libraryBrowse.name="recording-library-browse";tools.Add(libraryBrowse);
            var back=StudioButton("Back to Start","back",ShowSessionHome,"quiet");back.name="recording-library-back";tools.Add(back);
            libraryState=SessionLabel(libraryMessage??"Scanning local recordings…","recording-library-state");libraryState.name="recording-library-state";body.Add(libraryState);
            var split=Row("recording-library-split");split.style.alignItems=Align.FlexStart;body.Add(split);
            var local=new VisualElement();local.AddToClassList("recording-library-local");split.Add(local);
            local.Add(SessionLabel("RECORDINGS","apparatus-eyebrow"));
            string rootDirectory=libraryRoot??RuntimePaths.RunDataRoot;
            var location=SessionLabel(rootDirectory,"recording-library-root");location.name="recording-library-root";location.tooltip=rootDirectory+"\nBrowse opens a run or a recording folder elsewhere.";local.Add(location);
            if(libraryRoots?.Length>1)
            {
                var previous=SessionLabel("Also includes recordings from nearby MATREX builds","recording-library-root");
                previous.tooltip=string.Join("\n",libraryRoots.Skip(1));local.Add(previous);
            }
            libraryEmpty=SessionLabel("No recordings found yet. Start an experiment, or Browse to a saved run folder.","recording-library-empty");local.Add(libraryEmpty);
            libraryList=new ListView(libraryVisible,90,()=>new VisualElement(),BindLibraryRow){name="recording-library-list",selectionType=SelectionType.Single,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight};libraryList.style.flexGrow=1;local.Add(libraryList);
            libraryList.selectionChanged+=selection=>{var entry=selection.OfType<RecordingLibrary.Entry>().FirstOrDefault();if(entry!=null){librarySelected=entry.DirectoryPath;RefreshLibraryDetails();RefreshLibraryFooter();}};
            libraryDetailEntry=null;libraryDetailPath=null;
            libraryDetails=new ScrollView {name="recording-library-details",horizontalScrollerVisibility=ScrollerVisibility.Hidden};libraryDetails.AddToClassList("recording-library-details");split.Add(libraryDetails);
            var external=new Foldout {name="recording-library-external-path",text="Open an external folder path",value=false};body.Add(external);
            var input=Row();external.Add(input);var folder=new TextField {name="recording-library-folder-path",tooltip="Paste a saved run or recording library folder path."};folder.style.flexGrow=1;input.Add(folder);
            input.Add(StudioButton("Inspect folder","file",()=>InspectExternalFolder(folder.value),"quiet"));
            RefreshLibraryRows();RefreshLibraryDetails();
            libraryPoll?.Pause();libraryPoll=root.schedule.Execute(PollRecordingLibrary).Every(100);
            RefreshLibraryFooter();
        }
        private void StartLibraryScan()=> StartLibrarySearch(null);
        private void StartLibrarySearch(string browsedFolder)
        {
            if(!replayLibraryMode)return;StopLibraryWork();libraryCancellation=new CancellationTokenSource();var token=libraryCancellation.Token;int version=libraryGeneration;
            string cache=libraryCache,priority=librarySelected;
            libraryRoots=RuntimePaths.GetReplayLibraryRoots(libraryRoot);
            string[] roots=libraryRoots.Concat(libraryExternal).ToArray();
            libraryRunning=true;libraryMessage=browsedFolder==null?"Scanning local recordings…":"Finding recordings in the selected folder…";RefreshLibraryFooter();
            Task.Run(()=>{
                try
                {
                    string message="Choose a saved run to replay.";
                    var entries = RecordingLibrary.Discover(roots, token).ToList();
                    string selected = null;
                    if (browsedFolder != null)
                    {
                        if(entries.Any(entry=>entry.DirectoryPath==browsedFolder)) selected=browsedFolder;
                        else selected=RecordingLibrary.Discover(browsedFolder,token).FirstOrDefault()?.DirectoryPath;
                        if(selected==null) message="No saved pose recordings found in the selected folder.";
                    }
                    libraryUpdates.Enqueue(new LibraryUpdate{Version=version,Initial=entries,DirectoryToken=LibraryDirectoryToken(roots),SelectedDirectory=selected});
                    priority=selected??priority;
                    foreach(var entry in entries.OrderBy(e=>e.DirectoryPath==priority?0:1))
                    {
                        token.ThrowIfCancellationRequested();
                        libraryUpdates.Enqueue(new LibraryUpdate{Version=version,Entry=entry.Error==null?RecordingLibrary.Inspect(entry.DirectoryPath,cache,token,previewOnly:true):entry});
                    }
                    libraryUpdates.Enqueue(new LibraryUpdate{Version=version,Done=true,Message=message});
                }
                catch(OperationCanceledException){}
                catch(Exception error){libraryUpdates.Enqueue(new LibraryUpdate{Version=version,Done=true,Message="Library could not finish scanning: "+error.Message});}
            });
        }
        private void BrowseLibraryFolder()
        {
            if(libraryPicker!=null)return;libraryPickerGeneration=libraryGeneration;
            libraryPicker=ReplayFolderPicker.ChooseLibraryAsync(librarySelected==null?libraryRoot:Path.GetDirectoryName(librarySelected));RefreshLibraryFooter();
        }
        private void InspectExternalFolder(string directory)
        {
            if(!replayLibraryMode||string.IsNullOrWhiteSpace(directory))return;
            string folder;
            try { folder=RecordingLibrary.CanonicalDirectory(directory.Trim().Trim('"')); }
            catch(ArgumentException error){RefreshLibraryFooter(error.Message);return;}
            if(!Directory.Exists(folder)){RefreshLibraryFooter("The selected folder is unavailable.");return;}
            libraryExternal.Add(folder);StartLibrarySearch(folder);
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
            return string.Join("\n",RecordingLibrary.DiscoveryDirectories(roots).OrderBy(p=>p,StringComparer.Ordinal)
                .Select(p=>p+"\t"+Directory.GetLastWriteTimeUtc(p).Ticks));
        }
        private void CheckLibraryFreshness()
        {
            if(libraryRunning||libraryFreshnessRunning||libraryPicker!=null||Time.realtimeSinceStartup<libraryNextFreshnessCheck)return;
            libraryNextFreshnessCheck=Time.realtimeSinceStartup+5;libraryFreshnessRunning=true;
            int version=libraryGeneration;string priorToken=libraryDirectoryToken;string[] roots=libraryRoots.Concat(libraryExternal).ToArray();
            var entries=libraryEntries.Values.Where(e=>e.Indexed&&e.FreshnessToken!=null).Select(e=>Tuple.Create(e.DirectoryPath,e.FreshnessToken)).ToArray();
            Task.Run(()=>{
                bool refresh;
                try{refresh=LibraryDirectoryToken(roots)!=priorToken||entries.Any(entry=>RecordingLibrary.GetFreshnessToken(entry.Item1)!=entry.Item2);}
                catch{refresh=true;}
                libraryUpdates.Enqueue(new LibraryUpdate{Version=version,FreshnessResult=true,NeedsRefresh=refresh});
            });
        }
        private void RefreshLibraryRows()
        {
            if(libraryList==null)return;string search=librarySearch?.value?.Trim()??"";
            libraryVisible.Clear();libraryVisible.AddRange(libraryEntries.Values.Where(entry=>!entry.Omit&&MatchesLibrarySearch(entry,search)).OrderByDescending(e=>e.Id,StringComparer.Ordinal));
            libraryList.RefreshItems();int selectedIndex=libraryVisible.FindIndex(entry=>entry.DirectoryPath==librarySelected);
            if(selectedIndex<0&&libraryVisible.Count>0){selectedIndex=0;librarySelected=libraryVisible[0].DirectoryPath;}
            if(selectedIndex>=0)libraryList.SetSelectionWithoutNotify(new[]{selectedIndex});else libraryList.ClearSelection();
            RefreshLibraryEmptyState();
        }
        private void RefreshLibraryEmptyState()
        {
            if(libraryEmpty==null||libraryList==null)return;
            bool empty=libraryVisible.Count==0;
            libraryEmpty.text=libraryRunning?"Reading saved recordings…":!string.IsNullOrWhiteSpace(librarySearch?.value)?"No recordings match your search.":"No recordings found yet. Start an experiment, or Browse to a saved run folder.";
            libraryEmpty.style.display=empty?DisplayStyle.Flex:DisplayStyle.None;
            // Hide ListView's built-in 'List is empty' placeholder during indexing.
            libraryList.style.display=empty?DisplayStyle.None:DisplayStyle.Flex;
        }
        private static bool MatchesLibrarySearch(RecordingLibrary.Entry entry,string search)
        {
            if(search.Length==0)return true;
            string text=entry.SearchText;
            return text.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;
        }
        private void BindLibraryRow(VisualElement holder,int index)
        {
            holder.Clear();var entry=libraryVisible[index];holder.AddToClassList("recording-library-row");
            holder.Add(SessionLabel(entry.Title,"recording-library-name"));holder.Add(SessionLabel(entry.DateLabel+" · "+entry.Id,"recording-library-date"));
            string detail=entry.Error!=null?"Unavailable · "+entry.Error:!entry.Indexed?"Indexing saved recording…":entry.ChangedDuringScan?"Recording changed during indexing · Refresh to retry":LibrarySpan(entry)+" · "+LibraryCycles(entry)+" · "+LibraryScenes(entry);
            holder.Add(SessionLabel(detail,"recording-library-row-meta"));holder.tooltip=entry.DirectoryPath;
        }
        private bool LibrarySelectionFinishing
        {
            get{var recorder=MasterDataLogger.Instance;return recorder!=null&&RecordingLibrary.IsFinalizingRecording(librarySelected,recorder.directoryPath,recorder.IsFinalizing);}
        }
        private bool LibrarySelectionReady => SelectedLibraryEntry?.CanReplay==true&&libraryChecked.Contains(librarySelected)&&libraryPicker==null&&!LibrarySelectionFinishing;
        private RecordingLibrary.Entry SelectedLibraryEntry => librarySelected!=null&&libraryEntries.TryGetValue(librarySelected,out var entry)?entry:null;
        private static string LibraryFinalizationCaption(RecordingLibrary.Entry entry)
        {
            if(entry.Finalized)return "Finalized recording summary";
            if(entry.ChangedDuringScan)return "Changing recording · refresh before replay";
            if(entry.RecordingState=="error")return "Finalization reported an error · review the saved evidence";
            if(entry.RecordingState=="open")return "Recording summary is open · completion not established";
            if(entry.RecordingState=="finalized")return entry.PreviewOnly?"Recording finalized · preview uses the available files":"Recording finalized · summary reindexed from current files";
            return "Summary from recorded files · finalization not established";
        }
        private void RefreshLibraryDetails()
        {
            if(libraryDetails==null)return;var entry=SelectedLibraryEntry;
            if(ReferenceEquals(libraryDetailEntry,entry)&&libraryDetails.childCount>0)return;
            var state=entry!=null&&libraryDetailPath==entry.DirectoryPath?WorkbenchViewState.Capture(libraryDetails):null;
            libraryDetailEntry=entry;libraryDetailPath=entry?.DirectoryPath;libraryDetails.Clear();libraryFinalizationState=null;ClearLibraryThumbnail();
            if(entry==null){libraryDetails.Add(SessionLabel("Select a recording","recording-library-name"));return;}
            libraryDetails.Add(SessionLabel(entry.Title,"recording-library-detail-title"));libraryDetails.Add(SessionLabel(entry.DateLabel+" · "+entry.Id,"recording-library-date"));
            AddLibraryThumbnail(entry);
            if(entry.Error!=null){libraryDetails.Add(SessionLabel(entry.Error,"recording-library-warning"));return;}
            if(!entry.Indexed){libraryDetails.Add(SessionLabel("Reading recorded metadata and pose rows. Your experiment files are not changed.","recording-library-copy"));return;}
            var summary=entry.Summary;var facts=Row("recording-library-facts");libraryDetails.Add(facts);
            string paradigm=(string)summary?["metadata"]?["sequenceConfigTitle"];
            if(!string.IsNullOrWhiteSpace(paradigm))libraryDetails.Add(SessionLabel("Paradigm · "+paradigm,"recording-library-copy"));
            if(summary?["metadata"]?["sequenceTitles"] is JArray titles&&titles.Count>0)
                libraryDetails.Add(SessionLabel("Blocks · "+JoinLibraryValues(titles),"recording-library-copy"));
            AddLibraryFact(facts,"Recorded span",LibrarySpan(entry));AddLibraryFact(facts,"Sequence cycles",LibraryCycles(entry,false));AddLibraryFact(facts,"Observed rigs",JoinLibraryValues(summary?["observed"]?["rigIds"]));
            libraryDetails.Add(SessionLabel(LibraryFinalizationCaption(entry),"recording-library-copy"));
            libraryFinalizationState=SessionLabel("Finishing recording… Waiting for this run’s remaining data and media files before replay.","recording-library-warning");libraryFinalizationState.name="recording-library-finalization";libraryDetails.Add(libraryFinalizationState);
            libraryDetails.Add(SessionHeading("Recorded scenes","sequence"));libraryDetails.Add(SessionLabel(LibraryScenes(entry),"recording-library-copy"));
            libraryDetails.Add(SessionHeading("Animals & input","person"));
            var animals=summary?["metadata"]?["configuredAnimals"] as JArray??new JArray();
            foreach(var animal in animals.OfType<JObject>())libraryDetails.Add(SessionLabel((string)animal["VR"]+" · "+LibraryOrUnknown(animal["AnimalID"],"ID unspecified")+" · "+LibraryOrUnknown(animal["SpeciesName"],"species unspecified"),"recording-library-copy"));
            if(animals.Count==0)libraryDetails.Add(SessionLabel("Animal metadata unavailable","recording-library-copy"));
            libraryDetails.Add(SessionLabel("Backend · "+JoinLibraryValues(summary?["metadata"]?["backends"],true),"recording-library-copy"));
            var presentations=summary?["observed"]?["presentationsByRig"] as JObject;
            if(presentations!=null)libraryDetails.Add(SessionLabel("Presentations · "+string.Join(" · ",presentations.Properties().Select(p=>p.Name+": "+p.Value)),"recording-library-copy"));
            AddLibraryReadme(entry);
            var files=new Foldout {name="recording-library-files",text="Recorded files",value=false};libraryDetails.Add(files);
            files.RegisterValueChangedCallback(change=>
            {
                if(!change.newValue||files.contentContainer.childCount>0)return;
                foreach(var file in (summary?["files"] as JArray??new JArray()).OfType<JObject>())
                {
                    files.Add(SessionLabel((string)file["relativePath"],"recording-library-file-name"));
                    files.Add(SessionLabel((string)file["role"]+" · "+LibraryBytes((long?)file["bytes"]??0)+" · "+((bool?)file["rowsInspected"]==false?"row counts not indexed":file["playableRows"]+" playable · "+file["rejectedRows"]+" rejected · "+file["excludedRows"]+" excluded"),"recording-library-copy"));
                }
            });
            var warnings=summary?["warnings"] as JArray??new JArray();var evidence=new Foldout {name="recording-library-evidence",text="Saved evidence & limitations ("+warnings.Count+")",value=false};libraryDetails.Add(evidence);
            evidence.Add(SessionLabel("Span is elapsed local-wall-clock time, including acquisition gaps; it is not active stimulus exposure. Sequence cycles are distinct recorded CurrentTrial values, not a sum across parallel animals.","recording-library-copy"));
            foreach(var warning in warnings)evidence.Add(SessionLabel(warning.ToString(),"recording-library-warning"));
            evidence.Add(SessionLabel("Planned sequence scenes · "+JoinLibraryValues(summary?["metadata"]?["plannedSceneNames"]),"recording-library-copy"));
            var folder=SessionLabel("Folder · "+entry.DirectoryPath,"recording-library-root");folder.tooltip=entry.DirectoryPath;evidence.Add(folder);
            libraryDetails.Add(SessionLabel("Replay selected saves your setup before opening this recording. Original recording files stay unchanged.","recording-library-copy"));
            state?.Restore(libraryDetails,()=>replayLibraryMode&&ReferenceEquals(libraryDetailEntry,entry));
        }
        private void AddLibraryReadme(RecordingLibrary.Entry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.DirectoryPath)) return;
            string readmePath = Path.Combine(entry.DirectoryPath, "README.md");
            try
            {
                if (!File.Exists(readmePath)) return;
                var info = new FileInfo(readmePath);
                if (info.Length <= 0 || info.Length > 256 * 1024) return;
                string readmeText = File.ReadAllText(readmePath);
                if (string.IsNullOrWhiteSpace(readmeText)) return;

                var fold = new Foldout { name = "recording-library-readme", text = "Dataset documentation (README.md)", value = false };
                fold.AddToClassList("dataset-readme-foldout");
                var actions = Row();
                var copyBtn = StudioButton("Copy README", "copy", () =>
                {
                    GUIUtility.systemCopyBuffer = readmeText;
                    RefreshLibraryFooter("Copied dataset README.md to clipboard.");
                }, "quiet");
                copyBtn.tooltip = "Copy the exported dataset README.md text to your clipboard.";
                actions.Add(copyBtn);
                fold.Add(actions);

                var viewer = new TextField
                {
                    name = "recording-library-readme-viewer",
                    value = readmeText,
                    multiline = true,
                    isReadOnly = true,
                    verticalScrollerVisibility = ScrollerVisibility.Auto
                };
                viewer.AddToClassList("dataset-readme-viewer");
                fold.Add(viewer);
                libraryDetails.Add(fold);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        private void OpenLibrarySelection()
        {
            var entry=SelectedLibraryEntry;if(entry==null||!LibrarySelectionReady)return;
            RequireApplied();Workspace.SaveAll();EnsureMetadata();SaveMetadata();LeaveRecordingLibrary();ReplayController.OpenSession(entry.DirectoryPath);
        }
        private void RefreshLibraryFooter(string message=null)
        {
            if(!replayLibraryMode)return;if(message!=null)libraryMessage=message;
            RefreshLibraryEmptyState();
            bool finishing=LibrarySelectionFinishing;string messageText=finishing?"Finishing recording… This run will be available when its data and media files are complete. Other recordings can still be opened.":libraryMessage??"Choose a recording.";
            if(libraryState!=null)libraryState.text=messageText;
            if(libraryFinalizationState!=null)libraryFinalizationState.style.display=finishing?DisplayStyle.Flex:DisplayStyle.None;
            if(status!=null){status.text=messageText;status.RemoveFromClassList("error");status.RemoveFromClassList("warning");}
            if(start!=null){var label=start.Q<Label>();if(label!=null)label.text="Replay selected";start.tooltip="Save this setup, then open the selected recording. Original recording files are read without modification.";start.SetEnabled(LibrarySelectionReady);}
            save?.SetEnabled(!rawPending && HasUnsavedChanges);undo?.SetEnabled(false);redo?.SetEnabled(false);
            libraryBrowse?.SetEnabled(libraryPicker==null);libraryRefresh?.SetEnabled(!libraryRunning&&libraryPicker==null);
        }
        private void AddLibraryFact(VisualElement parent,string name,string value)
        {var box=new VisualElement();box.AddToClassList("recording-library-fact");box.Add(SessionLabel(name,"recording-library-date"));box.Add(SessionLabel(value,"recording-library-fact-value"));parent.Add(box);}
        private static string LibrarySpan(RecordingLibrary.Entry entry)
        {double? seconds=(double?)entry.Summary?["wallClockSpanSeconds"];return seconds.HasValue?LibraryDuration(seconds.Value):"Span unknown";}
        private static string LibraryDuration(double seconds)
        {var span=TimeSpan.FromSeconds(Math.Max(0,seconds));return ((long)span.TotalHours).ToString("00",CultureInfo.InvariantCulture)+span.ToString(@"\:mm\:ss",CultureInfo.InvariantCulture);}
        private static string LibraryCycles(RecordingLibrary.Entry entry,bool suffix=true)
        {var value=entry.Summary?["observed"]?["sequenceCycleCount"];return value==null||value.Type==JTokenType.Null?"Cycles unknown":value+(suffix?((long?)value==1?" sequence cycle":" sequence cycles"):"");}
        private static string LibraryScenes(RecordingLibrary.Entry entry)=>JoinLibraryValues(entry.Summary?["observed"]?["sceneNames"]);
        private static string JoinLibraryValues(JToken values,bool backends=false)
        {var text=(values as JArray??new JArray()).Select(v=>backends&&TrackerBackend.TryParse(v.ToString(),out var mode)?TrackerBackend.DisplayName(mode):v.ToString()).Where(v=>!string.IsNullOrWhiteSpace(v)).ToArray();return text.Length==0?"Unavailable":string.Join(" · ",text);}
        private static string LibraryOrUnknown(JToken value,string fallback)=>string.IsNullOrWhiteSpace(value?.ToString())?fallback:value.ToString();
        private static string LibraryBytes(long bytes)=>bytes>=1024*1024?(bytes/(1024d*1024)).ToString("0.0",CultureInfo.InvariantCulture)+" MiB":(bytes/1024d).ToString("0.0",CultureInfo.InvariantCulture)+" KiB";
    }
}
