using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>Pure planar arena coordinate conversions (0° = +Z North, +90° = +X East, clockwise from above).</summary>
    public static class ArenaGeometryMath
    {
        public static (double x, double y, double z) PolarToCartesian(double radius, double angleDegClockwiseFromNorth, double height)
        {
            double rad = angleDegClockwiseFromNorth * Math.PI / 180.0;
            double x = Math.Round(radius * Math.Sin(rad), 6);
            double z = Math.Round(radius * Math.Cos(rad), 6);
            return (x, Math.Round(height, 6), z);
        }

        public static (double radius, double angleDeg, double height) CartesianToPolar(double x, double y, double z)
        {
            double r = Math.Sqrt(x * x + z * z);
            double angle = r > 1e-9 ? Math.Atan2(x, z) * 180.0 / Math.PI : 0.0;
            return (Math.Round(r, 6), Math.Round(angle, 4), Math.Round(y, 6));
        }

        private static bool HasFiniteScalar(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return false;
            if (token is JValue jv && (jv.Type == JTokenType.Float || jv.Type == JTokenType.Integer))
            {
                double val = Convert.ToDouble(jv.Value, CultureInfo.InvariantCulture);
                return !double.IsNaN(val) && !double.IsInfinity(val);
            }
            return double.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }

        private static double ReadScalar(JToken token, double fallback = 0.0)
        {
            if (token == null || token.Type == JTokenType.Null) return fallback;
            if (token is JValue jv && (jv.Type == JTokenType.Float || jv.Type == JTokenType.Integer))
            {
                double val = Convert.ToDouble(jv.Value, CultureInfo.InvariantCulture);
                return !double.IsNaN(val) && !double.IsInfinity(val) ? val : fallback;
            }
            return double.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && !double.IsNaN(v) && !double.IsInfinity(v)
                ? v : fallback;
        }

        public static void ApplyPolarPlacement(JObject targetObj, double radius, double angleDeg, double height)
        {
            if (targetObj == null) return;
            var rRaw = new JRaw(Math.Round(radius, 6).ToString("0.######", CultureInfo.InvariantCulture));
            var aRaw = new JRaw(Math.Round(angleDeg, 6).ToString("0.######", CultureInfo.InvariantCulture));
            var hRaw = new JRaw(Math.Round(height, 6).ToString("0.######", CultureInfo.InvariantCulture));

            if (targetObj["polar"] is JObject pol)
            {
                pol["radius"] = rRaw;
                pol["angle"] = aRaw;
                pol["height"] = hRaw;
                return;
            }

            if (!(targetObj["position"] is JObject pos))
            {
                pos = new JObject();
                targetObj["position"] = pos;
            }
            pos["radius"] = rRaw;
            pos["angle"] = aRaw;
            pos["height"] = hRaw;
            // ChoiceController.Position.HasExplicitCoordinates() overrides radius/angle when x, y, z are all non-null.
            // Null out x/y/z so polar coordinates govern runtime placement while keeping canonical Choice schema shape.
            pos["x"] = JValue.CreateNull();
            pos["y"] = JValue.CreateNull();
            pos["z"] = JValue.CreateNull();
        }

        public static void ResolveObjectPlanarPose(
            JObject obj,
            out double x,
            out double y,
            out double z,
            out double radius,
            out double angleDeg,
            out double approxWidth,
            out bool enabled)
        {
            x = 0; y = 0; z = 0; radius = 0; angleDeg = 0; approxWidth = 1.0; enabled = true;
            if (obj == null) return;
            enabled = obj["enabled"] == null || obj["enabled"].Type != JTokenType.Boolean || (bool)obj["enabled"];

            if (obj["polar"] is JObject polar && (HasFiniteScalar(polar["radius"]) || HasFiniteScalar(polar["angle"])))
            {
                radius = ReadScalar(polar["radius"], 0);
                angleDeg = ReadScalar(polar["angle"], 0);
                y = ReadScalar(polar["height"], 0);
                var cart = PolarToCartesian(radius, angleDeg, y);
                x = cart.x; z = cart.z;
            }
            else if (obj["position"] is JObject pos)
            {
                // ChoiceController.Position uses Cartesian when x/y/z (or x/z in CaptureAuthoredTargets) are non-null,
                // and polar {radius, angle, height} when x/y/z are null or omitted.
                bool hasExplicitCartesian = (HasFiniteScalar(pos["x"]) && HasFiniteScalar(pos["y"]) && HasFiniteScalar(pos["z"]))
                    || (HasFiniteScalar(pos["x"]) && HasFiniteScalar(pos["z"]));
                if (hasExplicitCartesian)
                {
                    x = ReadScalar(pos["x"], 0);
                    y = ReadScalar(pos["y"], 0);
                    z = ReadScalar(pos["z"], 0);
                    var pol = CartesianToPolar(x, y, z);
                    radius = pol.radius; angleDeg = pol.angleDeg;
                }
                else if (HasFiniteScalar(pos["radius"]) || HasFiniteScalar(pos["angle"]) || HasFiniteScalar(pos["height"]))
                {
                    radius = ReadScalar(pos["radius"], 0);
                    angleDeg = ReadScalar(pos["angle"], 0);
                    y = ReadScalar(pos["height"], 0);
                    var cart = PolarToCartesian(radius, angleDeg, y);
                    x = cart.x; z = cart.z;
                }
            }
            else if (obj["pos"] is JArray arr && arr.Count >= 3)
            {
                x = ReadScalar(arr[0], 0);
                y = ReadScalar(arr[1], 0);
                z = ReadScalar(arr[2], 0);
                var pol = CartesianToPolar(x, y, z);
                radius = pol.radius; angleDeg = pol.angleDeg;
            }

            if (obj["targetSizeMeters"] != null && obj["targetSizeMeters"].Type != JTokenType.Null)
                approxWidth = Math.Max(0.05, ReadScalar(obj["targetSizeMeters"], 1.0));
            else if (obj["visualAngleDegrees"] != null && obj["visualAngleDegrees"].Type != JTokenType.Null && radius > 0)
            {
                double halfRad = Math.Max(0.5, Math.Min(89.0, ReadScalar(obj["visualAngleDegrees"], 10.0) * 0.5)) * Math.PI / 180.0;
                approxWidth = Math.Max(0.05, 2.0 * radius * Math.Tan(halfRad));
            }
            else if (obj["scale"] is JObject scale)
                approxWidth = Math.Max(0.05, Math.Max(Math.Abs(ReadScalar(scale["x"], 1.0)), Math.Abs(ReadScalar(scale["z"], 1.0))));
        }
    }

    public sealed partial class ConfigWorkbench
    {
        private struct ArenaMarkerHit
        {
            public int Index;
            public Vector2 Center;
            public float RadiusPx;
        }

        private void BuildChoiceArenaMap(VisualElement parent, JObject payload, string[] prefix, string unitShort, Action<int> onJumpToObject)
        {
            var card = new VisualElement { name = "choice-arena-map" };
            card.AddToClassList("arena-map-card");
            parent.Add(card);

            var head = Row("property-card-header");
            card.Add(head);
            head.Add(new WorkbenchIcon("overview"));
            var title = new Label("2D Choice Arena Map (Top-Down)");
            title.AddToClassList("property-card-title");
            head.Add(title);
            head.Add(Pill("0° = +Z North · +90° = +X East", "muted-pill"));

            var editObjectsBtn = StudioButton("Edit Objects & Sky", "palette", () => { settingsTab = "Appearance"; BuildContent(); }, "quiet");
            editObjectsBtn.name = "arena-map-open-objects";
            editObjectsBtn.tooltip = "Switch to Objects & Sky to add targets, change 3D models, or edit surface colors.";
            head.Add(editObjectsBtn);

            var layout = Row("arena-map-layout");
            card.Add(layout);

            var hits = new List<ArenaMarkerHit>();
            var canvas = new VisualElement { name = "choice-arena-canvas" };
            canvas.AddToClassList("arena-map-canvas");
            canvas.tooltip = "Top-down arena view centered on (0, 0). Click any object marker to jump to its inspector card.";
            layout.Add(canvas);

            var summary = new VisualElement { name = "choice-arena-summary" };
            summary.AddToClassList("arena-map-summary");
            layout.Add(summary);

            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            canvas.generateVisualContent += ctx =>
            {
                hits.Clear();
                float w = canvas.contentRect.width, h = canvas.contentRect.height;
                if (w <= 10 || h <= 10) return;
                var painter = ctx.painter2D;
                Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
                float maxPlotR = Mathf.Min(w, h) * 0.42f;

                var cur = CurrentPayload();
                var objs = cur?["objects"] as JArray ?? new JArray();
                double startX = ExperimentBlocks.Number((cur?["initialPosition"] as JObject)?["x"], 0);
                double startZ = ExperimentBlocks.Number((cur?["initialPosition"] as JObject)?["z"], 0);
                double startYaw = ExperimentBlocks.Number((cur?["initialRotation"] as JObject)?["y"], 0);
                bool randomYaw = ExperimentBlocks.Flag(cur?["randomInitialRotation"]);

                double maxWorldR = Math.Max(1.0, Math.Sqrt(startX * startX + startZ * startZ));
                for (int i = 0; i < objs.Count; i++)
                {
                    if (!(objs[i] is JObject o)) continue;
                    ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out double ow, out _);
                    double dist = Math.Sqrt(ox * ox + oz * oz) + ow * 0.5;
                    if (dist > maxWorldR) maxWorldR = dist;
                }
                double niceMax = NiceArenaRadius(maxWorldR * 1.18);
                float pxPerUnit = (float)(maxPlotR / niceMax);

                // Radar rings (0.5× and 1.0× niceMax)
                painter.lineWidth = 1f;
                foreach (float frac in new[] { 0.5f, 1.0f })
                {
                    painter.strokeColor = new Color(0.22f, 0.31f, 0.40f, frac >= 1f ? 0.85f : 0.55f);
                    painter.BeginPath();
                    painter.Arc(center, maxPlotR * frac, 0f, 360f);
                    painter.Stroke();
                }

                // N/S & E/W axes
                painter.strokeColor = new Color(0.20f, 0.28f, 0.36f, 0.65f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(center.x, center.y - maxPlotR - 6f));
                painter.LineTo(new Vector2(center.x, center.y + maxPlotR + 6f));
                painter.MoveTo(new Vector2(center.x - maxPlotR - 6f, center.y));
                painter.LineTo(new Vector2(center.x + maxPlotR + 6f, center.y));
                painter.Stroke();

                // Animal origin + heading arrow
                Vector2 animalPos = new Vector2(center.x + (float)startX * pxPerUnit, center.y - (float)startZ * pxPerUnit);
                if (!randomYaw)
                {
                    float yawRad = (float)(startYaw * Math.PI / 180.0);
                    Vector2 fwd = new Vector2(Mathf.Sin(yawRad), -Mathf.Cos(yawRad));
                    Vector2 tip = animalPos + fwd * 22f;
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.95f);
                    painter.lineWidth = 2f;
                    painter.BeginPath();
                    painter.MoveTo(animalPos);
                    painter.LineTo(tip);
                    painter.Stroke();
                }
                painter.fillColor = new Color(0.95f, 0.98f, 1f, 1f);
                painter.BeginPath();
                painter.Arc(animalPos, 4.5f, 0f, 360f);
                painter.Fill();

                // Object markers (suppress drawing hundreds if forest clutter > 40; plot up to 48 cleanly)
                int drawLimit = Math.Min(objs.Count, 48);
                for (int i = 0; i < drawLimit; i++)
                {
                    if (!(objs[i] is JObject o)) continue;
                    ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out double ow, out bool en);
                    Vector2 pt = new Vector2(center.x + (float)ox * pxPerUnit, center.y - (float)oz * pxPerUnit);
                    float markerR = Mathf.Clamp((float)ow * pxPerUnit * 0.5f, 5.5f, 15f);

                    if (en && objs.Count <= 12)
                    {
                        painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.25f);
                        painter.lineWidth = 1f;
                        painter.BeginPath();
                        painter.MoveTo(animalPos);
                        painter.LineTo(pt);
                        painter.Stroke();
                    }

                    Color markerColor = en ? new Color(0.18f, 0.83f, 0.75f, 0.92f) : new Color(0.42f, 0.50f, 0.58f, 0.45f);
                    if (en && o["appearance"] is JObject app && ExperimentBlocks.Flag(app["enabled"]) && app["color"] is JObject col)
                    {
                        markerColor = new Color(
                            Mathf.Clamp01((float)ExperimentBlocks.Number(col["r"], 0.2)),
                            Mathf.Clamp01((float)ExperimentBlocks.Number(col["g"], 0.8)),
                            Mathf.Clamp01((float)ExperimentBlocks.Number(col["b"], 0.75)),
                            0.95f);
                    }
                    painter.fillColor = markerColor;
                    painter.BeginPath();
                    painter.Arc(pt, markerR, 0f, 360f);
                    painter.Fill();

                    painter.strokeColor = new Color(0.06f, 0.09f, 0.12f, 0.95f);
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.Arc(pt, markerR, 0f, 360f);
                    painter.Stroke();

                    hits.Add(new ArenaMarkerHit { Index = i, Center = pt, RadiusPx = Mathf.Max(12f, markerR + 4f) });
                }
            };

            // Compass labels on canvas
            var northLbl = new Label("N (+Z · 0°)") { pickingMode = PickingMode.Ignore };
            northLbl.style.position = UnityEngine.UIElements.Position.Absolute;
            northLbl.style.top = 4; northLbl.style.left = 8; northLbl.style.fontSize = 10;
            northLbl.style.color = new Color(0.58f, 0.70f, 0.82f);
            canvas.Add(northLbl);

            var scaleLbl = new Label { name = "choice-arena-scale-label", pickingMode = PickingMode.Ignore };
            scaleLbl.style.position = UnityEngine.UIElements.Position.Absolute;
            scaleLbl.style.bottom = 4; scaleLbl.style.right = 8; scaleLbl.style.fontSize = 10;
            scaleLbl.style.color = new Color(0.58f, 0.70f, 0.82f);
            canvas.Add(scaleLbl);

            canvas.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || onJumpToObject == null) return;
                Vector2 local = evt.localPosition;
                int best = -1;
                float bestDist = float.MaxValue;
                foreach (var hit in hits)
                {
                    float d = Vector2.Distance(local, hit.Center);
                    if (d <= hit.RadiusPx && d < bestDist) { bestDist = d; best = hit.Index; }
                }
                if (best >= 0) { onJumpToObject(best); evt.StopPropagation(); }
            });

            void RebuildSummary()
            {
                summary.Clear();
                var cur = CurrentPayload();
                var objs = cur?["objects"] as JArray ?? new JArray();
                double startX = ExperimentBlocks.Number((cur?["initialPosition"] as JObject)?["x"], 0);
                double startZ = ExperimentBlocks.Number((cur?["initialPosition"] as JObject)?["z"], 0);
                double startYaw = ExperimentBlocks.Number((cur?["initialRotation"] as JObject)?["y"], 0);
                bool randomYaw = ExperimentBlocks.Flag(cur?["randomInitialRotation"]);

                double maxWorldR = Math.Max(1.0, Math.Sqrt(startX * startX + startZ * startZ));
                foreach (var item in objs.OfType<JObject>())
                {
                    ArenaGeometryMath.ResolveObjectPlanarPose(item, out double ox, out _, out double oz, out _, out _, out double ow, out _);
                    maxWorldR = Math.Max(maxWorldR, Math.Sqrt(ox * ox + oz * oz) + ow * 0.5);
                }
                scaleLbl.text = $"Outer ring: {NiceArenaRadius(maxWorldR * 1.18):0.##} {unitShort}";

                var poseText = new Label(randomYaw
                    ? $"Animal start: ({startX:0.##}, {startZ:0.##}) {unitShort} · Random starting yaw"
                    : $"Animal start: ({startX:0.##}, {startZ:0.##}) {unitShort} · Heading {startYaw:0.#}°");
                poseText.AddToClassList("quiet-hint");
                summary.Add(poseText);

                if (objs.Count == 0)
                {
                    var empty = new Label("Environment-only world (0 discrete objects). Open Objects & Sky to place bars, spheres, scene prefabs, or .glb models.");
                    empty.AddToClassList("quiet-hint");
                    summary.Add(empty);
                }
                else if (objs.Count > 12)
                {
                    var grouped = objs.OfType<JObject>()
                        .GroupBy(o => !string.IsNullOrWhiteSpace((string)o["modelPath"]) ? System.IO.Path.GetFileName((string)o["modelPath"]) : ((string)o["type"] ?? "Object"))
                        .Select(g => $"{g.Key} × {g.Count()}");
                    summary.Add(Pill($"{objs.Count} scenery objects ({string.Join(", ", grouped.Take(4))})", "accent"));
                    var hint = new Label("Large scenery array plotted on the radar map. Open Objects & Sky to inspect or edit individual items.");
                    hint.AddToClassList("quiet-hint");
                    summary.Add(hint);
                }
                else
                {
                    var chips = Row();
                    chips.style.flexWrap = Wrap.Wrap;
                    summary.Add(chips);
                    for (int i = 0; i < objs.Count; i++)
                    {
                        if (!(objs[i] is JObject o)) continue;
                        int idx = i;
                        ArenaGeometryMath.ResolveObjectPlanarPose(o, out _, out _, out _, out double r, out double ang, out _, out bool en);
                        string kind = !string.IsNullOrWhiteSpace((string)o["modelPath"])
                            ? System.IO.Path.GetFileNameWithoutExtension((string)o["modelPath"])
                            : ((string)o["type"] ?? "Object");
                        var chip = StudioButton($"{(idx + 1):00} · {kind} · {ang:+0.#;-0.#;0}° · {r:0.##} {unitShort}", "object",
                            () => onJumpToObject?.Invoke(idx), en ? "quiet" : null);
                        chip.tooltip = $"Click to edit Object {idx + 1} ({kind}) in Objects & Sky.";
                        chips.Add(chip);
                    }
                }
                canvas.MarkDirtyRepaint();
            }

            BindViewState(card, RebuildSummary);
        }

        private static double NiceArenaRadius(double raw)
        {
            if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return 10.0;
            double exp = Math.Pow(10.0, Math.Floor(Math.Log10(raw)));
            double frac = raw / exp;
            double step = frac <= 1.0 ? 1.0 : frac <= 2.0 ? 2.0 : frac <= 5.0 ? 5.0 : 10.0;
            return step * exp;
        }
    }
}
