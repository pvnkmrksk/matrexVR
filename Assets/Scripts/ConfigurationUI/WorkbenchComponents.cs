using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed class SchemaCardHandle
    {
        public VisualElement Root { get; }
        public VisualElement Header { get; }
        public VisualElement Body { get; }
        public Label SummaryChip { get; }
        public Toggle EnableSwitch { get; }
        private readonly Action<bool> syncEnabledVisuals;

        public SchemaCardHandle(VisualElement root, VisualElement header, VisualElement body, Label summaryChip, Toggle enableSwitch)
            : this(root, header, body, summaryChip, enableSwitch, null)
        {
        }

        internal SchemaCardHandle(VisualElement root, VisualElement header, VisualElement body, Label summaryChip, Toggle enableSwitch, Action<bool> syncEnabledVisuals)
        {
            Root = root;
            Header = header;
            Body = body;
            SummaryChip = summaryChip;
            EnableSwitch = enableSwitch;
            this.syncEnabledVisuals = syncEnabledVisuals;
        }

        public void SetSummary(string text)
        {
            if (SummaryChip == null) return;
            SummaryChip.text = text ?? "";
            SummaryChip.style.display = string.IsNullOrWhiteSpace(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void SetEnabledState(bool enabled)
        {
            syncEnabledVisuals?.Invoke(enabled);
        }
    }

    public sealed class SchemaItemHandle
    {
        public VisualElement Root { get; }
        public VisualElement Header { get; }
        public VisualElement Body { get; }
        public Label TitleLabel { get; }
        public Label SummaryLabel { get; }

        public SchemaItemHandle(VisualElement root, VisualElement header, VisualElement body, Label titleLabel, Label summaryLabel)
        {
            Root = root;
            Header = header;
            Body = body;
            TitleLabel = titleLabel;
            SummaryLabel = summaryLabel;
        }
    }

    /// <summary>
    /// Universal Refined Dark v2 UI Toolkit primitives for progressive schema-aligned inspectors.
    /// Eliminates nested .studio-setting boxes, duplicate dropdowns, and raw JSON-null buttons.
    /// </summary>
    public static class WorkbenchComponents
    {
        public static VisualElement SectionCard(
            string title,
            string subtitle = null,
            string icon = null,
            VisualElement headerActions = null,
            bool wide = false,
            string name = null)
        {
            var card = new VisualElement { name = name ?? "" };
            card.AddToClassList("ui-card");
            if (wide) card.AddToClassList("ui-card-wide");

            if (!string.IsNullOrEmpty(title) || headerActions != null)
            {
                var header = new VisualElement();
                header.AddToClassList("ui-card-header");
                if (!string.IsNullOrEmpty(icon)) header.Add(new WorkbenchIcon(icon));

                var titleGroup = new VisualElement();
                titleGroup.AddToClassList("ui-card-title-group");
                if (!string.IsNullOrEmpty(title))
                {
                    var titleLbl = new Label(title);
                    titleLbl.AddToClassList("ui-card-title");
                    titleGroup.Add(titleLbl);
                }
                if (!string.IsNullOrEmpty(subtitle))
                {
                    var subLbl = new Label(subtitle);
                    subLbl.AddToClassList("ui-card-subtitle");
                    titleGroup.Add(subLbl);
                }
                header.Add(titleGroup);

                if (headerActions != null)
                {
                    headerActions.AddToClassList("ui-card-actions");
                    header.Add(headerActions);
                }
                card.Add(header);
            }
            return card;
        }

        public static SchemaCardHandle SchemaSectionCard(
            string title,
            string schemaKey = null,
            bool isExpanded = true,
            Action<bool> onToggleExpand = null,
            string summaryText = null,
            string icon = null,
            bool? isEnabled = null,
            Action<bool> onToggleEnabled = null,
            VisualElement headerActions = null,
            bool wide = false,
            string name = null,
            string tooltip = null)
        {
            var card = new VisualElement { name = name ?? (!string.IsNullOrEmpty(schemaKey) ? "schema-card-" + schemaKey.Trim('[', ']') : "") };
            card.AddToClassList("schema-card");
            if (wide) card.AddToClassList("schema-card-wide");

            bool expanded = isExpanded;
            bool enabledState = isEnabled ?? true;
            card.EnableInClassList("is-collapsed", !expanded);
            card.EnableInClassList("is-disabled", !enabledState);

            var header = new VisualElement();
            header.AddToClassList("schema-card-header");
            if (!string.IsNullOrEmpty(tooltip) && !string.IsNullOrEmpty(schemaKey) &&
                tooltip.IndexOf(schemaKey, StringComparison.Ordinal) < 0)
            {
                header.tooltip = tooltip + "\n\nConfig JSON key: " + schemaKey;
            }
            else if (!string.IsNullOrEmpty(tooltip))
            {
                header.tooltip = tooltip;
            }
            else if (!string.IsNullOrEmpty(schemaKey))
            {
                header.tooltip = "Config JSON key: " + schemaKey;
            }

            WorkbenchIcon chevron = null;
            if (onToggleExpand != null)
            {
                header.AddToClassList("is-collapsible");
                chevron = new WorkbenchIcon("next");
                chevron.AddToClassList("schema-card-chevron");
                chevron.style.rotate = new Rotate(new Angle(expanded && enabledState ? 90f : 0f, AngleUnit.Degree));
                header.Add(chevron);
            }

            if (!string.IsNullOrEmpty(icon))
            {
                var secIcon = new WorkbenchIcon(icon);
                secIcon.AddToClassList("schema-section-icon");
                header.Add(secIcon);
            }

            var titleLbl = new Label(title ?? "");
            titleLbl.AddToClassList("schema-card-title");
            header.Add(titleLbl);

            if (!string.IsNullOrEmpty(schemaKey))
            {
                var keyBadge = new Label(schemaKey);
                keyBadge.AddToClassList("schema-key-badge");
                keyBadge.style.display = DisplayStyle.None;
                keyBadge.tooltip = "Config JSON key: " + schemaKey;
                header.Add(keyBadge);
            }

            var summaryChip = new Label(summaryText ?? "");
            summaryChip.AddToClassList("schema-summary-chip");
            summaryChip.style.display = string.IsNullOrWhiteSpace(summaryText) ? DisplayStyle.None : DisplayStyle.Flex;
            header.Add(summaryChip);

            var spacer = new VisualElement();
            spacer.AddToClassList("schema-card-spacer");
            header.Add(spacer);

            if (headerActions != null)
            {
                headerActions.AddToClassList("ui-card-actions");
                header.Add(headerActions);
            }

            Toggle enableSwitch = null;
            if (isEnabled.HasValue && onToggleEnabled != null)
            {
                enableSwitch = CreatePillSwitch(enabledState, next =>
                {
                    enabledState = next;
                    card.EnableInClassList("is-disabled", !enabledState);
                    if (enabledState && !expanded)
                    {
                        expanded = true;
                        card.EnableInClassList("is-collapsed", false);
                    }
                    if (chevron != null)
                        chevron.style.rotate = new Rotate(new Angle(expanded && enabledState ? 90f : 0f, AngleUnit.Degree));
                    onToggleEnabled(next);
                }, name: !string.IsNullOrEmpty(schemaKey) ? "schema-enable-" + schemaKey.Trim('[', ']') : null);
                header.Add(enableSwitch);
            }

            if (onToggleExpand != null)
            {
                header.RegisterCallback<ClickEvent>(evt =>
                {
                    if (!enabledState) return;
                    var target = evt.target as VisualElement;
                    for (var cur = target; cur != null && cur != header; cur = cur.parent)
                        if (cur is Button || cur is Toggle || cur is BaseField<string> || cur is DropdownField)
                            return;
                    expanded = !expanded;
                    card.EnableInClassList("is-collapsed", !expanded);
                    if (chevron != null)
                        chevron.style.rotate = new Rotate(new Angle(expanded ? 90f : 0f, AngleUnit.Degree));
                    onToggleExpand(expanded);
                });
            }

            var body = new VisualElement();
            body.AddToClassList("schema-card-body");

            card.Add(header);
            card.Add(body);
            return new SchemaCardHandle(card, header, body, summaryChip, enableSwitch, next =>
            {
                enabledState = next;
                card.EnableInClassList("is-disabled", !enabledState);
                if (enableSwitch != null)
                {
                    enableSwitch.SetValueWithoutNotify(enabledState);
                    enableSwitch.EnableInClassList("is-on", enabledState);
                }
                if (chevron != null)
                    chevron.style.rotate = new Rotate(new Angle(expanded && enabledState ? 90f : 0f, AngleUnit.Degree));
            });
        }

        public static SchemaItemHandle SchemaAccordionItem(
            int zeroBasedIndex,
            string title,
            string summaryText,
            bool isExpanded,
            Action<bool> onToggleExpand,
            Action onMoveUp = null,
            Action onMoveDown = null,
            Action onDuplicate = null,
            Action onRemove = null,
            bool? isEnabled = null,
            Action<bool> onToggleEnabled = null,
            string name = null)
        {
            var item = new VisualElement { name = name ?? ("schema-item-" + zeroBasedIndex) };
            item.AddToClassList("schema-item-card");
            bool expanded = isExpanded;
            item.EnableInClassList("is-expanded", expanded);
            item.EnableInClassList("is-collapsed", !expanded);

            var header = new VisualElement();
            header.AddToClassList("schema-item-header");

            var chevron = new WorkbenchIcon("next");
            chevron.AddToClassList("schema-card-chevron");
            chevron.style.rotate = new Rotate(new Angle(expanded ? 90f : 0f, AngleUnit.Degree));
            header.Add(chevron);

            var badge = new Label((zeroBasedIndex + 1).ToString("00", CultureInfo.InvariantCulture));
            badge.AddToClassList("schema-item-index");
            header.Add(badge);

            var titleLbl = new Label(title ?? "");
            titleLbl.AddToClassList("schema-item-title");
            header.Add(titleLbl);

            var summaryLbl = new Label(summaryText ?? "");
            summaryLbl.AddToClassList("schema-item-summary");
            header.Add(summaryLbl);

            var actions = new VisualElement();
            actions.AddToClassList("schema-item-actions");
            if (isEnabled.HasValue && onToggleEnabled != null)
            {
                var sw = CreatePillSwitch(isEnabled.Value, onToggleEnabled);
                sw.style.marginRight = 6;
                actions.Add(sw);
            }
            if (onMoveUp != null) actions.Add(SmallIconButton("up", "Move item up", onMoveUp));
            if (onMoveDown != null) actions.Add(SmallIconButton("down", "Move item down", onMoveDown));
            if (onDuplicate != null) actions.Add(SmallIconButton("copy", "Duplicate item", onDuplicate));
            if (onRemove != null) actions.Add(SmallIconButton("trash", "Remove item", onRemove));
            header.Add(actions);

            header.RegisterCallback<ClickEvent>(evt =>
            {
                var target = evt.target as VisualElement;
                for (var cur = target; cur != null && cur != header; cur = cur.parent)
                    if (cur is Button || cur is Toggle) return;
                expanded = !expanded;
                item.EnableInClassList("is-expanded", expanded);
                item.EnableInClassList("is-collapsed", !expanded);
                chevron.style.rotate = new Rotate(new Angle(expanded ? 90f : 0f, AngleUnit.Degree));
                onToggleExpand?.Invoke(expanded);
            });

            var body = new VisualElement();
            body.AddToClassList("schema-item-body");

            item.Add(header);
            item.Add(body);
            return new SchemaItemHandle(item, header, body, titleLbl, summaryLbl);
        }

        public static VisualElement FormRow(
            string label,
            VisualElement control,
            string description = null,
            string[] schemaPath = null,
            JObject schema = null,
            bool isLast = false,
            bool compact = false,
            string name = null,
            string tooltipOverride = null)
        {
            var row = new VisualElement
            {
                name = name ?? (schemaPath != null && schemaPath.Length > 0 ? "row-" + string.Join("-", schemaPath) : "")
            };
            row.AddToClassList("ui-form-row");
            if (isLast) row.AddToClassList("ui-form-row--last");
            if (compact) row.AddToClassList("ui-form-row--compact");

            var labelBox = new VisualElement();
            labelBox.AddToClassList("ui-form-label");

            var titleLbl = new Label(label ?? "");
            titleLbl.AddToClassList("ui-form-label-title");
            labelBox.Add(titleLbl);

            if (!string.IsNullOrWhiteSpace(description))
            {
                var descLbl = new Label(description);
                descLbl.AddToClassList("ui-form-label-desc");
                labelBox.Add(descLbl);
            }

            string tip = tooltipOverride;
            if (string.IsNullOrWhiteSpace(tip) && schemaPath != null && schemaPath.Length > 0)
                tip = ConfigParameterHelp.Description(schemaPath[schemaPath.Length - 1], schemaPath, schema);
            if (!string.IsNullOrWhiteSpace(tip))
            {
                row.tooltip = tip;
                titleLbl.tooltip = tip;
            }

            var controlBox = new VisualElement();
            controlBox.AddToClassList("ui-form-control");
            if (control != null) controlBox.Add(control);

            row.Add(labelBox);
            row.Add(controlBox);
            return row;
        }

        public static VisualElement FormPairRow(
            string leftLabel,
            VisualElement leftControl,
            string rightLabel,
            VisualElement rightControl,
            bool isLast = false)
        {
            var row = new VisualElement();
            row.AddToClassList("ui-form-pair");
            if (isLast) row.AddToClassList("ui-form-row--last");

            VisualElement MakeCell(string text, VisualElement ctrl, bool lastCell)
            {
                var cell = new VisualElement();
                cell.AddToClassList("ui-form-pair-cell");
                if (lastCell) cell.style.marginRight = 0;
                var lbl = new Label(text ?? "");
                lbl.AddToClassList("ui-form-label-title");
                lbl.style.marginRight = 10;
                cell.Add(lbl);
                if (ctrl != null) cell.Add(ctrl);
                return cell;
            }

            row.Add(MakeCell(leftLabel, leftControl, false));
            row.Add(MakeCell(rightLabel, rightControl, true));
            return row;
        }

        public static Label GroupEyebrow(string text)
        {
            var lbl = new Label((text ?? "").ToUpperInvariant());
            lbl.AddToClassList("group-eyebrow");
            return lbl;
        }

        public static Toggle CreatePillSwitch(
            bool value,
            Action<bool> onChanged,
            string text = null,
            string name = null,
            string tooltip = null)
        {
            var toggle = new Toggle { name = name ?? "", text = text ?? "", tooltip = tooltip ?? "" };
            toggle.AddToClassList("studio-switch");
            toggle.SetValueWithoutNotify(value);
            toggle.EnableInClassList("is-on", value);

            var input = toggle.Q(className: "unity-toggle__input");
            if (input != null && input.Q(className: "switch-track") == null)
            {
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("switch-track");
                var knob = new VisualElement { pickingMode = PickingMode.Ignore };
                knob.AddToClassList("switch-knob");
                track.Add(knob);
                input.Insert(0, track);
            }

            toggle.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != toggle) return;
                toggle.EnableInClassList("is-on", evt.newValue);
                onChanged?.Invoke(evt.newValue);
            });
            return toggle;
        }

        public static VisualElement SegmentedControl(
            IReadOnlyList<string> options,
            int selectedIndex,
            Action<int> onSelect,
            string namePrefix = null,
            IReadOnlyList<string> tooltips = null)
        {
            var bar = new VisualElement { name = namePrefix ?? "" };
            bar.AddToClassList("ui-segmented");
            if (options == null) return bar;

            var buttons = new List<Button>(options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                int idx = i;
                var btn = new Button(() =>
                {
                    for (int b = 0; b < buttons.Count; b++)
                        buttons[b].EnableInClassList("is-selected", b == idx);
                    onSelect?.Invoke(idx);
                })
                {
                    text = options[idx],
                    name = string.IsNullOrEmpty(namePrefix) ? "" : $"{namePrefix}-{idx}",
                    tooltip = tooltips != null && idx < tooltips.Count ? tooltips[idx] : options[idx]
                };
                btn.AddToClassList("ui-segment-btn");
                btn.EnableInClassList("is-selected", idx == selectedIndex);
                buttons.Add(btn);
                bar.Add(btn);
            }
            return bar;
        }

        public static VisualElement OptionalStringField(
            string currentValue,
            string placeholder,
            Action<string> onCommit,
            Action onClear,
            string name = null,
            string tooltip = null)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("ui-optional-field");

            var input = new TextField
            {
                name = name ?? "",
                value = currentValue ?? "",
                isDelayed = true,
                tooltip = tooltip ?? ""
            };
            input.textEdition.placeholder = string.IsNullOrEmpty(placeholder) ? "Default" : placeholder;

            var clearBtn = new Button(() =>
            {
                input.SetValueWithoutNotify("");
                onClear?.Invoke();
            })
            {
                text = "×",
                tooltip = "Clear override and restore default"
            };
            clearBtn.AddToClassList("ui-optional-clear");
            clearBtn.style.display = string.IsNullOrEmpty(currentValue) ? DisplayStyle.None : DisplayStyle.Flex;

            input.RegisterValueChangedCallback(evt =>
            {
                if (evt.target != input) return;
                string next = evt.newValue ?? "";
                clearBtn.style.display = string.IsNullOrEmpty(next) ? DisplayStyle.None : DisplayStyle.Flex;
                if (string.IsNullOrWhiteSpace(next) && onClear != null)
                {
                    input.SetValueWithoutNotify("");
                    clearBtn.style.display = DisplayStyle.None;
                    onClear();
                }
                else
                {
                    onCommit?.Invoke(next);
                }
            });

            wrap.Add(input);
            wrap.Add(clearBtn);
            return wrap;
        }

        public static VisualElement OptionalDropdownField(
            IReadOnlyList<string> choices,
            string currentValue,
            string placeholderLabel,
            Action<string> onSelect,
            Action onClear,
            string name = null,
            string tooltip = null)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("ui-optional-field");

            string defaultCaption = string.IsNullOrEmpty(placeholderLabel) ? "Default" : placeholderLabel;
            var allChoices = new List<string> { defaultCaption };
            if (choices != null)
            {
                foreach (string c in choices)
                    if (!string.IsNullOrWhiteSpace(c) && !allChoices.Contains(c))
                        allChoices.Add(c);
            }
            if (!string.IsNullOrWhiteSpace(currentValue) && !allChoices.Contains(currentValue))
                allChoices.Add(currentValue);

            int selectedIndex = string.IsNullOrWhiteSpace(currentValue) ? 0 : Math.Max(0, allChoices.IndexOf(currentValue));
            var dropdown = new DropdownField(allChoices, selectedIndex)
            {
                name = name ?? "",
                tooltip = tooltip ?? ""
            };

            var clearBtn = new Button(() =>
            {
                dropdown.SetValueWithoutNotify(defaultCaption);
                onClear?.Invoke();
            })
            {
                text = "×",
                tooltip = "Clear override and restore default"
            };
            clearBtn.AddToClassList("ui-optional-clear");
            clearBtn.style.display = selectedIndex == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            dropdown.RegisterValueChangedCallback(evt =>
            {
                bool isDefault = evt.newValue == defaultCaption;
                clearBtn.style.display = isDefault ? DisplayStyle.None : DisplayStyle.Flex;
                if (isDefault) onClear?.Invoke();
                else onSelect?.Invoke(evt.newValue);
            });

            wrap.Add(dropdown);
            wrap.Add(clearBtn);
            return wrap;
        }

        public static Foldout AdvancedDisclosure(
            string title = "Advanced options",
            bool isExpanded = false,
            Action<bool> onToggle = null,
            string name = null)
        {
            var fold = new Foldout
            {
                name = name ?? "",
                text = title ?? "Advanced options",
                value = isExpanded
            };
            fold.AddToClassList("ui-advanced-disclosure");
            if (onToggle != null)
            {
                fold.RegisterValueChangedCallback(evt =>
                {
                    if (evt.target != fold) return;
                    onToggle(evt.newValue);
                });
            }
            return fold;
        }

        public static VisualElement HierarchyBreadcrumbStepper(
            ExperimentStage activeStage,
            string presetSubtitle,
            string stepsSubtitle,
            string detailsSubtitle,
            bool canOpenDetails,
            Action<ExperimentStage> onSelectStage,
            VisualElement rightActions = null)
        {
            var bar = new VisualElement { name = "experiment-hierarchy-stepper" };
            bar.AddToClassList("hierarchy-stepper");

            string CleanSubtitle(string raw)
            {
                if (string.IsNullOrWhiteSpace(raw)) return null;
                return raw.Replace("①", "1").Replace("②", "2").Replace("③", "3").Trim();
            }

            Button MakeStep(ExperimentStage stage, string numberText, string title, string sub, bool enabled)
            {
                string cleanSub = CleanSubtitle(sub);
                var btn = new Button(() => onSelectStage?.Invoke(stage))
                {
                    name = "hierarchy-stage-" + (int)stage,
                    tooltip = title + (string.IsNullOrWhiteSpace(cleanSub) ? "" : " — " + cleanSub)
                };
                btn.AddToClassList("hierarchy-step");
                btn.EnableInClassList("is-selected", activeStage == stage);
                btn.EnableInClassList("is-completed", (int)activeStage > (int)stage);
                btn.SetEnabled(enabled);

                var badge = new Label(numberText) { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("hierarchy-step-badge");
                btn.Add(badge);

                var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
                textCol.AddToClassList("hierarchy-step-text");
                var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
                titleLbl.AddToClassList("hierarchy-step-title");
                textCol.Add(titleLbl);

                if (!string.IsNullOrWhiteSpace(cleanSub))
                {
                    var subLbl = new Label(cleanSub) { pickingMode = PickingMode.Ignore };
                    subLbl.AddToClassList("hierarchy-step-sub");
                    textCol.Add(subLbl);
                }
                btn.Add(textCol);
                return btn;
            }

            Label Connector()
            {
                var arrow = new Label("→") { pickingMode = PickingMode.Ignore };
                arrow.AddToClassList("hierarchy-connector");
                return arrow;
            }

            bar.Add(MakeStep(ExperimentStage.Presets, "1", "Experiment Presets", presetSubtitle, true));
            bar.Add(Connector());
            bar.Add(MakeStep(ExperimentStage.Steps, "2", "Sequence Steps", stepsSubtitle, true));
            bar.Add(Connector());
            bar.Add(MakeStep(ExperimentStage.StepDetails, "3", "Step Details", detailsSubtitle, canOpenDetails));

            var spacer = new VisualElement();
            spacer.AddToClassList("hierarchy-stepper-spacer");
            bar.Add(spacer);

            if (rightActions != null)
            {
                rightActions.AddToClassList("hierarchy-stepper-actions");
                bar.Add(rightActions);
            }
            return bar;
        }

        private static Button SmallIconButton(string icon, string tooltip, Action onClick)
        {
            var btn = new Button(() => onClick?.Invoke()) { tooltip = tooltip, name = tooltip };
            btn.AddToClassList("studio-button");
            btn.AddToClassList("icon-button");
            btn.Add(new WorkbenchIcon(icon));
            return btn;
        }
    }

    public sealed partial class ConfigWorkbench
    {
        internal VisualElement NumericInput(
            JToken value,
            JObject schema,
            string key,
            string unitSuffix,
            Action<JToken> commit,
            float inputWidth = 84f)
        {
            var wrap = new VisualElement();
            wrap.AddToClassList("ui-numeric");
            wrap.Add(NumberControl(value ?? new JRaw("0"), schema ?? new JObject(), key, commit, allowSlider: false, inputWidth: inputWidth));
            if (!string.IsNullOrWhiteSpace(unitSuffix))
            {
                var unit = new Label(unitSuffix);
                unit.AddToClassList("ui-unit-suffix");
                wrap.Add(unit);
            }
            return wrap;
        }

        internal VisualElement SliderNumericInput(
            JToken value,
            JObject schema,
            string key,
            double min,
            double max,
            double step,
            string unitSuffix,
            Action<JToken> commit,
            float inputWidth = 76f)
        {
            var effectiveSchema = schema != null ? (JObject)schema.DeepClone() : new JObject();
            if (!(effectiveSchema["x-ui"] is JObject xui))
            {
                xui = new JObject();
                effectiveSchema["x-ui"] = xui;
            }
            xui["slider"] = new JObject { ["min"] = min, ["max"] = max, ["step"] = step };
            xui["forceSlider"] = true;

            var wrap = new VisualElement();
            wrap.AddToClassList("ui-slider-numeric");
            wrap.Add(NumberControl(value ?? new JRaw("0"), effectiveSchema, key, commit, allowSlider: true, inputWidth: inputWidth));
            if (!string.IsNullOrWhiteSpace(unitSuffix))
            {
                var unit = new Label(unitSuffix);
                unit.AddToClassList("ui-unit-suffix");
                wrap.Add(unit);
            }
            return wrap;
        }

        internal VisualElement Vector3Input(
            IReadOnlyList<JToken> values,
            IReadOnlyList<string> axisCaptions,
            IReadOnlyList<JObject> axisSchemas,
            IReadOnlyList<string> axisKeys,
            Action<int, JToken> onAxisCommit,
            float inputWidth = 72f)
        {
            var row = new VisualElement();
            row.AddToClassList("ui-vector3");
            int count = Math.Min(3, values?.Count ?? 0);
            for (int i = 0; i < count; i++)
            {
                int axisIndex = i;
                var cell = new VisualElement();
                cell.AddToClassList("ui-vector-axis");
                if (i == 0) cell.style.marginLeft = 0;

                var prefix = new Label(axisCaptions != null && i < axisCaptions.Count ? axisCaptions[i] : new[] { "X", "Y", "Z" }[i]);
                prefix.AddToClassList("ui-vector-prefix");
                cell.Add(prefix);

                string key = axisKeys != null && i < axisKeys.Count ? axisKeys[i] : prefix.text.ToLowerInvariant();
                JObject schema = axisSchemas != null && i < axisSchemas.Count ? axisSchemas[i] : new JObject();
                cell.Add(NumberControl(values[i] ?? new JRaw("0"), schema, key, v => onAxisCommit?.Invoke(axisIndex, v), allowSlider: false, inputWidth: inputWidth));
                row.Add(cell);
            }
            return row;
        }

        internal SchemaCardHandle PersistentSchemaCard(
            VisualElement parent,
            string sectionId,
            string title,
            string schemaKey,
            bool defaultExpanded,
            string icon = null,
            string summaryText = null,
            bool? isEnabled = null,
            Action<bool> onToggleEnabled = null,
            VisualElement headerActions = null,
            bool wide = false,
            string name = null,
            string tooltip = null)
        {
            string stateKey = (selected?.Path ?? "doc") + "|card|" + sectionId;
            string closedKey = stateKey + ":closed";
            bool expanded = defaultExpanded ? !expandedSections.Contains(closedKey) : expandedSections.Contains(stateKey);

            var handle = WorkbenchComponents.SchemaSectionCard(
                title: title,
                schemaKey: schemaKey,
                isExpanded: expanded,
                onToggleExpand: next =>
                {
                    if (defaultExpanded)
                    {
                        if (next) expandedSections.Remove(closedKey);
                        else expandedSections.Add(closedKey);
                    }
                    else
                    {
                        if (next) expandedSections.Add(stateKey);
                        else expandedSections.Remove(stateKey);
                    }
                },
                summaryText: summaryText,
                icon: icon,
                isEnabled: isEnabled,
                onToggleEnabled: onToggleEnabled != null ? (Action<bool>)(next =>
                {
                    if (next)
                    {
                        expandedSections.Remove(closedKey);
                        expandedSections.Add(stateKey);
                    }
                    onToggleEnabled(next);
                }) : null,
                headerActions: headerActions,
                wide: wide,
                name: name,
                tooltip: tooltip);
            parent.Add(handle.Root);
            return handle;
        }

        internal SchemaItemHandle PersistentAccordionItem(
            VisualElement parent,
            string itemId,
            int zeroBasedIndex,
            string title,
            string summaryText,
            bool defaultExpanded,
            Action onMoveUp = null,
            Action onMoveDown = null,
            Action onDuplicate = null,
            Action onRemove = null,
            bool? isEnabled = null,
            Action<bool> onToggleEnabled = null,
            string name = null)
        {
            string stateKey = (selected?.Path ?? "doc") + "|item|" + itemId;
            string closedKey = stateKey + ":closed";
            bool expanded = defaultExpanded ? !expandedSections.Contains(closedKey) : expandedSections.Contains(stateKey);

            var handle = WorkbenchComponents.SchemaAccordionItem(
                zeroBasedIndex: zeroBasedIndex,
                title: title,
                summaryText: summaryText,
                isExpanded: expanded,
                onToggleExpand: next =>
                {
                    if (defaultExpanded)
                    {
                        if (next) expandedSections.Remove(closedKey);
                        else expandedSections.Add(closedKey);
                    }
                    else
                    {
                        if (next) expandedSections.Add(stateKey);
                        else expandedSections.Remove(stateKey);
                    }
                },
                onMoveUp: onMoveUp,
                onMoveDown: onMoveDown,
                onDuplicate: onDuplicate,
                onRemove: onRemove,
                isEnabled: isEnabled,
                onToggleEnabled: onToggleEnabled,
                name: name);
            parent.Add(handle.Root);
            return handle;
        }

        internal VisualElement BoundOptionalText(
            ConfigDocument doc,
            string[] parts,
            string placeholder,
            Action<string> onCommit,
            Action onClear,
            string name = null,
            string tooltip = null,
            float width = 244f)
        {
            string CurrentText()
            {
                var tok = ConfigDocument.At(doc.Root, parts);
                return tok != null && tok.Type != JTokenType.Null ? tok.ToString() : "";
            }

            var wrap = new VisualElement();
            wrap.AddToClassList("ui-optional-field");

            string initial = CurrentText();
            var input = new TextField
            {
                name = name ?? ("opt-text-" + string.Join("-", parts)),
                value = initial,
                isDelayed = true,
                tooltip = tooltip ?? ""
            };
            input.style.width = width;
            input.textEdition.placeholder = string.IsNullOrEmpty(placeholder) ? "Scene default" : placeholder;

            Button clearBtn = null;
            clearBtn = new Button(() => Guard(() =>
            {
                RequireApplied();
                input.SetValueWithoutNotify("");
                MarkEditorCommitted(input, "");
                if (clearBtn != null) clearBtn.style.display = DisplayStyle.None;
                onClear?.Invoke();
            }))
            {
                text = "×",
                tooltip = "Restore default"
            };
            clearBtn.AddToClassList("ui-optional-clear");
            clearBtn.style.display = string.IsNullOrEmpty(initial) ? DisplayStyle.None : DisplayStyle.Flex;

            BindDelayedText(input, entered =>
            {
                string trimmed = entered ?? "";
                if (string.IsNullOrWhiteSpace(trimmed) && onClear != null)
                {
                    input.SetValueWithoutNotify("");
                    MarkEditorCommitted(input, "");
                    clearBtn.style.display = DisplayStyle.None;
                    onClear();
                }
                else
                {
                    clearBtn.style.display = string.IsNullOrEmpty(trimmed) ? DisplayStyle.None : DisplayStyle.Flex;
                    onCommit?.Invoke(trimmed);
                }
            });

            BindViewState(wrap, () =>
            {
                string cur = CurrentText();
                RefreshBoundText(input, cur);
                clearBtn.style.display = string.IsNullOrEmpty(cur) ? DisplayStyle.None : DisplayStyle.Flex;
            });

            wrap.Add(input);
            wrap.Add(clearBtn);
            return wrap;
        }
    }
}
