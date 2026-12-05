using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool showAll16VisibilityRigs;

        private bool TryVisibilityControl(ConfigDocument document, string[] path, out VisualElement control)
        {
            control = null;
            if (path.Last() != ExperimentVisibility.Field) return false;
            control = BuildVisibilityMatrixControl(document, path, includeEnableToggle: true);
            return true;
        }

        internal VisualElement BuildVisibilityMatrixControl(ConfigDocument document, string[] path, bool includeEnableToggle)
        {
            var panel = new VisualElement { name = "visibility-matrix-editor" };

            var defaults = ExperimentVisibility.Default();
            JObject Value() => ConfigDocument.At(document.Root, path) as JObject ?? defaults;
            bool Enabled() => Value()["enabled"]?.Type == JTokenType.Boolean && (bool)Value()["enabled"];
            JArray Rows() => Value()["rows"] as JArray;
            void Edit(Action<JObject> change) => StudioEdit(document, root =>
            {
                if (!(ConfigDocument.At(root, path) is JObject)) AssignAt(root, path, defaults.DeepClone());
                change((JObject)ConfigDocument.At(root, path));
            }, false);

            var active = (Workspace.System.Root["configs"] as JArray ?? new JArray()).OfType<JObject>()
                .Select(rig => RuntimeRigRegistry.ParseIndex((string)rig["vrId"])).Where(index => index > 0).ToHashSet();
            int required = active.DefaultIfEmpty(1).Max();

            var topBar = Row();
            topBar.style.flexWrap = Wrap.Wrap;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.marginBottom = 8;
            panel.Add(topBar);

            var description = new Label("Rows are observer rigs; columns are visible VR population layers. Ground, sky, and private Choice objects keep normal visibility.");
            description.AddToClassList("quiet-hint");
            description.style.flexGrow = 1;
            description.style.flexBasis = 260;
            description.style.marginRight = 12;

            if (includeEnableToggle)
            {
                var enabled = StateSwitch(Enabled(), value => Edit(matrix => matrix["enabled"] = value), "visibility-matrix-enabled");
                enabled.text = "Enable custom visibility matrix";
                topBar.Add(enabled);
                BindViewState(enabled, () => enabled.SetValueWithoutNotify(Enabled()));
            }
            else
            {
                topBar.Add(description);
            }

            var showAllSwitch = StateSwitch(showAll16VisibilityRigs, next =>
            {
                showAll16VisibilityRigs = next;
                RebuildPreservingView();
            }, "visibility-show-all-16");
            showAllSwitch.text = $"Show all 16 VRs (configured: {required})";
            showAllSwitch.tooltip = "By default the matrix shows your configured VR count. Enable to view all 16 rig slots.";
            topBar.Add(showAllSwitch);

            if (includeEnableToggle)
                panel.Add(description);

            var actions = Row();
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.marginBottom = 8;
            panel.Add(actions);

            var allPeers = StudioButton("All Peers", "reset", () => Edit(matrix =>
            {
                int dimension = Math.Min(RuntimeRigRegistry.MaximumRigCount, Math.Max(required, (matrix["rows"] as JArray)?.Count ?? RuntimeRigRegistry.MaximumRigCount));
                matrix["rows"] = ExperimentVisibility.Default(dimension)["rows"];
            }), "quiet");
            allPeers.tooltip = "Allow every configured VR rig to see every peer population layer.";
            actions.Add(allPeers);

            var selfOnly = StudioButton("Self Only (Isolated)", "person", () => Edit(matrix =>
            {
                int dimension = Math.Min(RuntimeRigRegistry.MaximumRigCount, Math.Max(required, (matrix["rows"] as JArray)?.Count ?? RuntimeRigRegistry.MaximumRigCount));
                matrix["rows"] = new JArray(Enumerable.Range(0, dimension)
                    .Select(r => new JArray(Enumerable.Range(0, dimension).Select(c => r == c))));
            }), "quiet");
            selfOnly.tooltip = "Diagonal matrix: each observer VR sees only its own population layer.";
            actions.Add(selfOnly);

            var noneBtn = StudioButton("None", "stop", () => Edit(matrix =>
            {
                int dimension = Math.Min(RuntimeRigRegistry.MaximumRigCount, Math.Max(required, (matrix["rows"] as JArray)?.Count ?? RuntimeRigRegistry.MaximumRigCount));
                matrix["rows"] = new JArray(Enumerable.Range(0, dimension)
                    .Select(_ => new JArray(Enumerable.Repeat(false, dimension))));
            }), "quiet");
            noneBtn.tooltip = "Hide all per-rig population layers.";
            actions.Add(noneBtn);

            var resizeBtn = StudioButton($"Match Configured VRs ({required}×{required})", "system", () => Edit(matrix =>
            {
                var previous = matrix["rows"] as JArray;
                var next = (JArray)ExperimentVisibility.Default(required)["rows"];
                for (int row = 0; row < Math.Min(required, previous?.Count ?? 0); row++)
                    if (previous[row] is JArray columns)
                        for (int column = 0; column < Math.Min(required, columns.Count); column++)
                            next[row][column] = columns[column].DeepClone();
                matrix["rows"] = next;
            }), "quiet");
            resizeBtn.tooltip = $"Resize rows[][] to match the {required} configured VR {(required == 1 ? "rig" : "rigs")}.";
            actions.Add(resizeBtn);
            BindViewState(actions, () => actions.SetEnabled(Enabled()));

            int visibleDimension = showAll16VisibilityRigs
                ? RuntimeRigRegistry.MaximumRigCount
                : Math.Min(RuntimeRigRegistry.MaximumRigCount, Math.Max(1, required));

            var table = new VisualElement { name = "visibility-matrix-grid" };
            panel.Add(table);

            Label CellLabel(string text, float width, bool isActiveRig = true)
            {
                var label = new Label(text);
                label.style.width = width; label.style.minWidth = width; label.style.maxWidth = width;
                label.style.marginLeft = 0; label.style.marginRight = 0;
                label.style.fontSize = 11; label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.color = isActiveRig ? new Color(0.37f, 0.92f, 0.83f) : new Color(0.58f, 0.65f, 0.73f);
                if (isActiveRig) label.style.unityFontStyleAndWeight = FontStyle.Bold;
                return label;
            }

            float cellWidth = visibleDimension <= 6 ? 32f : 26f;
            var headings = Row();
            table.Add(headings);
            headings.Add(CellLabel("Sees →", 54, true));
            for (int column = 1; column <= visibleDimension; column++)
                headings.Add(CellLabel("VR" + column, cellWidth, active.Contains(column)));

            for (int row = 0; row < visibleDimension; row++)
            {
                var line = Row();
                table.Add(line);
                line.Add(CellLabel("VR" + (row + 1), 54, active.Contains(row + 1)));
                for (int column = 0; column < visibleDimension; column++)
                {
                    int observer = row, target = column;
                    var cell = StateSwitch(false, value => Edit(matrix =>
                    {
                        var rowsArr = matrix["rows"] as JArray;
                        if (rowsArr == null || observer >= rowsArr.Count || !(rowsArr[observer] is JArray rArr) || target >= rArr.Count)
                        {
                            int needed = Math.Max(required, Math.Max(observer + 1, target + 1));
                            var expanded = (JArray)ExperimentVisibility.Default(needed)["rows"];
                            for (int r = 0; r < Math.Min(needed, rowsArr?.Count ?? 0); r++)
                                if (rowsArr[r] is JArray cols)
                                    for (int c = 0; c < Math.Min(needed, cols.Count); c++)
                                        expanded[r][c] = cols[c].DeepClone();
                            matrix["rows"] = expanded;
                            rowsArr = expanded;
                        }
                        ((JArray)rowsArr[observer])[target] = value;
                    }), "visibility-vr" + (row + 1) + "-vr" + (column + 1));
                    cell.AddToClassList("visibility-cell-switch");
                    cell.tooltip = "Observer VR" + (row + 1) + " sees the VR" + (column + 1) + " population layer.";
                    cell.style.width = cellWidth; cell.style.minWidth = cellWidth; cell.style.maxWidth = cellWidth;
                    cell.style.height = 26; cell.style.marginLeft = 0; cell.style.marginRight = 0;
                    line.Add(cell);

                    BindViewState(cell, () =>
                    {
                        var rows = Rows();
                        var values = observer < (rows?.Count ?? 0) ? rows[observer] as JArray : null;
                        var token = target < (values?.Count ?? 0) ? values[target] : null;
                        cell.SetValueWithoutNotify(token?.Type == JTokenType.Boolean && (bool)token);
                        cell.SetEnabled(Enabled() && active.Contains(observer + 1) && active.Contains(target + 1));
                    });
                }
            }

            BindViewState(table, () => table.SetEnabled(Enabled()));
            var note = new Label();
            note.AddToClassList("quiet-hint");
            panel.Add(note);
            BindViewState(note, () => note.text = (Rows()?.Count ?? 0) < required
                ? $"Click 'Match Configured VRs ({required}×{required})' to include VR{required} before starting."
                : $"Showing {visibleDimension}×{visibleDimension} matrix for {required} active VR {(required == 1 ? "rig" : "rigs")}.");
            return panel;
        }
    }
}
