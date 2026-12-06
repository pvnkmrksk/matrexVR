using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        private void BuildChoiceArenaMap(VisualElement parent, JObject payload, string[] prefix, string unitShort, Action<int> onJumpToObject, bool compactWhenEmpty = false)
        {
            var card = new VisualElement { name = "choice-arena-map" };
            card.AddToClassList("visual-stage-card");
            parent.Add(card);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.flexWrap = Wrap.Wrap;
            header.style.marginBottom = 10;

            var titleLbl = new Label("2D Arena Radar");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var badgeRow = Row();
            badgeRow.Add(Pill("0° = +Z North", "muted-pill"));
            var summaryPill = Pill("0 objects", "accent");
            summaryPill.name = "choice-arena-summary-pill";
            badgeRow.Add(summaryPill);
            header.Add(badgeRow);
            card.Add(header);

            var hits = new List<ArenaMarkerHit>();
            var canvas = new VisualElement { name = "choice-arena-canvas" };
            canvas.AddToClassList("visual-stage-canvas");
            canvas.style.width = Length.Percent(100);
            canvas.style.height = compactWhenEmpty ? 168 : 264;
            canvas.style.minHeight = compactWhenEmpty ? 168 : 264;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.tooltip = "Top-down polar/Cartesian arena centered on (0, 0). Click any target marker to jump to its object card.";
            card.Add(canvas);

            var summary = new VisualElement { name = "choice-arena-summary" };
            summary.style.width = Length.Percent(100);
            summary.style.marginTop = 10;
            card.Add(summary);

            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            canvas.generateVisualContent += ctx =>
            {
                hits.Clear();
                float w = canvas.contentRect.width, h = canvas.contentRect.height;
                if (w <= 16 || h <= 16) return;
                var painter = ctx.painter2D;
                Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
                float maxPlotR = Mathf.Min(w, h) * 0.41f;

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

                // Subtle 45° diagonal spokes
                painter.lineWidth = 1f;
                painter.strokeColor = new Color(0.16f, 0.23f, 0.31f, 0.55f);
                float diag = maxPlotR * 0.70710678f;
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(-diag, -diag));
                painter.LineTo(center + new Vector2(diag, diag));
                painter.MoveTo(center + new Vector2(-diag, diag));
                painter.LineTo(center + new Vector2(diag, -diag));
                painter.Stroke();

                // 3 concentric polar range rings
                foreach (float frac in new[] { 0.33f, 0.67f, 1.0f })
                {
                    painter.strokeColor = new Color(0.22f, 0.32f, 0.43f, frac >= 1f ? 0.90f : 0.45f);
                    painter.BeginPath();
                    painter.Arc(center, maxPlotR * frac, 0f, 360f);
                    painter.Stroke();
                }

                // Cardinal N/S and W/E crosshairs
                painter.strokeColor = new Color(0.22f, 0.32f, 0.42f, 0.75f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(center.x, center.y - maxPlotR - 5f));
                painter.LineTo(new Vector2(center.x, center.y + maxPlotR + 5f));
                painter.MoveTo(new Vector2(center.x - maxPlotR - 5f, center.y));
                painter.LineTo(new Vector2(center.x + maxPlotR + 5f, center.y));
                painter.Stroke();

                // Directional sun azimuth indicator on outer ring if enabled
                if (cur?["sun"] is JObject sunObj && ExperimentBlocks.Flag(sunObj["enabled"]))
                {
                    double sunYaw = ExperimentBlocks.Number((sunObj["rotation"] as JObject)?["y"], -30);
                    float sunRad = (float)(sunYaw * Math.PI / 180.0);
                    Vector2 sunPt = center + new Vector2(Mathf.Sin(sunRad), -Mathf.Cos(sunRad)) * (maxPlotR + 2f);
                    painter.fillColor = new Color(0.98f, 0.80f, 0.22f, 0.95f);
                    painter.BeginPath();
                    painter.Arc(sunPt, 4.2f, 0f, 360f);
                    painter.Fill();
                }

                // Animal origin + heading arrow
                Vector2 animalPos = new Vector2(center.x + (float)startX * pxPerUnit, center.y - (float)startZ * pxPerUnit);
                if (!randomYaw)
                {
                    float yawRad = (float)(startYaw * Math.PI / 180.0);
                    Vector2 fwd = new Vector2(Mathf.Sin(yawRad), -Mathf.Cos(yawRad));
                    Vector2 perp = new Vector2(-fwd.y, fwd.x);
                    Vector2 tip = animalPos + fwd * 22f;
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.96f);
                    painter.lineWidth = 2f;
                    painter.BeginPath();
                    painter.MoveTo(animalPos);
                    painter.LineTo(tip);
                    painter.MoveTo(tip - fwd * 6f + perp * 3.5f);
                    painter.LineTo(tip);
                    painter.LineTo(tip - fwd * 6f - perp * 3.5f);
                    painter.Stroke();
                }
                else
                {
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.55f);
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.Arc(animalPos, 11f, 0f, 360f);
                    painter.Stroke();
                }

                painter.fillColor = new Color(0.95f, 0.98f, 1f, 1f);
                painter.BeginPath();
                painter.Arc(animalPos, 4.2f, 0f, 360f);
                painter.Fill();

                int drawLimit = Math.Min(objs.Count, 48);
                for (int i = 0; i < drawLimit; i++)
                {
                    if (!(objs[i] is JObject o)) continue;
                    ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out double ow, out bool en);
                    Vector2 pt = new Vector2(center.x + (float)ox * pxPerUnit, center.y - (float)oz * pxPerUnit);
                    float markerR = Mathf.Clamp((float)ow * pxPerUnit * 0.5f, 6f, 15f);

                    if (en && objs.Count <= 12)
                    {
                        painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.28f);
                        painter.lineWidth = 1.2f;
                        painter.BeginPath();
                        painter.MoveTo(animalPos);
                        painter.LineTo(pt);
                        painter.Stroke();
                    }

                    Color markerColor = en ? new Color(0.18f, 0.83f, 0.75f, 0.92f) : new Color(0.42f, 0.50f, 0.58f, 0.55f);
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
                    painter.lineWidth = 1.6f;
                    painter.BeginPath();
                    painter.Arc(pt, markerR, 0f, 360f);
                    painter.Stroke();

                    hits.Add(new ArenaMarkerHit { Index = i, Center = pt, RadiusPx = Mathf.Max(13f, markerR + 5f) });
                }
            };

            Label CardinalLabel(string text)
            {
                var l = new Label(text) { pickingMode = PickingMode.Ignore };
                l.style.position = UnityEngine.UIElements.Position.Absolute;
                l.style.fontSize = 10;
                l.style.unityFontStyleAndWeight = FontStyle.Bold;
                l.style.color = new Color(0.64f, 0.75f, 0.86f);
                return l;
            }

            var northLbl = CardinalLabel("N 0°");
            northLbl.style.top = 5; northLbl.style.left = Length.Percent(50); northLbl.style.translate = new Translate(Length.Percent(-50), 0);
            canvas.Add(northLbl);

            var southLbl = CardinalLabel("S ±180°");
            southLbl.style.bottom = 5; southLbl.style.left = 10;
            canvas.Add(southLbl);

            var westLbl = CardinalLabel("W −90°");
            westLbl.style.left = 8; westLbl.style.top = Length.Percent(50); westLbl.style.translate = new Translate(0, Length.Percent(-50));
            canvas.Add(westLbl);

            var eastLbl = CardinalLabel("E +90°");
            eastLbl.style.right = 8; eastLbl.style.top = Length.Percent(50); eastLbl.style.translate = new Translate(0, Length.Percent(-50));
            canvas.Add(eastLbl);

            var scaleLbl = new Label { name = "choice-arena-scale-label", pickingMode = PickingMode.Ignore };
            scaleLbl.style.position = UnityEngine.UIElements.Position.Absolute;
            scaleLbl.style.bottom = 5; scaleLbl.style.right = 10; scaleLbl.style.fontSize = 10;
            scaleLbl.style.color = new Color(0.64f, 0.75f, 0.86f);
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
                double ringR = NiceArenaRadius(maxWorldR * 1.18);
                scaleLbl.text = $"Ring: {ringR:0.##} {unitShort}";
                summaryPill.text = objs.Count == 0
                    ? $"0 objects · {unitShort}"
                    : $"{objs.Count} {(objs.Count == 1 ? "object" : "objects")} · {ringR:0.##} {unitShort}";

                int targetH = (compactWhenEmpty && objs.Count == 0) ? 156 : 260;
                canvas.style.height = targetH;
                canvas.style.minHeight = targetH;

                var poseText = new Label(randomYaw
                    ? $"Origin ({startX:0.##}, {startZ:0.##}) {unitShort} · Random initial yaw"
                    : $"Origin ({startX:0.##}, {startZ:0.##}) {unitShort} · Heading {startYaw:0.#}°");
                poseText.AddToClassList("quiet-hint");
                poseText.style.marginTop = 0;
                summary.Add(poseText);

                if (objs.Count == 0)
                {
                    var empty = new Label("Environment-only step. Add bars, spheres, or .glb models in Scene Objects.");
                    empty.AddToClassList("quiet-hint");
                    summary.Add(empty);
                }
                else if (objs.Count > 12)
                {
                    var grouped = objs.OfType<JObject>()
                        .GroupBy(o => !string.IsNullOrWhiteSpace((string)o["modelPath"]) ? Path.GetFileName((string)o["modelPath"]) : ((string)o["type"] ?? "Object"))
                        .Select(g => $"{g.Key} × {g.Count()}");
                    summary.Add(Pill($"{objs.Count} objects ({string.Join(", ", grouped.Take(3))})", "accent"));
                }
                else
                {
                    var table = new VisualElement();
                    table.AddToClassList("arena-target-table");
                    summary.Add(table);
                    for (int i = 0; i < objs.Count; i++)
                    {
                        if (!(objs[i] is JObject o)) continue;
                        int idx = i;
                        ArenaGeometryMath.ResolveObjectPlanarPose(o, out _, out double yH, out _, out double r, out double ang, out _, out bool en);
                        string kind = !string.IsNullOrWhiteSpace((string)o["modelPath"])
                            ? Path.GetFileNameWithoutExtension((string)o["modelPath"]) + " (.glb)"
                            : ((string)o["type"] ?? "Object");

                        var rowBtn = new VisualElement { name = "arena-target-row-" + idx };
                        rowBtn.AddToClassList("arena-target-row");
                        rowBtn.tooltip = $"Click to inspect Object {(idx + 1):00} ({kind}).";

                        var numLbl = new Label((idx + 1).ToString("00", CultureInfo.InvariantCulture));
                        numLbl.AddToClassList("arena-target-index");
                        rowBtn.Add(numLbl);

                        var nameLbl = new Label(kind + (en ? "" : " (off)"));
                        nameLbl.AddToClassList("arena-target-name");
                        rowBtn.Add(nameLbl);

                        var coordsLbl = new Label($"θ {ang:+0.#;-0.#;0}° · r {r:0.##} {unitShort} · h {yH:0.##}");
                        coordsLbl.AddToClassList("arena-target-coords");
                        rowBtn.Add(coordsLbl);

                        rowBtn.RegisterCallback<ClickEvent>(_ => onJumpToObject?.Invoke(idx));
                        table.Add(rowBtn);
                    }
                }
                canvas.MarkDirtyRepaint();
            }

            BindViewState(card, RebuildSummary);
            RebuildSummary();
        }

        internal void BuildSkyVisualStageCard(VisualElement stageParent, JObject payload, string[] prefix, bool prominent)
        {
            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            var card = new VisualElement { name = "step-sky-stage-card" };
            card.AddToClassList("visual-stage-card");
            stageParent.Add(card);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 10;
            var titleLbl = new Label("Sky & Horizon");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var modePill = Pill("Scene skybox", "accent");
            header.Add(modePill);
            card.Add(header);

            if (appearancePreviews)
            {
                AddSkyPreview(card, selected, prefix, fullStageWidth: true, heightPx: prominent ? 198f : 162f);
            }
            else
            {
                var paused = new Label("Live 3D & sky rendering paused. Enable '3D Previews' in the top bar to render.");
                paused.AddToClassList("quiet-hint");
                card.Add(paused);
            }

            var metaRow = Row();
            metaRow.style.flexWrap = Wrap.Wrap;
            metaRow.style.marginTop = 8;
            card.Add(metaRow);

            void RefreshSkyMeta()
            {
                metaRow.Clear();
                var cur = CurrentPayload();
                if (cur?["uniformSkyColor"] is JObject cObj)
                {
                    Color col = new Color(
                        Mathf.Clamp01((float)ExperimentBlocks.Number(cObj["r"], 0.12)),
                        Mathf.Clamp01((float)ExperimentBlocks.Number(cObj["g"], 0.12)),
                        Mathf.Clamp01((float)ExperimentBlocks.Number(cObj["b"], 0.12)));
                    modePill.text = "Solid RGB";
                    metaRow.Add(Pill("#" + ColorUtility.ToHtmlStringRGB(col), "accent"));
                }
                else if (!string.IsNullOrWhiteSpace((string)cur?["skyboxPath"]))
                {
                    string p = (string)cur["skyboxPath"];
                    double rot = ExperimentBlocks.Number(cur["panoramaRotationDegrees"], 0);
                    modePill.text = "360° Panorama";
                    metaRow.Add(Pill(Path.GetFileName(p), "accent"));
                    metaRow.Add(Pill($"North {rot:+0.#;-0.#;0}°", "muted-pill"));
                }
                else if (ExperimentBlocks.Flag(cur?["nightSky"]?["enabled"]))
                {
                    var ns = cur["nightSky"] as JObject;
                    double lat = ExperimentBlocks.Number(ns?["latitude"], 47.69);
                    double lon = ExperimentBlocks.Number(ns?["longitude"], 9.19);
                    double exp = ExperimentBlocks.Number(ns?["exposure"], 1);
                    double ny = ExperimentBlocks.Number(ns?["northYawDegrees"], 0);
                    string lt = (string)ns?["localTime"];
                    bool live = string.IsNullOrWhiteSpace(lt) || string.Equals(lt, "now", StringComparison.OrdinalIgnoreCase);
                    modePill.text = "Milky Way Sky";
                    metaRow.Add(Pill($"{lat:0.##}°, {lon:0.##}°", "accent"));
                    metaRow.Add(Pill(live ? "Live clock" : lt, "muted-pill"));
                    metaRow.Add(Pill($"Exp {exp:0.##}× · N {ny:+0.#;-0.#;0}°", "muted-pill"));
                }
                else
                {
                    modePill.text = "Scene Skybox";
                    metaRow.Add(Pill(ExperimentBlocks.HumanSceneName(ChoiceCatalogScene()), "muted-pill"));
                }

                if (cur?["sun"] is JObject sunObj && ExperimentBlocks.Flag(sunObj["enabled"]))
                {
                    metaRow.Add(Pill($"Sun {ExperimentBlocks.Number(sunObj["intensity"], 1):0.##}×", "accent"));
                }
            }

            BindViewState(card, RefreshSkyMeta);
            RefreshSkyMeta();
        }

        internal void BuildHeadingAndMotionStageCard(VisualElement stageParent, JObject payload, JObject schema, string[] prefix, string linkedScene, int? linkedStepIdx, string unitShort)
        {
            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            var card = new VisualElement { name = "step-compass-stage-card" };
            card.AddToClassList("visual-stage-card");
            stageParent.Add(card);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 10;
            var titleLbl = new Label("Heading, Sun & Closed-Loop");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var gainPill = Pill("Gain 1×", "accent");
            header.Add(gainPill);
            card.Add(header);

            var canvas = new VisualElement { name = "step-compass-canvas" };
            canvas.AddToClassList("visual-stage-canvas");
            canvas.style.width = Length.Percent(100);
            canvas.style.height = 188;
            canvas.style.minHeight = 188;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.tooltip = "Compass rose showing North alignment, directional sun azimuth/elevation, starting heading, autopilot thrust, and heading reference observation.";
            card.Add(canvas);

            var readout = new VisualElement { pickingMode = PickingMode.Ignore };
            readout.style.position = UnityEngine.UIElements.Position.Absolute;
            readout.style.left = 184;
            readout.style.right = 12;
            readout.style.top = 24;
            var readLine1 = new Label { pickingMode = PickingMode.Ignore };
            readLine1.style.fontSize = 13;
            readLine1.style.unityFontStyleAndWeight = FontStyle.Bold;
            readLine1.style.color = new Color(0.95f, 0.96f, 0.98f);
            readLine1.style.marginBottom = 4;
            readout.Add(readLine1);

            var readLine2 = new Label { pickingMode = PickingMode.Ignore };
            readLine2.style.fontSize = 11;
            readLine2.style.color = new Color(0.61f, 0.68f, 0.76f);
            readLine2.style.whiteSpace = WhiteSpace.Normal;
            readLine2.style.marginBottom = 4;
            readout.Add(readLine2);

            var readLine3 = new Label { pickingMode = PickingMode.Ignore };
            readLine3.style.fontSize = 11;
            readLine3.style.color = new Color(0.60f, 0.96f, 0.89f);
            readLine3.style.whiteSpace = WhiteSpace.Normal;
            readout.Add(readLine3);
            canvas.Add(readout);

            canvas.generateVisualContent += ctx =>
            {
                float w = canvas.contentRect.width, h = canvas.contentRect.height;
                if (w <= 20f || h <= 20f) return;
                var painter = ctx.painter2D;
                var cur = CurrentPayload();

                Vector2 c = new Vector2(Mathf.Min(92f, w * 0.28f), h * 0.5f);
                float r = Mathf.Min(68f, h * 0.38f);

                // Compass ring + 30° ticks
                painter.strokeColor = new Color(0.24f, 0.34f, 0.45f, 0.9f);
                painter.lineWidth = 1.4f;
                painter.BeginPath();
                painter.Arc(c, r, 0f, 360f);
                painter.Stroke();

                painter.lineWidth = 1f;
                for (int deg = 0; deg < 360; deg += 30)
                {
                    float rad = deg * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
                    float inner = (deg % 90 == 0) ? r - 7f : r - 4f;
                    painter.strokeColor = (deg == 0) ? new Color(0.18f, 0.83f, 0.75f, 0.95f) : new Color(0.26f, 0.36f, 0.48f, 0.75f);
                    painter.BeginPath();
                    painter.MoveTo(c + dir * inner);
                    painter.LineTo(c + dir * r);
                    painter.Stroke();
                }

                // Sky North yaw marker if shifted from 0°
                double skyYaw = ExperimentBlocks.Flag(cur?["nightSky"]?["enabled"])
                    ? ExperimentBlocks.Number(cur?["nightSky"]?["northYawDegrees"], 0)
                    : !string.IsNullOrWhiteSpace((string)cur?["skyboxPath"])
                        ? ExperimentBlocks.Number(cur?["panoramaRotationDegrees"], 0)
                        : 0;
                if (Math.Abs(skyYaw) > 0.1)
                {
                    float nyRad = (float)(skyYaw * Math.PI / 180.0);
                    Vector2 nyDir = new Vector2(Mathf.Sin(nyRad), -Mathf.Cos(nyRad));
                    painter.strokeColor = new Color(0.58f, 0.77f, 0.99f, 0.85f);
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.MoveTo(c);
                    painter.LineTo(c + nyDir * (r - 8f));
                    painter.Stroke();
                }

                // Heading observation sector if enabled
                if (ExperimentBlocks.Flag(cur?["headingReference"]?["enabled"]))
                {
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.45f);
                    painter.lineWidth = 5f;
                    painter.BeginPath();
                    painter.Arc(c, r - 12f, -130f, -50f);
                    painter.Stroke();
                }

                // Directional sun disc (projected by solar elevation)
                if (cur?["sun"] is JObject sunObj && ExperimentBlocks.Flag(sunObj["enabled"]))
                {
                    double sunPitch = ExperimentBlocks.Number((sunObj["rotation"] as JObject)?["x"], 50);
                    double sunYaw = ExperimentBlocks.Number((sunObj["rotation"] as JObject)?["y"], -30);
                    float elevFactor = Mathf.Cos(Mathf.Clamp((float)sunPitch, 0f, 88f) * Mathf.Deg2Rad);
                    float sRad = (float)(sunYaw * Math.PI / 180.0);
                    Vector2 sunPt = c + new Vector2(Mathf.Sin(sRad), -Mathf.Cos(sRad)) * (r * Mathf.Lerp(0.25f, 0.88f, elevFactor));
                    painter.fillColor = new Color(0.99f, 0.82f, 0.25f, 0.96f);
                    painter.BeginPath();
                    painter.Arc(sunPt, 5.2f, 0f, 360f);
                    painter.Fill();
                }

                // Animal initial heading / autopilot vector
                double initYaw = ExperimentBlocks.Number((cur?["initialRotation"] as JObject)?["y"], 0);
                bool randomStart = ExperimentBlocks.Flag(cur?["randomInitialRotation"]);
                bool ap = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["autopilotEnabled"], ConfigSchema.Child(schema, "autopilotEnabled")));
                if (randomStart)
                {
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.7f);
                    painter.lineWidth = 1.6f;
                    painter.BeginPath();
                    painter.Arc(c, 18f, 0f, 360f);
                    painter.Stroke();
                }
                else
                {
                    float hRad = (float)(initYaw * Math.PI / 180.0);
                    Vector2 fwd = new Vector2(Mathf.Sin(hRad), -Mathf.Cos(hRad));
                    Vector2 perp = new Vector2(-fwd.y, fwd.x);
                    Vector2 tip = c + fwd * (ap ? r * 0.68f : r * 0.52f);
                    painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.98f);
                    painter.lineWidth = 2.2f;
                    painter.BeginPath();
                    painter.MoveTo(c);
                    painter.LineTo(tip);
                    painter.MoveTo(tip - fwd * 6.5f + perp * 4f);
                    painter.LineTo(tip);
                    painter.LineTo(tip - fwd * 6.5f - perp * 4f);
                    painter.Stroke();
                }

                painter.fillColor = new Color(0.95f, 0.98f, 1f, 1f);
                painter.BeginPath();
                painter.Arc(c, 3.8f, 0f, 360f);
                painter.Fill();
            };

            var nTag = new Label("N 0°") { pickingMode = PickingMode.Ignore };
            nTag.style.position = UnityEngine.UIElements.Position.Absolute;
            nTag.style.left = 78; nTag.style.top = 6; nTag.style.fontSize = 10;
            nTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            nTag.style.color = new Color(0.60f, 0.96f, 0.89f);
            canvas.Add(nTag);

            var pillRow = Row();
            pillRow.style.flexWrap = Wrap.Wrap;
            pillRow.style.marginTop = 10;
            card.Add(pillRow);

            void RefreshCompass()
            {
                pillRow.Clear();
                var cur = CurrentPayload();
                bool yaw = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["closedLoopOrientation"], ConfigSchema.Child(schema, "closedLoopOrientation")), true);
                bool pos = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["closedLoopPosition"], ConfigSchema.Child(schema, "closedLoopPosition")), false);
                bool ap = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["autopilotEnabled"], ConfigSchema.Child(schema, "autopilotEnabled")), false);
                bool randomStart = ExperimentBlocks.Flag(cur?["randomInitialRotation"]);
                double initYaw = ExperimentBlocks.Number((cur?["initialRotation"] as JObject)?["y"], 0);

                double seqGain = 1.0;
                bool autoTrim = false;
                if (linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject st)
                {
                    seqGain = ExperimentBlocks.Number(st["gain"], 1);
                    autoTrim = ExperimentBlocks.Flag(st["autoTrim"]);
                }

                gainPill.text = $"Gain {seqGain:0.##}×" + (autoTrim ? " · Trim ON" : "");

                readLine1.text = $"Yaw {(yaw ? "Closed-Loop" : "Open-Loop")} · Pos {(pos ? "ON" : "OFF")}";
                readLine2.text = randomStart
                    ? "Random initial heading (0–360°)"
                    : $"Initial heading {initYaw:+0.#;-0.#;0}° from +Z North";

                var notes = new List<string>();
                if (ap) notes.Add($"Autopilot {ExperimentBlocks.Number(cur?["autopilotSpeed"], 5):0.#} {unitShort}/s");
                if (cur?["aglHeight"] != null && cur["aglHeight"].Type != JTokenType.Null)
                    notes.Add($"AGL {ExperimentBlocks.Number(cur["aglHeight"]):0.#} {unitShort}");
                if (ExperimentBlocks.Flag(cur?["headingReference"]?["enabled"]))
                {
                    string saveId = (string)cur?["headingReference"]?["saveAs"];
                    notes.Add($"Observe {ExperimentBlocks.Number(cur?["headingReference"]?["windowSeconds"], 10):0.#}s" + (string.IsNullOrWhiteSpace(saveId) ? "" : $" → {saveId}"));
                }
                if (ExperimentBlocks.Flag(cur?["useHeadingReference"]))
                    notes.Add("Aligned to measured heading");
                readLine3.text = notes.Count > 0 ? string.Join(" · ", notes) : "Direct stimulus coordinates";

                pillRow.Add(Pill(yaw ? "Yaw ON" : "Yaw OFF", yaw ? "accent" : "muted-pill"));
                pillRow.Add(Pill(pos ? "Position ON" : "Position OFF", pos ? "accent" : "muted-pill"));
                if (autoTrim) pillRow.Add(Pill("Auto-Trim ON", "accent"));
                int ffIdx = ForestFloorTreatment.LayoutIndex(linkedScene);
                if (ffIdx >= 0 && linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject fStep)
                {
                    int mIdx = ForestFloorTreatment.ModeIndex(fStep, selected.Root as JObject, ffIdx);
                    pillRow.Add(Pill($"{ForestFloorTreatment.Layouts[ffIdx].code} · {(mIdx >= 0 ? ForestFloorTreatment.Modes[mIdx].label : "Custom cues")}", "accent"));
                }

                canvas.MarkDirtyRepaint();
            }

            BindViewState(card, RefreshCompass);
            RefreshCompass();
        }

        internal void BuildSwarmVisualStageCard(VisualElement stageParent, JObject payload, JObject schema, string[] prefix, int? linkedStepIdx)
        {
            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            var card = new VisualElement { name = "swarm-visual-stage-card" };
            card.AddToClassList("visual-stage-card");
            stageParent.Add(card);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 10;
            var titleLbl = new Label("Swarm & Arena Stage");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var modePill = Pill("Swarm", "accent");
            header.Add(modePill);
            card.Add(header);

            var canvas = new VisualElement { name = "swarm-stage-canvas" };
            canvas.AddToClassList("visual-stage-canvas");
            canvas.style.width = Length.Percent(100);
            canvas.style.height = 220;
            canvas.style.minHeight = 220;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.tooltip = "Top-down conspecific swarm heading distribution (μ, κ) or Kannadi hexagonal virtual mirror lattice.";
            card.Add(canvas);

            var nLbl = new Label("N (+Z · 0°)") { pickingMode = PickingMode.Ignore };
            nLbl.style.position = UnityEngine.UIElements.Position.Absolute;
            nLbl.style.top = 6; nLbl.style.left = 10; nLbl.style.fontSize = 10;
            nLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nLbl.style.color = new Color(0.64f, 0.75f, 0.86f);
            canvas.Add(nLbl);

            var boundLbl = new Label { pickingMode = PickingMode.Ignore };
            boundLbl.style.position = UnityEngine.UIElements.Position.Absolute;
            boundLbl.style.bottom = 6; boundLbl.style.right = 10; boundLbl.style.fontSize = 10;
            boundLbl.style.color = new Color(0.64f, 0.75f, 0.86f);
            canvas.Add(boundLbl);

            canvas.generateVisualContent += ctx =>
            {
                float w = canvas.contentRect.width, h = canvas.contentRect.height;
                if (w <= 20f || h <= 20f) return;
                var painter = ctx.painter2D;
                Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
                float halfBox = Mathf.Min(w * 0.42f, h * 0.41f);

                var cur = CurrentPayload();
                string popMode = (string)cur?["populationMode"] ?? (selected.SchemaId == "swarm" ? "Swarm" : "Mirror");
                bool isMirrorOnly = selected.SchemaId == "kannadi" && string.Equals(popMode, "Mirror", StringComparison.OrdinalIgnoreCase);
                var sw = cur?["swarm"] as JObject ?? cur ?? new JObject();
                bool periodic = ExperimentBlocks.Flag(sw["periodicBoundary"] ?? cur?["periodicBoundary"], true);

                // Arena boundary box
                painter.lineWidth = 1.3f;
                painter.strokeColor = periodic ? new Color(0.24f, 0.52f, 0.56f, 0.85f) : new Color(0.26f, 0.36f, 0.48f, 0.85f);
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(-halfBox, -halfBox));
                painter.LineTo(center + new Vector2(halfBox, -halfBox));
                painter.LineTo(center + new Vector2(halfBox, halfBox));
                painter.LineTo(center + new Vector2(-halfBox, halfBox));
                painter.ClosePath();
                painter.Stroke();

                // Subtle center crosshairs
                painter.lineWidth = 1f;
                painter.strokeColor = new Color(0.18f, 0.25f, 0.34f, 0.65f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(center.x, center.y - halfBox));
                painter.LineTo(new Vector2(center.x, center.y + halfBox));
                painter.MoveTo(new Vector2(center.x - halfBox, center.y));
                painter.LineTo(new Vector2(center.x + halfBox, center.y));
                painter.Stroke();

                if (isMirrorOnly)
                {
                    int rings = Mathf.Clamp((int)ExperimentBlocks.Number(cur?["numberOfRings"], 0), -1, 5);
                    if (rings > 0)
                    {
                        float stepR = (halfBox * 0.84f) / rings;
                        for (int q = -rings; q <= rings; q++)
                        {
                            int r1 = Math.Max(-rings, -q - rings);
                            int r2 = Math.Min(rings, -q + rings);
                            for (int rHex = r1; rHex <= r2; rHex++)
                            {
                                if (q == 0 && rHex == 0) continue;
                                float hx = stepR * (Mathf.Sqrt(3f) * q + Mathf.Sqrt(3f) * 0.5f * rHex) / Mathf.Sqrt(3f);
                                float hz = stepR * (1.5f * rHex) / Mathf.Sqrt(3f);
                                Vector2 pt = center + new Vector2(hx, -hz);
                                if (Mathf.Abs(pt.x - center.x) > halfBox - 4f || Mathf.Abs(pt.y - center.y) > halfBox - 4f) continue;
                                painter.fillColor = new Color(0.37f, 0.92f, 0.83f, 0.78f);
                                painter.BeginPath();
                                painter.Arc(pt, 3.6f, 0f, 360f);
                                painter.Fill();
                            }
                        }
                    }
                }
                else
                {
                    double mu = ExperimentBlocks.Number(sw["mu"], 0);
                    double kappa = Math.Max(0.0, ExperimentBlocks.Number(sw["kappa"], 4));
                    float spreadDeg = kappa < 0.05 ? 180f : Mathf.Clamp(72f / Mathf.Sqrt((float)kappa + 0.25f), 7f, 165f);

                    // Concentration fan (convert compass angle 0°=up/+Z to Painter2D Arc angle 0°=+X, +90°=+Y -> screenAngle = compass - 90°)
                    float screenMu = (float)mu - 90f;
                    painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.32f);
                    painter.lineWidth = 10f;
                    painter.BeginPath();
                    painter.Arc(center, halfBox * 0.74f, screenMu - spreadDeg * 0.5f, screenMu + spreadDeg * 0.5f);
                    painter.Stroke();

                    // Mean heading vector μ
                    float muRad = (float)(mu * Math.PI / 180.0);
                    Vector2 muDir = new Vector2(Mathf.Sin(muRad), -Mathf.Cos(muRad));
                    Vector2 muPerp = new Vector2(-muDir.y, muDir.x);
                    Vector2 muTip = center + muDir * (halfBox * 0.82f);
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.95f);
                    painter.lineWidth = 2.2f;
                    painter.BeginPath();
                    painter.MoveTo(center);
                    painter.LineTo(muTip);
                    painter.MoveTo(muTip - muDir * 7f + muPerp * 4f);
                    painter.LineTo(muTip);
                    painter.LineTo(muTip - muDir * 7f - muPerp * 4f);
                    painter.Stroke();

                    // Deterministic conspecific agent chevrons
                    int sampleAgents = 26;
                    painter.strokeColor = new Color(0.62f, 0.96f, 0.90f, 0.80f);
                    painter.lineWidth = 1.4f;
                    for (int i = 0; i < sampleAgents; i++)
                    {
                        // Golden-angle spiral inside arena
                        float rr = Mathf.Sqrt((i + 0.6f) / (sampleAgents + 1f)) * (halfBox * 0.80f);
                        float theta = i * 2.399963f;
                        Vector2 pos = center + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * rr;
                        if (Vector2.Distance(pos, center) < 12f) continue;

                        float jitter = Mathf.Sin(i * 17.31f) * spreadDeg * 0.55f;
                        float aRad = ((float)mu + jitter) * Mathf.Deg2Rad;
                        Vector2 dir = new Vector2(Mathf.Sin(aRad), -Mathf.Cos(aRad));
                        Vector2 perp = new Vector2(-dir.y, dir.x);
                        Vector2 head = pos + dir * 5.5f;
                        painter.BeginPath();
                        painter.MoveTo(pos - dir * 4f);
                        painter.LineTo(head);
                        painter.MoveTo(head - dir * 3.5f + perp * 2.2f);
                        painter.LineTo(head);
                        painter.LineTo(head - dir * 3.5f - perp * 2.2f);
                        painter.Stroke();
                    }
                }

                // Tracked focal animal at center
                painter.fillColor = new Color(0.98f, 0.99f, 1f, 1f);
                painter.BeginPath();
                painter.Arc(center, 4.4f, 0f, 360f);
                painter.Fill();
            };

            var metricsRow = new VisualElement();
            metricsRow.style.flexDirection = FlexDirection.Row;
            metricsRow.style.flexWrap = Wrap.Wrap;
            metricsRow.style.marginTop = 10;
            card.Add(metricsRow);

            (VisualElement box, Label val) MakeTile(string cap, bool last = false)
            {
                var b = new VisualElement();
                b.style.flexGrow = 1; b.style.flexBasis = 92; b.style.minWidth = 82;
                b.style.paddingTop = 7; b.style.paddingBottom = 7; b.style.paddingLeft = 9; b.style.paddingRight = 9;
                b.style.marginRight = last ? 0 : 6; b.style.marginBottom = 6;
                b.style.backgroundColor = new Color(0.055f, 0.078f, 0.11f, 1f);
                b.style.borderTopWidth = 1; b.style.borderBottomWidth = 1; b.style.borderLeftWidth = 1; b.style.borderRightWidth = 1;
                b.style.borderTopColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderBottomColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderLeftColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderRightColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderTopLeftRadius = 7; b.style.borderTopRightRadius = 7; b.style.borderBottomLeftRadius = 7; b.style.borderBottomRightRadius = 7;
                var cl = new Label(cap) { style = { fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.61f, 0.68f, 0.76f), marginBottom = 2 } };
                var vl = new Label("—") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.96f, 0.98f) } };
                b.Add(cl); b.Add(vl);
                return (b, vl);
            }

            var tPop = MakeTile("POPULATION");
            var tHead = MakeTile("HEADING μ · κ");
            var tSpd = MakeTile("AGENT SPEED");
            var tLoop = MakeTile("CLOSED-LOOP", last: true);
            metricsRow.Add(tPop.box);
            metricsRow.Add(tHead.box);
            metricsRow.Add(tSpd.box);
            metricsRow.Add(tLoop.box);

            void RefreshSwarmStage()
            {
                var cur = CurrentPayload();
                string popMode = (string)cur?["populationMode"] ?? (selected.SchemaId == "swarm" ? "Swarm" : "Mirror");
                bool isMirrorOnly = selected.SchemaId == "kannadi" && string.Equals(popMode, "Mirror", StringComparison.OrdinalIgnoreCase);
                var sw = cur?["swarm"] as JObject ?? cur ?? new JObject();

                double bx = ExperimentBlocks.Number(sw["boundaryLengthX"] ?? cur?["boundaryLengthX"], 200);
                double bz = ExperimentBlocks.Number(sw["boundaryLengthZ"] ?? cur?["boundaryLengthZ"], 200);
                bool per = ExperimentBlocks.Flag(sw["periodicBoundary"] ?? cur?["periodicBoundary"], true);
                boundLbl.text = $"{(per ? "Periodic" : "Open")} {bx:0.#} × {bz:0.#}";

                if (isMirrorOnly)
                {
                    int rings = (int)ExperimentBlocks.Number(cur?["numberOfRings"], 0);
                    int replicas = rings <= 0 ? 0 : 3 * rings * (rings + 1);
                    modePill.text = "Kannadi Mirror";
                    tPop.val.text = rings <= 0 ? "Peers only" : $"{rings} rings ({replicas})";
                    tHead.val.text = "Live peer yaw";
                    tSpd.val.text = $"Hex {ExperimentBlocks.Number(cur?["hexRadius"], 10):0.#}";
                }
                else
                {
                    string cntKey = AgentCountKey(sw);
                    int cnt = (sw["agentGroups"] is JArray gr && gr.Count > 0)
                        ? gr.OfType<JObject>().Sum(g => (int)ExperimentBlocks.Number(g["count"], 128))
                        : (int)ExperimentBlocks.Number(sw[cntKey], 256);
                    string dim = (string)sw["dimension"] ?? "2D";
                    double mu = ExperimentBlocks.Number(sw["mu"], 0);
                    double kappa = ExperimentBlocks.Number(sw["kappa"], 4);
                    string spdKey = AgentSpeedKey(sw);
                    double spd = ExperimentBlocks.Number(sw[spdKey], 5);

                    modePill.text = $"{popMode} · {dim}";
                    tPop.val.text = !string.IsNullOrWhiteSpace((string)sw["trajectoryFile"]) ? "CSV Track" : $"{cnt} agents";
                    tHead.val.text = $"{mu:+0.#;-0.#;0}° · κ={kappa:0.##}";
                    tSpd.val.text = $"{spd:0.##} /s";
                }

                bool yaw = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["closedLoopOrientation"], ConfigSchema.Child(schema, "closedLoopOrientation")), true);
                bool pos = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur?["closedLoopPosition"], ConfigSchema.Child(schema, "closedLoopPosition")), false);
                double gain = linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject st ? ExperimentBlocks.Number(st["gain"], 1) : 1;
                tLoop.val.text = $"{(yaw ? "Yaw" : "Open")}{(pos ? "+Pos" : "")} · {gain:0.#}×";

                canvas.MarkDirtyRepaint();
            }

            BindViewState(card, RefreshSwarmStage);
            RefreshSwarmStage();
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
