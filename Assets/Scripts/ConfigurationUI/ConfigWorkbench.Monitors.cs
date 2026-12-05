using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private void BuildMonitorCalibration(VisualElement parent, JObject original, int index)
        {
            string id = (string)original["vrId"] ?? "VR" + (index + 1);
            JObject Rig() => (JObject)Workspace.System.Root["configs"][index];

            var card = WorkbenchComponents.SectionCard(
                $"{id} · Multi-Monitor Enclosure",
                "Map each camera face to a native-resolution display output.",
                "monitor-array",
                wide: true,
                name: "monitor-calibration-" + id);
            card.style.maxWidth = StyleKeyword.None;
            parent.Add(card);

            var shapeChoices = new List<string> { "Triangular prism · 3 faces", "Cuboid · 4 faces" };
            var shape = new DropdownField(shapeChoices, MonitorCalibrationProfile.Shape(original) == "triangle" ? 0 : 1)
            {
                name = "monitor-shape-" + id,
                tooltip = "Triangular prism uses three 120° horizontal views (F/L/R); Cuboid uses four 90° views (F/L/R/B)."
            };
            shape.style.width = 240;
            card.Add(WorkbenchComponents.FormRow("Enclosure geometry", shape, compact: true));

            var plan = new MonitorCalibrationDiagram { name = "monitor-plan-" + id };
            card.Add(plan);
            BindViewState(plan, () => plan.SetLayout(MonitorCalibrationProfile.Shape(Rig()), MonitorCalibrationProfile.Faces(Rig())));

            var facesContainer = new VisualElement { name = "monitor-faces-" + id };
            card.Add(facesContainer);

            shape.RegisterValueChangedCallback(e => StudioEdit(
                Workspace.System,
                r => MonitorCalibrationProfile.SetShape((JObject)r, (JObject)r["configs"][index], e.newValue.StartsWith("Triangular", StringComparison.Ordinal) ? "triangle" : "cuboid"),
                rebuild: true));
            BindViewState(shape, () => shape.SetValueWithoutNotify(MonitorCalibrationProfile.Shape(Rig()) == "triangle" ? shapeChoices[0] : shapeChoices[1]));

            foreach (string faceName in new[] { "F", "L", "R", "B" })
            {
                string face = faceName;
                JObject Current() => MonitorCalibrationProfile.Faces(Rig()).FirstOrDefault(f => (string)f["face"] == face);
                var initialFace = Current();
                // Progressive reveal: hide unused Back face in 3-monitor triangular prism while retaining saved calibration in JSON
                if (initialFace == null) continue;

                void Edit(Action<JObject> update)
                {
                    StudioEdit(Workspace.System, r =>
                    {
                        var rig = (JObject)r["configs"][index];
                        var current = MonitorCalibrationProfile.Faces(rig).FirstOrDefault(f => (string)f["face"] == face);
                        if (current == null) return;
                        var value = (JObject)current.DeepClone();
                        update(value);
                        MonitorCalibrationProfile.SetFace(
                            rig,
                            face,
                            DesktopApparatusProfile.Integer(value["targetDisplay"], 0),
                            DesktopApparatusProfile.Integer(value["width"], 1920),
                            DesktopApparatusProfile.Integer(value["height"], 1080),
                            (string)value["orientation"] ?? "landscape",
                            (string)value["displayName"] ?? "");
                    }, false);
                }

                var row = new VisualElement { name = "monitor-face-" + id + "-" + face };
                row.AddToClassList("monitor-face-card");
                facesContainer.Add(row);

                var faceHead = Row();
                faceHead.style.justifyContent = Justify.SpaceBetween;
                faceHead.Add(SessionHeading(DesktopApparatusProfile.FaceName(face[0]) + $" ({face})", "monitor-array"));

                var adopt = StudioButton("Use connected display", "monitor-array", () =>
                {
                    var value = Current();
                    if (value == null) return;
                    int output = DesktopApparatusProfile.Integer(value["targetDisplay"], -1);
                    if (output < 0 || output >= Display.displays.Length)
                        throw new InvalidOperationException("That output is not connected. You can still save a planned calibration.");
                    var attached = Display.displays[output];
                    int w = attached.systemWidth, h = attached.systemHeight;
                    if (w <= 0 || h <= 0)
                        throw new InvalidOperationException("The operating system has not reported usable output dimensions.");
                    Edit(v =>
                    {
                        v["width"] = w;
                        v["height"] = h;
                        v["orientation"] = h > w ? "portrait" : "landscape";
                        v["displayName"] = MonitorOutputName(output);
                    });
                }, "quiet");
                adopt.name = "monitor-adopt-" + id + "-" + face;
                adopt.tooltip = "Copy this connected output's current OS/Unity pixel dimensions and orientation into the saved calibration.";
                faceHead.Add(adopt);
                row.Add(faceHead);

                var controls = Row("apparatus-grid");
                row.Add(controls);

                var display = ApparatusInteger(
                    "Display #",
                    "monitor-display-" + id + "-" + face,
                    DesktopApparatusProfile.Integer(initialFace["targetDisplay"], 0) + 1,
                    value => Edit(v => { v["targetDisplay"] = value - 1; v["displayName"] = ""; }),
                    "1-based Unity output display number (stored 0-based in system JSON).",
                    1, 8);
                controls.Add(display);

                var width = ApparatusInteger(
                    "Width (px)",
                    "monitor-width-" + id + "-" + face,
                    DesktopApparatusProfile.Integer(initialFace["width"], 1920),
                    value => Edit(v => v["width"] = value),
                    "Expected output width in pixels.",
                    1, 32768);
                controls.Add(width);

                var height = ApparatusInteger(
                    "Height (px)",
                    "monitor-height-" + id + "-" + face,
                    DesktopApparatusProfile.Integer(initialFace["height"], 1080),
                    value => Edit(v => v["height"] = value),
                    "Expected output height in pixels.",
                    1, 32768);
                controls.Add(height);

                var orientation = new DropdownField(
                    "Orientation",
                    new List<string> { "Landscape", "Portrait" },
                    (string)initialFace["orientation"] == "portrait" ? 1 : 0)
                {
                    name = "monitor-orientation-" + id + "-" + face,
                    tooltip = "Expected OS display rotation; swaps width/height when toggled."
                };
                orientation.AddToClassList("apparatus-input");
                controls.Add(orientation);
                orientation.RegisterValueChangedCallback(e => Edit(v =>
                {
                    string value = e.newValue == "Portrait" ? "portrait" : "landscape";
                    int w = DesktopApparatusProfile.Integer(v["width"], 1920), h = DesktopApparatusProfile.Integer(v["height"], 1080);
                    if ((value == "portrait" && w > h) || (value == "landscape" && h > w)) { v["width"] = h; v["height"] = w; }
                    v["orientation"] = value;
                }));

                var state = SessionLabel("", "apparatus-note");
                state.name = "monitor-state-" + id + "-" + face;
                row.Add(state);

                BindViewState(display, () =>
                {
                    var v = Current();
                    if (v != null && display.panel?.focusController.focusedElement != display &&
                        !display.Contains(display.panel?.focusController.focusedElement as VisualElement))
                        display.SetValueWithoutNotify(DesktopApparatusProfile.Integer(v["targetDisplay"], 0) + 1);
                });
                BindViewState(width, () => RefreshMonitorInteger(width, Current()?["width"]));
                BindViewState(height, () => RefreshMonitorInteger(height, Current()?["height"]));
                BindViewState(orientation, () => orientation.SetValueWithoutNotify((string)Current()?["orientation"] == "portrait" ? "Portrait" : "Landscape"));
                BindViewState(state, () =>
                {
                    var value = Current();
                    if (value == null) { adopt.SetEnabled(false); return; }
                    int output = DesktopApparatusProfile.Integer(value["targetDisplay"], -1);
                    bool connected = output >= 0 && output < Display.displays.Length;
                    adopt.SetEnabled(connected);
                    if (!connected)
                    {
                        state.text = "Planned output · not currently connected.";
                        return;
                    }
                    var attached = Display.displays[output];
                    bool same = attached.systemWidth == DesktopApparatusProfile.Integer(value["width"], 0) &&
                        attached.systemHeight == DesktopApparatusProfile.Integer(value["height"], 0);
                    state.text = "Connected · " + attached.systemWidth + " × " + attached.systemHeight + " px" +
                        (same ? " · matches calibration" : " · differs from saved calibration") + " · " + MonitorOutputName(output);
                });
            }

            card.Add(SessionLabel(
                "Verify physical monitor numbering after reconnecting cables. Unity exposes up to 8 native displays.",
                "apparatus-note"));
        }

        private static string MonitorOutputName(int output) =>
            "Unity output " + (output + 1) + " (verify physical identity)";

        private static void RefreshMonitorInteger(IntegerField field, JToken token)
        {
            if (token == null) return;
            var focused = field.panel?.focusController.focusedElement as VisualElement;
            if (focused == field || focused != null && field.Contains(focused)) return;
            field.SetValueWithoutNotify(DesktopApparatusProfile.Integer(token, field.value));
        }
    }

    /// <summary>Top-view calibration diagram; never creates cameras or activates native outputs.</summary>
    internal sealed class MonitorCalibrationDiagram : VisualElement
    {
        private string shape = "cuboid";
        private readonly Dictionary<string, Label> labels = new Dictionary<string, Label>();

        public MonitorCalibrationDiagram()
        {
            AddToClassList("monitor-plan");
            foreach (string face in new[] { "F", "L", "R", "B" })
            {
                var label = new Label { name = "monitor-plan-face-" + face };
                label.AddToClassList("monitor-plan-label");
                labels[face] = label;
                Add(label);
            }
            var animal = new Label("↑\nAnimal");
            animal.AddToClassList("monitor-plan-animal");
            Add(animal);
            generateVisualContent += context =>
            {
                float w = contentRect.width, h = contentRect.height;
                if (w <= 0 || h <= 0) return;
                var painter = context.painter2D;
                painter.strokeColor = new Color(.18f, .83f, .75f);
                painter.lineWidth = 3;
                painter.BeginPath();
                if (shape == "triangle")
                {
                    painter.MoveTo(new Vector2(w * .27f, h * .18f));
                    painter.LineTo(new Vector2(w * .73f, h * .18f));
                    painter.LineTo(new Vector2(w * .5f, h * .82f));
                }
                else
                {
                    painter.MoveTo(new Vector2(w * .28f, h * .2f));
                    painter.LineTo(new Vector2(w * .72f, h * .2f));
                    painter.LineTo(new Vector2(w * .72f, h * .8f));
                    painter.LineTo(new Vector2(w * .28f, h * .8f));
                }
                painter.ClosePath();
                painter.Stroke();
            };
        }

        public void SetLayout(string arrangement, IEnumerable<JObject> faces)
        {
            shape = arrangement;
            var active = faces.GroupBy(f => (string)f["face"]).ToDictionary(g => g.Key, g => g.First());
            foreach (var entry in labels)
            {
                bool used = active.TryGetValue(entry.Key, out var face);
                entry.Value.style.visibility = used ? Visibility.Visible : Visibility.Hidden;
                if (used)
                {
                    entry.Value.text = DesktopApparatusProfile.FaceName(entry.Key[0]) + " · #" +
                        (DesktopApparatusProfile.Integer(face["targetDisplay"], 0) + 1) + "\n" +
                        face["width"] + " × " + face["height"];
                }
                float left = entry.Key == "L" ? 0 : entry.Key == "R" ? 76 : 38;
                float top = entry.Key == "F" ? 0 : entry.Key == "B" ? 82 : 43;
                entry.Value.style.left = Length.Percent(left);
                entry.Value.style.top = Length.Percent(top);
            }
            MarkDirtyRepaint();
        }
    }
}
