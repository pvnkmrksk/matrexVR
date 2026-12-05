using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private static readonly DateTimeOffset SessionBootUtc = DateTimeOffset.UtcNow;
        private static string dismissedPostRunDirectory;
        private static string observedFinalizedRunDirectory;

        private Label recordingFinalizationBanner;
        private VisualElement recordingSavingScreen;
        private Label recordingSavingStatus;
        private VisualElement focusBeforeSaving;
        private readonly List<VisualElement> disabledForSaving = new List<VisualElement>();
        private bool SavingScreenVisible => recordingSavingScreen != null && recordingSavingScreen.parent == root &&
            recordingSavingScreen.style.display == DisplayStyle.Flex;
        private bool recordingPending;
        private string recordingBannerError;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPostRunState()
        {
            dismissedPostRunDirectory = null;
            observedFinalizedRunDirectory = null;
        }

        internal bool TryGetRecentCompletedRun(out string runDirectory, out string runTitle, out string runMeta)
        {
            runDirectory = null;
            runTitle = null;
            runMeta = null;

            try
            {
                var recorder = MasterDataLogger.Instance;
                if (recorder != null && recorder.IsFinalizing) return false;

                string candidate = null;
                if (!string.IsNullOrWhiteSpace(observedFinalizedRunDirectory) && Directory.Exists(observedFinalizedRunDirectory))
                {
                    candidate = Path.GetFullPath(observedFinalizedRunDirectory);
                }
                else if (recorder != null && !string.IsNullOrWhiteSpace(recorder.directoryPath) && Directory.Exists(recorder.directoryPath))
                {
                    string manifestPath = Path.Combine(recorder.directoryPath, "recording_manifest.json");
                    if (File.Exists(manifestPath) && File.GetLastWriteTimeUtc(manifestPath) >= SessionBootUtc.UtcDateTime.AddSeconds(-2))
                        candidate = Path.GetFullPath(recorder.directoryPath);
                }

                if (string.IsNullOrEmpty(candidate) ||
                    string.Equals(candidate, dismissedPostRunDirectory, StringComparison.Ordinal))
                    return false;

                string manifestFile = Path.Combine(candidate, "recording_manifest.json");
                if (!File.Exists(manifestFile)) return false;

                var manifest = JObject.Parse(File.ReadAllText(manifestFile));
                string status = (string)manifest["lifecycle"]?["status"];
                if (!string.Equals(status, "finalized", StringComparison.OrdinalIgnoreCase))
                    return false;

                string folderId = Path.GetFileName(candidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                runTitle = (string)manifest["metadata"]?["experimentName"];
                if (string.IsNullOrWhiteSpace(runTitle))
                    runTitle = (string)manifest["metadata"]?["sequenceConfigTitle"];
                if (string.IsNullOrWhiteSpace(runTitle))
                    runTitle = folderId;

                double? spanSec = (double?)manifest["wallClockSpanSeconds"];
                var rigs = (manifest["observed"]?["rigIds"] as JArray)?.Select(r => r.ToString()).Where(r => !string.IsNullOrWhiteSpace(r)).ToArray()
                    ?? Array.Empty<string>();
                string spanLabel = spanSec.HasValue ? ExperimentBlocks.Time(Math.Round(spanSec.Value, 1)) : "Saved";
                string rigLabel = rigs.Length > 0 ? string.Join(", ", rigs) : folderId;
                runMeta = $"{spanLabel} · {rigLabel} · {folderId}";
                runDirectory = candidate;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void DismissRecentCompletedRun(string directory)
        {
            dismissedPostRunDirectory = directory;
        }

        private void AddRecordingFinalizationBanner()
        {
            recordingFinalizationBanner = new Label { name = "recording-finalization-banner" };
            recordingFinalizationBanner.style.whiteSpace = WhiteSpace.NoWrap;
            recordingFinalizationBanner.style.height = 32;
            recordingFinalizationBanner.style.minHeight = 32;
            recordingFinalizationBanner.style.maxHeight = 32;
            recordingFinalizationBanner.style.flexShrink = 0;
            recordingFinalizationBanner.style.overflow = Overflow.Hidden;
            recordingFinalizationBanner.style.textOverflow = TextOverflow.Ellipsis;
            recordingFinalizationBanner.style.paddingLeft = 24;
            recordingFinalizationBanner.style.paddingRight = 24;
            recordingFinalizationBanner.style.paddingTop = 7;
            recordingFinalizationBanner.style.paddingBottom = 7;
            recordingFinalizationBanner.style.fontSize = 12;
            recordingFinalizationBanner.style.backgroundColor = new Color(.08f, .13f, .17f);
            root.Add(recordingFinalizationBanner);
            UpdateRecordingFinalizationBanner();
            root.schedule.Execute(UpdateRecordingFinalizationBanner).Every(300);
        }

        private void AddRecordingSavingScreen()
        {
            focusBeforeSaving = null;
            disabledForSaving.Clear();
            recordingSavingScreen = new VisualElement { name = "recording-saving-screen", focusable = true, tabIndex = -1 };
            recordingSavingScreen.style.position = UnityEngine.UIElements.Position.Absolute;
            recordingSavingScreen.style.left = recordingSavingScreen.style.right = recordingSavingScreen.style.top = recordingSavingScreen.style.bottom = 0;
            recordingSavingScreen.style.justifyContent = Justify.Center;
            recordingSavingScreen.style.alignItems = Align.Center;
            recordingSavingScreen.style.backgroundColor = new Color(.043f, .059f, .078f);
            recordingSavingScreen.style.color = new Color(.94f, .96f, .98f);
            var title = new Label("Saving recording…");
            title.style.fontSize = 30;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 8;
            recordingSavingScreen.Add(title);
            recordingSavingStatus = new Label();
            recordingSavingStatus.style.fontSize = 14;
            recordingSavingStatus.style.color = new Color(.64f, .72f, .80f);
            recordingSavingScreen.Add(recordingSavingStatus);
            recordingSavingScreen.style.display = DisplayStyle.None;
            root.Add(recordingSavingScreen);
            UpdateRecordingFinalizationBanner();
        }

        private void UpdateRecordingFinalizationBanner()
        {
            if (recordingFinalizationBanner == null || PreExperimentOpen) return;
            var recorder = MasterDataLogger.Instance;
            var main = MainController.Instance;
            bool stopping = main?.SequenceStopping == true;
            bool finishing = recorder != null && recorder.IsFinalizing;
            string error = main?.RecordingTransitionError ?? recorder?.FinalizationError;
            bool preparingRecording = main?.SequencePreparing == true;
            bool pending = stopping || finishing || preparingRecording;
            string[] warnings = (main?.RecordingWarnings ?? Array.Empty<string>()).Concat(companionWarnings).Distinct().ToArray();
            bool shouldShow = pending || !string.IsNullOrWhiteSpace(error) || warnings.Length > 0;
            recordingFinalizationBanner.style.display = shouldShow ? DisplayStyle.Flex : DisplayStyle.None;
            recordingFinalizationBanner.style.color = string.IsNullOrWhiteSpace(error) ? new Color(.60f, .96f, .89f) : new Color(.98f, .80f, .52f);
            string ready = warnings.Length == 0
                ? "VR ready"
                : warnings.Any(warning => warning.IndexOf("record", StringComparison.OrdinalIgnoreCase) >= 0)
                    ? "VR ready · recording unavailable"
                    : "VR ready · tracking unavailable";
            recordingFinalizationBanner.text = preparingRecording
                ? (main.PreparationStatus ?? "Preparing…")
                : stopping
                    ? (main.PreparationStatus ?? "Finishing recorders…")
                    : finishing
                        ? "Saving recording…"
                        : !string.IsNullOrWhiteSpace(error)
                            ? "Recording needs attention"
                            : ready;
            recordingFinalizationBanner.tooltip = !string.IsNullOrWhiteSpace(error)
                ? error
                : warnings.Length > 0
                    ? string.Join("\n", warnings)
                    : "Tracking data, dataset README.md, and configuration snapshots are saved with each experiment.";

            bool wasPending = recordingPending;
            bool changed = recordingPending != pending || recordingBannerError != error;
            recordingPending = pending;
            recordingBannerError = error;

            if (wasPending && !pending && string.IsNullOrWhiteSpace(error) &&
                recorder != null && !string.IsNullOrWhiteSpace(recorder.directoryPath) && Directory.Exists(recorder.directoryPath))
            {
                observedFinalizedRunDirectory = Path.GetFullPath(recorder.directoryPath);
                if (homeMode && !rawPending && modal == null)
                    RebuildPreservingView();
            }

            if (changed && status != null && selected != null) UpdateStatus();
            if (stopping) start?.SetEnabled(false);
            if (recordingSavingScreen == null || recordingSavingScreen.parent != root) return;
            bool saving = stopping || finishing;
            bool shown = SavingScreenVisible;
            recordingSavingScreen.style.display = saving ? DisplayStyle.Flex : DisplayStyle.None;
            if (saving) recordingSavingStatus.text = (main?.PreparationStatus ?? "Draining writers and generating dataset README.md…") + " Setup returns automatically when complete.";
            if (saving == shown) return;
            if (saving)
            {
                focusBeforeSaving = root.panel?.focusController.focusedElement as VisualElement;
                foreach (var element in root.Children().ToList())
                {
                    if (element == recordingSavingScreen || !element.enabledSelf) continue;
                    disabledForSaving.Add(element);
                    element.SetEnabled(false);
                }
                var screen = recordingSavingScreen;
                screen.schedule.Execute(() => { if (screen == recordingSavingScreen && SavingScreenVisible) screen.Focus(); });
            }
            else
            {
                foreach (var element in disabledForSaving)
                    if (element.parent == root) element.SetEnabled(true);
                disabledForSaving.Clear();
                if (focusBeforeSaving != null && focusBeforeSaving.panel == root.panel && focusBeforeSaving.enabledInHierarchy)
                    focusBeforeSaving.Focus();
                else
                    ScheduleKeyboardFocus();
                focusBeforeSaving = null;
            }
        }
    }
}
