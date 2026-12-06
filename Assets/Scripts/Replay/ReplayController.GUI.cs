using System;
using System.IO;
using System.Linq;
using ConfigurationUI;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Replay controls and native pointer hit testing; scene playback and camera behavior live in the core partial.</summary>
public partial class ReplayController
{
    private Vector2 detailScroll;
    private GUIStyle titleStyle, smallStyle;
    private GUISkin replaySkin;
    private ReplayInterfaceSkin replayInterface;
    private float replaySkinScale;
    private readonly GUIContent playContent = new GUIContent();

    private static float ReplayUiScale(float backingScale, float width) =>
        Mathf.Min(backingScale, Mathf.Max(1, width) / 1280f);

    private static Rect ReplayToolbarRect(float width, float height, float scale)
    {
        float barHeight = Mathf.Max(150 * scale, height * .14f);
        return new Rect(12 * scale, height - barHeight - 12 * scale, width - 24 * scale, barHeight);
    }

    // Slimmed 48px single-row header aligned with workspace bar and clear of top-right ReplayMediaPanel card
    private static Rect ReplayHeaderRect(float width, float height, float scale) =>
        new Rect(12 * scale, 10 * scale, Mathf.Max(280 * scale, width - 384 * scale), 48 * scale);

    private Rect CurrentReplayHeaderRect(float scale)
    {
        var rect = ReplayHeaderRect(Screen.width, Screen.height, scale);
        if (mediaPanel != null)
        {
            var mediaRect = mediaPanel.ScreenRect;
            if (mediaRect.width > 0)
            {
                float rightLimit = Mathf.Max(rect.x + 280 * scale, mediaRect.x - 10 * scale);
                rect.width = Mathf.Max(280 * scale, rightLimit - rect.x);
            }
        }
        else
        {
            rect.width = Mathf.Max(280 * scale, Screen.width - 24 * scale);
        }
        return rect;
    }

    private static bool UsesModernMousePosition(EventType type, PointerType pointerType, bool mouseAvailable)
    {
        return mouseAvailable && pointerType == PointerType.Mouse &&
            (type == EventType.MouseDown || type == EventType.MouseUp || type == EventType.MouseMove ||
             type == EventType.MouseDrag || type == EventType.ScrollWheel || type == EventType.Repaint);
    }

    private static Vector2 ReplayMousePosition(Vector2 position, float height) =>
        new Vector2(position.x, height - position.y);

    private static void NormalizeReplayPointer(Event evt, UnityEngine.InputSystem.Mouse mouse, float height)
    {
        if (evt == null || mouse == null || !UsesModernMousePosition(evt.type, evt.pointerType, mouse.added && mouse.enabled)) return;
        evt.mousePosition = ReplayMousePosition(mouse.position.ReadValue(), height);
    }

    private static Rect ReplayControlRect(ref float x, float y, float width, float height, float gap = 4)
    {
        var rect = new Rect(x, y, width, height);
        x += width + gap;
        return rect;
    }

    private void ClearPathFocus()
    {
        GUI.FocusControl(null);
        pathFocused = false;
    }

    private bool ReplayButton(Rect rect, string text, string tooltip = null)
    {
        bool clicked = string.IsNullOrEmpty(tooltip) ? GUI.Button(rect, text) : GUI.Button(rect, new GUIContent(text, tooltip));
        if (clicked) ClearPathFocus();
        return clicked;
    }

    private static float TimelinePointerValue(Rect rect, float x) =>
        Mathf.Clamp01((x - rect.x) / Mathf.Max(1, rect.width));

    private bool UpdateTimelineScrub(UnityEngine.InputSystem.Mouse mouse)
    {
        if (!timelineMouseCaptured) return false;
        if (archive == null || loading || folderPicker != null || mediaPanel?.HasModal == true || OperatorOverlayVisibility.Hidden || !Application.isFocused ||
            mouse == null || !mouse.added || !mouse.enabled)
        {
            timelineMouseCaptured = timelineMouseUpSeen = false;
            return false;
        }
        bool released = mouse.leftButton.wasReleasedThisFrame || (timelineMouseUpSeen && !mouse.leftButton.isPressed);
        if (!released && ((timelineMouseUpSeen && Time.frameCount > timelineMouseUpFrame + 1) ||
            (!timelineMouseUpSeen && !mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame && Time.frameCount > timelineMouseFrame + 1)))
        {
            timelineMouseCaptured = timelineMouseUpSeen = false;
            return false;
        }
        if (mouse.leftButton.isPressed || released)
        {
            float normalized = TimelinePointerValue(timelineMouseRect, mouse.position.ReadValue().x);
            if (Math.Abs(replayTime - normalized * Duration) > .000001) SetScrubNormalized(normalized);
        }
        if (released) timelineMouseCaptured = timelineMouseUpSeen = false;
        return true;
    }

    private float ReplaySlider(Rect rect, float value, float minimum, float maximum, bool timeline = false)
    {
        if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition)) ClearPathFocus();
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (GUI.enabled && timeline && Event.current.pointerType == PointerType.Mouse && Event.current.button == 0 && mouse != null && mouse.added && mouse.enabled)
        {
            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                timelineMouseCaptured = true;
                timelineMouseUpSeen = false;
                timelineMouseRect = rect;
                timelineMouseFrame = Time.frameCount;
            }
            if (timelineMouseCaptured && Event.current.rawType == EventType.MouseUp)
            {
                timelineMouseUpSeen = true;
                timelineMouseUpFrame = Time.frameCount;
            }
        }
        return GUI.HorizontalSlider(rect, value, minimum, maximum);
    }

    private void TraceReplayButton(string stage, Rect rect, bool clicked = false)
    {
        var evt = Event.current;
        if (!pointerTrace || evt == null || (evt.rawType != EventType.MouseDown && evt.rawType != EventType.MouseUp)) return;
        Debug.Log("[Replay button] " + stage + " frame=" + Time.frameCount + " type=" + evt.type + " raw=" + evt.rawType +
            " pointer=" + evt.pointerType + " button=" + evt.button + " position=" + evt.mousePosition + " rect=" + rect +
            " contains=" + rect.Contains(evt.mousePosition) + " enabled=" + GUI.enabled + " hot=" + GUIUtility.hotControl +
            " keyboard=" + GUIUtility.keyboardControl + " screenOrigin=" + GUIUtility.GUIToScreenPoint(Vector2.zero) + " clicked=" + clicked);
    }

    private bool showRunPicker, showReplayHelp, showReplayTrails;
    private GUIStyle replayEyebrow, replayContext, replaySession, replayClock;
    private GUIStyle replayLoadPercent;

    private static Rect ReplayViewportRect(float width, float height, float scale)
    {
        var toolbar = ReplayToolbarRect(width, height, scale);
        float bottom = Mathf.Clamp01((height - toolbar.y + 8 * scale) / Mathf.Max(1, height));
        return new Rect(0, bottom, 1, 1 - bottom);
    }

    private bool ContainsReplayChrome(Vector2 bottomLeft)
    {
        float scale = ReplayUiScale(DesktopDisplay.UiScale, Screen.width);
        var p = ReplayMousePosition(bottomLeft, Screen.height);
        if (ReplayToolbarRect(Screen.width, Screen.height, scale).Contains(p) ||
            CurrentReplayHeaderRect(scale).Contains(p) ||
            mediaPanel?.ContainsPointer(bottomLeft) == true) return true;
        if (archive != null && !loading)
        {
            var layout = ReplayWorkspaceLayout(scale);
            if (layout.Bar.Contains(p) || layout.Divider.Contains(p) || layout.Grid.Contains(p)) return true;
        }
        if ((showRunPicker || archive == null) && ReplayRunPickerRect(scale).Contains(p)) return true;
        return (showDetails || showReplayHelp || showReplayTrails) && ReplayInfoRect(scale).Contains(p);
    }

    private Rect ReplayRunPickerRect(float scale)
    {
        var h = CurrentReplayHeaderRect(scale);
        return new Rect(h.x, h.yMax + 8 * scale, Mathf.Min(680 * scale, h.width), 132 * scale);
    }

    private Rect ReplayInfoRect(float scale)
    {
        var h = CurrentReplayHeaderRect(scale);
        var toolbar = ReplayToolbarRect(Screen.width, Screen.height, scale);
        return new Rect(
            h.x,
            h.yMax + 8 * scale,
            Mathf.Min(620 * scale, Screen.width - 24 * scale),
            Mathf.Max(80 * scale, Mathf.Min((showReplayTrails ? 190 : showReplayHelp ? 442 : Mathf.Min(420, 100 + (archive?.Warnings.Count ?? 0) * 56)) * scale, toolbar.y - h.yMax - 24 * scale)));
    }

    private void EnsureReplayStyles(float scale)
    {
        if (replaySkin == null)
        {
            replayInterface = new ReplayInterfaceSkin(GUI.skin);
            replaySkin = replayInterface.Skin;
            titleStyle = replayInterface.Title;
            smallStyle = replayInterface.Small;
        }
        if (Mathf.Approximately(replaySkinScale, scale)) return;
        replaySkinScale = scale;
        replayInterface.ApplyScale(scale);
        int P(float value) => Mathf.Max(1, Mathf.RoundToInt(value * scale));
        foreach (var style in new[] { replaySkin.label, replaySkin.button, replaySkin.toggle, replaySkin.textField })
        {
            style.font = replaySkin.font;
            style.fontSize = P(12);
        }
        replaySkin.button.fixedHeight = 30 * scale;
        replaySkin.button.padding = new RectOffset(P(9), P(9), P(4), P(4));
        replaySkin.textField.fixedHeight = 30 * scale;
        replaySkin.textField.padding = new RectOffset(P(10), P(10), P(4), P(4));
        replaySkin.toggle.fixedHeight = 30 * scale;
        replaySkin.toggle.alignment = TextAnchor.MiddleLeft;
        replaySkin.label.alignment = TextAnchor.MiddleLeft;
        replaySkin.horizontalSlider.fixedHeight = 20 * scale;
        replaySkin.horizontalSliderThumb.fixedWidth = 12 * scale;
        replaySkin.horizontalSliderThumb.fixedHeight = 20 * scale;
        titleStyle.font = replaySkin.font;
        titleStyle.fontSize = P(16);
        titleStyle.fontStyle = FontStyle.Bold;
        smallStyle.font = replaySkin.font;
        smallStyle.fontSize = P(12);
        replayEyebrow = new GUIStyle(smallStyle) { fontSize = P(10), fontStyle = FontStyle.Bold, wordWrap = false };
        replayEyebrow.normal.textColor = new Color32(94, 234, 212, 255);
        replaySession = new GUIStyle(titleStyle) { fontSize = P(14), fontStyle = FontStyle.Bold, clipping = TextClipping.Clip, wordWrap = false };
        replayContext = new GUIStyle(smallStyle) { fontSize = P(11), wordWrap = false, clipping = TextClipping.Clip };
        replayClock = new GUIStyle(replaySkin.label) { fontSize = P(13), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        replayLoadPercent = new GUIStyle(replayContext) { alignment = TextAnchor.MiddleRight };
    }

    private void OnGUI()
    {
        float scale = ReplayUiScale(DesktopDisplay.UiScale, Screen.width);
        if (OperatorOverlayVisibility.Hidden)
        {
            DrawHighContrastLocusts(scale);
            if (replayPointerControl != 0 && GUIUtility.hotControl == replayPointerControl) GUIUtility.hotControl = 0;
            timelineMouseCaptured = timelineMouseUpSeen = false;
            replayPointerControl = 0;
            return;
        }
        EventType entryType = Event.current != null ? Event.current.type : EventType.Ignore;
        Vector2 legacyPosition = Event.current != null ? Event.current.mousePosition : Vector2.zero;
        NormalizeReplayPointer(Event.current, UnityEngine.InputSystem.Mouse.current, Screen.height);
        EnsureReplayStyles(scale);
        if (pointerTrace && Event.current != null && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp))
            Debug.Log("[Replay pointer] IMGUI frame=" + Time.frameCount + " type=" + Event.current.type + " position=" + Event.current.mousePosition + " legacyPosition=" + legacyPosition + " screen=" + Screen.width + "x" + Screen.height + " scale=" + scale);

        GUISkin previousSkin = GUI.skin;
        GUI.skin = replaySkin;
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix=Matrix4x4.identity;
        NormalizeReplayPointer(Event.current, UnityEngine.InputSystem.Mouse.current, Screen.height);

        DrawReplayWorkspace(scale);
        DrawHighContrastLocusts(scale);
        DrawPixelAnimalView();
        DrawReplayAgentLabels(scale);
        DrawReplayHeader(scale, previousSkin, previousMatrix);
        DrawReplayTransport(scale);
        if (showRunPicker || archive == null) DrawReplayRunPicker(scale);
        if (showDetails && archive != null) DrawReplayFidelity(scale);
        if (showReplayHelp) DrawReplayHelp(scale);
        if (showReplayTrails) DrawReplayTrails(scale);
#if UNITY_EDITOR
        Event evt = Event.current;
        if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
        {
            string draggedPath = UnityEditor.DragAndDrop.paths.FirstOrDefault(Directory.Exists);
            if (draggedPath != null)
            {
                UnityEditor.DragAndDrop.visualMode = UnityEditor.DragAndDropVisualMode.Copy;
                if (evt.type == EventType.DragPerform)
                {
                    UnityEditor.DragAndDrop.AcceptDrag();
                    folderInput = draggedPath;
                    LoadSession(draggedPath);
                    showRunPicker = false;
                }
                evt.Use();
            }
        }
#endif
        mediaPanel?.Draw(scale, smallStyle, !loading && folderPicker == null, ReplayToolbarRect(Screen.width, Screen.height, scale).y - 8 * scale);
        DrawReplayTooltip(scale);
        if (GUIUtility.hotControl == 0) replayPointerControl = 0;
        else if (entryType == EventType.MouseDown && Event.current.type == EventType.Used) replayPointerControl = GUIUtility.hotControl;
        GUI.matrix = previousMatrix;
        GUI.skin = previousSkin;
    }

    private string ResolveReplayDisplayTitle()
    {
        if (archive == null) return "Open a saved recording";
        string savedTitle = (string)archive.Sequence?["title"];
        if (!string.IsNullOrWhiteSpace(savedTitle) && !string.Equals(savedTitle, "SequenceConfig", StringComparison.OrdinalIgnoreCase))
            return savedTitle.Trim();
        var steps = archive.Sequence?["sequences"] as Newtonsoft.Json.Linq.JArray;
        string clean = ExperimentBlocks.CleanTitle(archive.DirectoryPath, archive.Sequence as Newtonsoft.Json.Linq.JObject, steps);
        if (!string.IsNullOrWhiteSpace(clean) && !string.Equals(clean, "Experiment Sequence", StringComparison.OrdinalIgnoreCase))
            return clean;
        return Path.GetFileName(archive.DirectoryPath);
    }

    private void DrawReplayHeader(float scale, GUISkin previousSkin, Matrix4x4 previousMatrix)
    {
        Rect area = CurrentReplayHeaderRect(scale);
        GUI.Box(area, GUIContent.none);
        float x = area.x + 12 * scale;
        float buttonsWidth = 216 * scale;
        float textWidth = Mathf.Max(80 * scale, area.width - buttonsWidth - 24 * scale);

        string badgeText = loading ? "● LOADING" : isPlaying && archive != null ? "● REPLAY · PLAYING" : "● REPLAY · PAUSED";
        GUI.Label(new Rect(x, area.y + 7 * scale, textWidth, 14 * scale), badgeText, replayEyebrow);

        string sessionName = ResolveReplayDisplayTitle();
        string statsSuffix = archive != null
            ? $"  ·  {rigOrder.Count} {(rigOrder.Count == 1 ? "animal" : "animals")} · {stepChanges.Count} {(stepChanges.Count == 1 ? "step" : "steps")}"
            : "";
        GUI.Label(
            new Rect(x, area.y + 22 * scale, textWidth, 20 * scale),
            new GUIContent(sessionName + statsSuffix, archive?.DirectoryPath ?? "Choose a recorded run folder."),
            replaySession);

        GUI.enabled = folderPicker == null && mediaPanel?.HasModal != true;
        float btnY = area.y + 9 * scale;
        if (ReplayButton(new Rect(area.xMax - 216 * scale, btnY, 88 * scale, 30 * scale), "Open run…", "Choose another recorded experiment folder from disk."))
        {
            showRunPicker = !showRunPicker;
            if (showRunPicker) isPlaying = false;
            showDetails = showReplayHelp = showReplayTrails = false;
        }
        if (GUI.Button(new Rect(area.xMax - 122 * scale, btnY, 112 * scale, 30 * scale), new GUIContent("← Recordings", "Return to Recordings library with this run selected. Shortcut: Esc.")))
        {
            GUI.matrix = previousMatrix;
            GUI.skin = previousSkin;
            ConfigWorkbench.RequestReturnToRecordings(archive?.DirectoryPath);
            if (MainController.Instance != null) MainController.Instance.HandleEscape();
            else SceneManager.LoadScene("ControlScene");
            GUIUtility.ExitGUI();
        }
        GUI.enabled = true;
    }

    private void DrawReplayTransport(float scale)
    {
        Rect area = ReplayToolbarRect(Screen.width, Screen.height, scale);
        GUI.Box(area, GUIContent.none);
        TraceReplayButton("root-toolbar", area);
        float left = area.x + 14 * scale, top = area.y + 9 * scale, width = area.width - 28 * scale, row = 30 * scale, x = left;

        if (archive == null || loading)
        {
            GUI.Label(new Rect(left, top, width, 24 * scale), loading ? "Preparing saved experiment…" : "Choose a recording to begin", titleStyle);
            if (loading && string.IsNullOrEmpty(LoadError))
                DrawReplayLoadProgress(left, top + 28 * scale, Mathf.Min(width, 720 * scale), scale);
            else
                GUI.Label(new Rect(left, top + 28 * scale, width, 34 * scale), LoadError ??
                    "Open a recorded run above to inspect synchronized poses, world state, and tracker footage.", smallStyle);
            return;
        }

        GUI.enabled = folderPicker == null && mediaPanel?.HasModal != true;

        // Row 1 (y = area.y + 10..40): Play/Pause, Seek, Step Jump, Clock, Speed & Overlays
        top = area.y + 10 * scale;
        playContent.text = isPlaying ? "Pause" : "Play";
        playContent.tooltip = isPlaying ? "Pause synchronized replay (Space)." : "Start synchronized replay (Space).";
        Rect playRect = ReplayControlRect(ref x, top, 80 * scale, row, 6 * scale);
        TraceReplayButton("pause-before", playRect);
        bool playClicked = GUI.Button(playRect, playContent, replayInterface.PrimaryButton);
        TraceReplayButton("pause-after", playRect, playClicked);
        if (playClicked) { ClearPathFocus(); isPlaying = !isPlaying; }

        if (ReplayButton(ReplayControlRect(ref x, top, 50 * scale, row, 4 * scale), "−10s", "Step backward 10 seconds (Left Arrow)."))
            Seek(replayTime - 10);
        if (ReplayButton(ReplayControlRect(ref x, top, 50 * scale, row, 6 * scale), "+10s", "Step forward 10 seconds (Right Arrow)."))
            Seek(replayTime + 10);
        if (ReplayButton(ReplayControlRect(ref x, top, 60 * scale, row, 4 * scale), "◀ Step", "Jump to previous recorded step (Shortcut: N)."))
            JumpToStep(-1);
        if (ReplayButton(ReplayControlRect(ref x, top, 60 * scale, row, 8 * scale), "Step ▶", "Jump to next recorded step (Shortcut: M)."))
            JumpToStep(1);

        GUI.Label(
            ReplayControlRect(ref x, top, 148 * scale, row, 8 * scale),
            new GUIContent(Clock(replayTime) + " / " + Clock(Duration), "Current replay timestamp / total recorded span."),
            replayClock);

        // Right-aligned compact tools on Row 1
        float right = area.xMax - 14 * scale;
        if (ReplayButton(new Rect(right - 34 * scale, top, 34 * scale, row), "?", "Keyboard & camera shortcuts."))
        {
            showReplayHelp = !showReplayHelp;
            showDetails = showRunPicker = showReplayTrails = false;
        }
        right -= 38 * scale;

        if (ReplayButton(new Rect(right - 60 * scale, top, 60 * scale, row), "Trails", "Configure fading 3D trajectory tail duration and prominence."))
        {
            showReplayTrails = !showReplayTrails;
            showDetails = showRunPicker = showReplayHelp = false;
        }
        right -= 64 * scale;

        if (ReplayButton(new Rect(right - 92 * scale, top, 92 * scale, row), "Fidelity · " + archive.Warnings.Count, "Inspect archived build verification, timing integrity, and warnings."))
        {
            showDetails = !showDetails;
            showReplayHelp = showRunPicker = showReplayTrails = false;
        }
        right -= 96 * scale;

        if (ReplayButton(new Rect(right - 62 * scale, top, 62 * scale, row), "Plots", "Open external interactive trajectory and heading analysis dashboard."))
            recordedDashboard = RecordedDashboardLink.Open(archive.DirectoryPath, archive.OriginTicks);
        right -= 68 * scale;

        GUI.Label(new Rect(right - 40 * scale, top, 40 * scale, row), new GUIContent(playbackSpeed.ToString("0.0") + "×", "Playback speed (0.1× to 4.0×)."), replayClock);
        right -= 42 * scale;
        playbackSpeed = ReplaySlider(new Rect(right - 84 * scale, top + 5 * scale, 84 * scale, 20 * scale), playbackSpeed, .1f, 4);

        // Row 2 (y = area.y + 52..76): Full-width Scrubbable Timeline with Step Ticks
        float timelineY = area.y + 52 * scale;
        float normalized = Duration > 0 ? (float)(replayTime / Duration) : 0;
        Rect timeline = new Rect(left, timelineY, width, 24 * scale);
        float changed = ReplaySlider(timeline,normalized,0,1,true);
        Color oldColor = GUI.color;
        GUI.color = new Color32(45, 212, 191, 180);
        foreach (var step in stepChanges)
        {
            if (Duration > 0)
            {
                GUI.DrawTexture(
                    new Rect(timeline.x + (float)(step.time / Duration) * timeline.width, timeline.y + 3 * scale, Mathf.Max(1.5f, 1.5f * scale), 9 * scale),
                    Texture2D.whiteTexture);
            }
        }
        GUI.color = oldColor;
        if(!timelineMouseCaptured && Mathf.Abs(changed - normalized) > .000001f)
            SetScrubNormalized(changed);

        // Row 3 (y = area.y + 88..134): Active Step / Trial / Scene Context & Shortcuts
        float infoY = area.y + 88 * scale;
        var rowConfig = (archive.Sequence?["sequences"] as Newtonsoft.Json.Linq.JArray)?.ElementAtOrDefault(referenceSample?.sequenceStep ?? -1);
        string humanScene = referenceSample != null ? ExperimentBlocks.HumanSceneName(referenceSample.scene) : null;
        string context = !string.IsNullOrEmpty(LoadError)
            ? LoadError
            : recordedDashboard != null && !string.IsNullOrEmpty(recordedDashboard.Error ?? recordedDashboard.Status)
                ? (recordedDashboard.Error ?? recordedDashboard.Status)
                : followedRig != null
                    ? $"Following {followedRig} (click empty space to release)"
                    : referenceSample == null
                        ? "No sample at this timestamp"
                        : string.Join(" · ", new[]
                        {
                            (string)rowConfig?["title"] ?? environmentLoader?.ExperimentTitle,
                            humanScene,
                            "Trial " + (referenceSample.trial + 1),
                            referenceSample.stepName,
                            referenceSample.phase
                        }.Where(v => !string.IsNullOrWhiteSpace(v)));
        GUI.Label(new Rect(left, infoY, width, 22 * scale), new GUIContent(context, context + "\n" + referenceSample?.configFile), replaySession);
        GUI.Label(
            new Rect(left, infoY + 24 * scale, width, 18 * scale),
            "Space Play/Pause  ·  ←/→ Seek  ·  N/M Step  ·  Right-drag Orbit  ·  Click animal Follow  ·  Esc Recordings",
            replayContext);

        GUI.enabled = true;
    }

    private void DrawReplayLoadProgress(float left, float top, float width, float scale)
    {
        var work = loadProgress;
        double? fraction = work?.Fraction;
        float percentWidth = fraction.HasValue ? 52 * scale : 0;
        GUI.Label(new Rect(left, top, width - percentWidth, 18 * scale), work?.Message ?? "", replayContext);
        if (fraction.HasValue)
        {
            int percent = (int)Math.Floor(100 * fraction.Value);
            GUI.Label(new Rect(left + width - percentWidth, top, percentWidth, 18 * scale), percent + "%", replayLoadPercent);
        }
        if (Event.current.type != EventType.Repaint) return;

        var track = new Rect(left, top + 22 * scale, width, 7 * scale);
        Color previous = GUI.color;
        GUI.color = new Color32(36, 49, 64, 255);
        GUI.DrawTexture(track, Texture2D.whiteTexture);
        GUI.color = new Color32(45, 212, 191, 255);
        if (fraction.HasValue)
        {
            var fill = new Rect(track.x, track.y, track.width * (float)fraction.Value, track.height);
            if (fill.width > 0) GUI.DrawTexture(fill, Texture2D.whiteTexture);
        }
        else
        {
            float span = track.width * .22f;
            float offset = Mathf.PingPong(Time.realtimeSinceStartup * .6f, 1f) * (track.width - span);
            GUI.DrawTexture(new Rect(track.x + offset, track.y, span, track.height), Texture2D.whiteTexture);
        }
        GUI.color = previous;
    }

    private void DrawReplayRunPicker(float scale)
    {
        var area = ReplayRunPickerRect(scale);
        GUI.Box(area, GUIContent.none);
        float x = area.x + 14 * scale, y = area.y + 10 * scale, w = area.width - 28 * scale;
        GUI.Label(new Rect(x, y, w, 22 * scale), "Open a recorded run", replaySession);
        y += 28 * scale;
        GUI.enabled = !loading && folderPicker == null && mediaPanel?.HasModal != true;
        GUI.SetNextControlName("Replay run folder");
        folderInput = GUI.TextField(new Rect(x, y, w, 30 * scale), folderInput);
        pathFocused = GUI.GetNameOfFocusedControl() == "Replay run folder";
        y += 38 * scale;
        if (ReplayButton(new Rect(x, y, 88 * scale, 30 * scale), "Browse…")){isPlaying=false;folderPicker=ReplayFolderPicker.ChooseAsync();}
        if (ReplayButton(new Rect(x + w - 130 * scale, y, 130 * scale, 30 * scale), "Open run folder")) { LoadSession(folderInput); showRunPicker = false; ClearPathFocus(); }
        GUI.enabled = true;
    }

    private void DrawReplayFidelity(float scale)
    {
        var details = ReplayInfoRect(scale);
        GUI.Box(details, GUIContent.none);
        float detailX = details.x + 14 * scale, detailY = details.y + 10 * scale, detailWidth = details.width - 28 * scale;
        GUI.Label(new Rect(detailX, detailY, detailWidth, 24 * scale), "Replay fidelity", replaySession);
        detailY += 28 * scale;
        string description = environmentLoader?.FidelityStatus ?? "Saved experiment context";
        float introHeight = smallStyle.CalcHeight(new GUIContent(description), detailWidth);
        GUI.Label(new Rect(detailX, detailY, detailWidth, introHeight), description, smallStyle);
        detailY += introHeight + 10 * scale;
        var viewport = new Rect(detailX, detailY, detailWidth - 22 * scale, Mathf.Max(20 * scale, details.yMax - detailY - 12 * scale));
        float contentHeight = 0;
        foreach (string warning in archive.Warnings)
            contentHeight += smallStyle.CalcHeight(new GUIContent("• " + warning), viewport.width) + 8 * scale;
        float maximum = Mathf.Max(0, contentHeight - viewport.height);
        detailScroll.y = Mathf.Clamp(detailScroll.y, 0, maximum);
        if (maximum > 0)
            detailScroll.y = GUI.VerticalScrollbar(new Rect(viewport.xMax + 4 * scale, viewport.y, 18 * scale, viewport.height), detailScroll.y, viewport.height, 0, contentHeight);
        if (Event.current.type == EventType.ScrollWheel && viewport.Contains(Event.current.mousePosition))
        {
            detailScroll.y = Mathf.Clamp(detailScroll.y + Event.current.delta.y * 20 * scale, 0, maximum);
            Event.current.Use();
        }
        GUI.BeginClip(viewport);
        float warningY = -detailScroll.y;
        foreach (string warning in archive.Warnings)
        {
            string text = "• " + warning;
            float warningHeight = smallStyle.CalcHeight(new GUIContent(text), viewport.width);
            GUI.Label(new Rect(0, warningY, viewport.width, warningHeight), text, smallStyle);
            warningY += warningHeight + 8 * scale;
        }
        GUI.EndClip();
    }

    private void DrawReplayHelp(float scale)
    {
        var area = ReplayInfoRect(scale);
        GUI.Box(area, GUIContent.none);
        float x = area.x + 14 * scale, y = area.y + 10 * scale, w = area.width - 28 * scale;
        GUI.Label(new Rect(x, y, w, 24 * scale), "Replay controls & shortcuts", replaySession);
        y += 30 * scale;
        GUI.Label(new Rect(x, y, w, 400 * scale), @"PLAYBACK
Space   Play / pause
← / →   Seek (Shift uses a larger step)
N / M   Previous / next recorded step
Esc     Return to Recordings

GOD'S-EYE CAMERA
Right drag   Orbit     ·     Middle drag   Pan     ·     Wheel   Zoom
W A S D / Q E   Translate     ·     I J K L   Look around
Fit   Frame all active tracks     ·     Click animal / blank   Follow / release

WORKSPACE & TRAILS
Drag divider   Resize first-person feeds & overview
Click feed   Focus animal camera     ·     Real / Human   Panel pixels / smooth", smallStyle);
    }

    private void DrawReplayTrails(float scale)
    {
        var area = ReplayInfoRect(scale);
        GUI.Box(area, GUIContent.none);
        float x = area.x + 14 * scale, y = area.y + 10 * scale, w = area.width - 28 * scale;
        GUI.Label(new Rect(x, y, w, 24 * scale), "Trajectory trails", replaySession);
        y += 34 * scale;
        GUI.Label(new Rect(x, y, 145 * scale, 26 * scale), "Duration · " + trailSeconds.ToString("0.0") + " s", smallStyle);
        trailSeconds = ReplaySlider(new Rect(x + 155 * scale, y + 3 * scale, w - 155 * scale, 20 * scale), trailSeconds, .25f, 120);
        y += 38 * scale;
        GUI.Label(new Rect(x, y, 145 * scale, 26 * scale), "Prominence · " + trailProminence.ToString("0.0") + "×", smallStyle);
        trailProminence = ReplaySlider(new Rect(x + 155 * scale, y + 3 * scale, w - 155 * scale, 20 * scale), trailProminence, 0, 3);
        y += 34 * scale;
        GUI.Label(new Rect(x, y, w, 40 * scale), "Duration sets visible history length. Prominence adjusts line thickness; zero hides trails.", smallStyle);
    }

    private void DrawReplayTooltip(float scale)
    {
        string tip = GUI.tooltip;
        if (string.IsNullOrWhiteSpace(tip) || replayInterface?.TooltipBox == null || Event.current == null) return;
        string trimmed = tip.Trim();
        var content = new GUIContent(trimmed);
        var style = replayInterface.TooltipBox;
        float maxWidth = Mathf.Min(360 * scale, Screen.width - 24 * scale);
        Vector2 minMax;
        style.CalcMinMaxWidth(content, out _, out minMax.x);
        float width = Mathf.Clamp(minMax.x + style.padding.horizontal + 4 * scale, 140 * scale, maxWidth);
        float height = style.CalcHeight(content, width) + 2 * scale;
        Vector2 pointer = Event.current.mousePosition;
        float x = Mathf.Clamp(pointer.x + 14 * scale, 8 * scale, Mathf.Max(8 * scale, Screen.width - width - 8 * scale));
        float y = pointer.y + height + 24 * scale <= Screen.height - 8 * scale
            ? pointer.y + 18 * scale
            : Mathf.Max(8 * scale, pointer.y - height - 12 * scale);
        bool prevEnabled = GUI.enabled;
        GUI.enabled = true;
        GUI.Box(new Rect(x, y, width, height), content, style);
        GUI.enabled = prevEnabled;
    }

    private static string Clock(double seconds) =>
        TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"hh\:mm\:ss\.f" : @"mm\:ss\.f");
}
