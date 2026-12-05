using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool topicSetupDirty;

        private void RefreshTopicViews()
        {
            if (PreExperimentOpen)
            {
                containedTopicEditors.Clear();
                foreach (var card in preExperimentAnimalCards.Values)
                {
                    OperatorOverlayLayout.Release(card.name);
                    card.RemoveFromHierarchy();
                }
                preExperimentAnimalCards.Clear();
                if (preExperimentRecording != null)
                {
                    OperatorOverlayLayout.Release(preExperimentRecording.name);
                    preExperimentRecording.RemoveFromHierarchy();
                }
                BuildPreparationMetadata();
                PlacePreparationMetadata();
            }
            else
            {
                BuildContent();
            }
            UpdateStatus();
        }

        private void ShowTopicSetup()
        {
            EnsureMetadata();
            var definitions = SessionTopics.Definitions(metadata);
            var editor = OpenTopicEditor(
                "Customize Metadata Fields",
                "Checked fields appear on the Run launchpad and in pre-experiment staging. Unchecked fields keep draft values without cluttering new runs.");
            var dialog = editor.Body;
            var closeSetup = editor.Close;
            editor.Close = () =>
            {
                closeSetup();
                if (topicSetupDirty)
                {
                    topicSetupDirty = false;
                    RefreshTopicViews();
                }
            };
            dialog.name = "topic-setup";

            VisualElement scroll = PreExperimentOpen
                ? dialog
                : new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            if (!PreExperimentOpen)
            {
                scroll.style.flexGrow = 1;
                dialog.Add(scroll);
            }

            void Save()
            {
                SessionTopics.StoreDefinitions(metadata, definitions);
                topicSetupDirty = true;
                UpdateStatus();
            }

            var columns = Row();
            columns.style.alignItems = Align.FlexStart;
            if (PreExperimentOpen) columns.style.flexDirection = FlexDirection.Column;
            scroll.Add(columns);

            foreach (string scope in new[] { "Animal", "Recording" })
            {
                var column = PreExperimentOpen
                    ? new VisualElement()
                    : WorkbenchComponents.SectionCard(scope + " fields", null, scope == "Animal" ? "person" : "file");
                if (!PreExperimentOpen)
                {
                    column.style.flexGrow = 1;
                    column.style.flexBasis = 0;
                    column.style.marginRight = scope == "Animal" ? 12 : 0;
                }
                column.style.flexShrink = 0;
                if (PreExperimentOpen) column.Add(new Label(scope + " details"));
                columns.Add(column);

                var scopedTopics = definitions.Where(t => t.Scope == scope).ToList();
                for (int i = 0; i < scopedTopics.Count; i++)
                {
                    var topic = scopedTopics[i];
                    if (PreExperimentOpen)
                    {
                        var toggle = new Toggle(topic.Label)
                        {
                            value = topic.Enabled,
                            name = "select-topic-" + scope + "-" + topic.Key
                        };
                        toggle.RegisterValueChangedCallback(e => { topic.Enabled = e.newValue; Save(); });
                        column.Add(toggle);
                    }
                    else
                    {
                        var sw = WorkbenchComponents.CreatePillSwitch(
                            topic.Enabled,
                            next => { topic.Enabled = next; Save(); },
                            name: "select-topic-" + scope + "-" + topic.Key);
                        column.Add(WorkbenchComponents.FormRow(
                            topic.Label,
                            sw,
                            !string.IsNullOrEmpty(topic.Unit) ? $"Unit: {topic.Unit}" : null,
                            isLast: i == scopedTopics.Count - 1,
                            compact: true));
                    }
                }
            }

            if (PreExperimentOpen)
            {
                scroll.Add(new Label("Add a custom topic"));
                var name = new TextField("Field name") { name = "custom-topic-name" };
                scroll.Add(name);
                var scopeField = TopicChoice("Applies to", new List<string> { "Animal", "Recording" }, "Animal");
                scroll.Add(scopeField);
                var kind = TopicChoice("Input", new List<string> { "Text", "Number", "Choice", "Checkbox" }, "Text");
                scroll.Add(kind);
                var unit = new TextField("Unit (optional)");
                scroll.Add(unit);
                var choices = new TextField("Choices (comma separated)");
                scroll.Add(choices);
                var error = new Label();
                scroll.Add(error);
                scroll.Add(StudioButton("Add topic", "plus", () =>
                {
                    string label = name.value?.Trim();
                    string[] options = (choices.value ?? "").Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToArray();
                    if (string.IsNullOrWhiteSpace(label)) { error.text = "Enter a field name."; return; }
                    if (definitions.Any(t => t.Scope == scopeField.value && string.Equals(t.Label, label, StringComparison.OrdinalIgnoreCase)))
                    { error.text = "This field name is already in use."; return; }
                    if (kind.value == "Choice" && options.Length == 0) { error.text = "Enter at least one choice."; return; }
                    definitions.Add(new SessionTopics.Topic
                    {
                        Key = "custom_" + Guid.NewGuid().ToString("N"),
                        Label = label,
                        Scope = scopeField.value,
                        Kind = kind.value,
                        Unit = unit.value?.Trim(),
                        Choices = options,
                        Enabled = true
                    });
                    Save();
                    editor.Close();
                    ShowTopicSetup();
                }, "quiet"));
            }
            else
            {
                var customCard = WorkbenchComponents.SectionCard("Add Custom Metadata Field", "Archived automatically with each run.", "plus", wide: true);
                var name = new TextField { name = "custom-topic-name" };
                name.textEdition.placeholder = "e.g. Genotype, Wing condition, Room lux";
                customCard.Add(WorkbenchComponents.FormRow("Field label", name, compact: true));

                var scopeField = new DropdownField(new List<string> { "Animal", "Recording" }, 0);
                customCard.Add(WorkbenchComponents.FormRow("Applies to", scopeField, compact: true));

                var kind = new DropdownField(new List<string> { "Text", "Number", "Choice", "Checkbox" }, 0);
                customCard.Add(WorkbenchComponents.FormRow("Value type", kind, compact: true));

                var unit = new TextField();
                unit.textEdition.placeholder = "Optional (e.g. °C, mg, d)";
                var unitRow = WorkbenchComponents.FormRow("Unit", unit, compact: true);
                unitRow.style.display = DisplayStyle.None;
                customCard.Add(unitRow);

                var choices = new TextField();
                choices.textEdition.placeholder = "Comma-separated (e.g. Wildtype, Mutant)";
                var choicesRow = WorkbenchComponents.FormRow("Choices", choices, compact: true);
                choicesRow.style.display = DisplayStyle.None;
                customCard.Add(choicesRow);

                kind.RegisterValueChangedCallback(evt =>
                {
                    unitRow.style.display = evt.newValue == "Number" ? DisplayStyle.Flex : DisplayStyle.None;
                    choicesRow.style.display = evt.newValue == "Choice" ? DisplayStyle.Flex : DisplayStyle.None;
                });

                var error = new Label();
                error.AddToClassList("error");
                customCard.Add(error);

                var addBtn = StudioButton("Add Field", "plus", () =>
                {
                    string label = name.value?.Trim();
                    string[] options = (choices.value ?? "").Split(',').Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToArray();
                    if (string.IsNullOrWhiteSpace(label)) { error.text = "Enter a field label."; return; }
                    if (definitions.Any(t => t.Scope == scopeField.value && string.Equals(t.Label, label, StringComparison.OrdinalIgnoreCase)))
                    { error.text = "This field label is already in use."; return; }
                    if (kind.value == "Choice" && options.Length == 0) { error.text = "Enter at least one choice."; return; }
                    definitions.Add(new SessionTopics.Topic
                    {
                        Key = "custom_" + Guid.NewGuid().ToString("N"),
                        Label = label,
                        Scope = scopeField.value,
                        Kind = kind.value,
                        Unit = kind.value == "Number" ? unit.value?.Trim() : null,
                        Choices = options,
                        Enabled = true
                    });
                    Save();
                    editor.Close();
                    ShowTopicSetup();
                }, "quiet");
                customCard.Add(addBtn);
                scroll.Add(customCard);
            }

            dialog.Add(StudioButton("Done", "check", () => editor.Close(), "primary"));
        }

        private void BuildTopicFields(VisualElement parent, object target, string scope, bool compact = false)
        {
            var topics = SessionTopics.Definitions(metadata).Where(t => t.Scope == scope && t.Enabled).ToList();
            int count = compact && topics.Count > 5 ? 4 : topics.Count;
            for (int i = 0; i < count; i++)
                BuildTopicField(parent, target, topics[i], compact, isLast: i == count - 1);

            if (compact && topics.Count > 5)
            {
                var details = new Button(() => ShowAllTopicDetails(target, scope, parent)) { text = "All " + topics.Count + " details…" };
                details.style.height = 20;
                details.style.minHeight = 20;
                details.style.marginTop = details.style.marginBottom = 0;
                details.style.fontSize = 11;
                parent.Add(details);
            }
            if (topics.Count == 0)
            {
                var hint = new Label("No fields selected · choose Customize Fields to enable optional topics.");
                hint.AddToClassList("quiet-hint");
                parent.Add(hint);
            }
        }

        private void ShowAllTopicDetails(object target, string scope, VisualElement owner = null)
        {
            var editor = OpenTopicEditor(
                target is AnimalMetadata a ? a.VR + " · animal details" : "Recording details",
                "Selected fields are archived with the recording.",
                owner);
            var dialog = editor.Body;
            if (PreExperimentOpen)
            {
                var closeDetails = editor.Close;
                var card = PreparationOwner(owner);
                editor.Close = () =>
                {
                    closeDetails();
                    if (card != null && target is AnimalMetadata animal)
                    {
                        card.Clear();
                        AddPreparationHeading(card, animal.VR + " · Animal");
                        BuildTopicFields(card, target, scope, true);
                    }
                };
            }
            VisualElement scroll = PreExperimentOpen
                ? dialog
                : new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            if (!PreExperimentOpen)
            {
                scroll.style.flexGrow = 1;
                scroll.style.minHeight = 0;
                dialog.Add(scroll);
            }
            BuildTopicFields(scroll, target, scope, compact: PreExperimentOpen);
            dialog.Add(StudioButton("Done", "check", () =>
            {
                editor.Close();
                if (!PreExperimentOpen) RefreshTopicViews();
            }, "primary"));
        }

        private void BuildTopicField(VisualElement parent, object target, SessionTopics.Topic topic, bool compact, bool isLast = false)
        {
            JToken current = SessionTopics.Get(target, topic);
            string text = current is JObject quantity
                ? quantity["value"]?.ToString()
                : current?.Type == JTokenType.Null
                    ? ""
                    : current?.ToString() ?? "";
            void Changed(JToken value) { SessionTopics.Set(target, topic, value); UpdateStatus(); }

            string unitHint = string.IsNullOrEmpty(topic.Unit) ? "" : " (" + topic.Unit + ")";
            string tip = topic.Label + unitHint + " — saved in " + topic.Scope.ToLowerInvariant() + " session metadata.";
            string rowName = "topic-" + topic.Scope + "-" + topic.Key;

            // Preserve exact 20px compact row geometry for PreExperiment floating cards.
            if (compact)
            {
                BuildCompactPreExperimentTopicField(parent, target, topic, current, text, tip, rowName, Changed);
                return;
            }

            if (topic.Kind == "Condition" || topic.Kind == "Timestamp")
            {
                var wrap = new VisualElement();
                wrap.AddToClassList("ui-optional-field");

                var button = new Button { name = "topic-" + topic.Key };
                button.style.width = 188;
                button.style.minHeight = 28;
                button.style.height = 28;

                var clearBtn = new Button
                {
                    text = "×",
                    tooltip = "Clear recorded value"
                };
                clearBtn.AddToClassList("ui-optional-clear");

                void RefreshPickerCaption()
                {
                    var val = SessionTopics.Get(target, topic);
                    string summary = topic.Kind == "Condition"
                        ? string.Join(", ", (val as JArray ?? new JArray()).Select(v => v.ToString()))
                        : val?.ToString();
                    bool hasValue = !string.IsNullOrWhiteSpace(summary);
                    clearBtn.style.display = hasValue ? DisplayStyle.Flex : DisplayStyle.None;

                    if (topic.Kind == "Timestamp" && SessionTopics.TryTimestamp(summary, out var date))
                    {
                        double hours = Math.Max(0, (DateTimeOffset.Now - date).TotalHours);
                        button.text = $"{date.ToLocalTime():dd MMM HH:mm} ({hours:0.0}h)";
                        button.tooltip = date.ToString("o") + " · " + (topic.Key == "LastFedAt" ? "Starved for " : "Without water for ") + hours.ToString("0.0", CultureInfo.InvariantCulture) + " h";
                    }
                    else
                    {
                        button.text = !hasValue
                            ? (topic.Kind == "Timestamp" ? "Set time…" : "Select…")
                            : summary;
                        button.tooltip = hasValue ? summary : tip;
                    }
                }
                RefreshPickerCaption();

                button.clicked += () =>
                {
                    bool fromDetails = modal != null && modal.Contains(parent);
                    Action done = () => { if (fromDetails) ShowAllTopicDetails(target, topic.Scope); else RefreshPickerCaption(); };
                    if (topic.Kind == "Condition") ShowConditionPicker(target, topic, done, parent);
                    else ShowTimestampPicker(target, topic, done, parent);
                };
                clearBtn.clicked += () =>
                {
                    Changed(topic.Kind == "Condition" ? (JToken)new JArray() : JValue.CreateNull());
                    RefreshPickerCaption();
                };

                wrap.Add(button);
                wrap.Add(clearBtn);
                var pickerRow = WorkbenchComponents.FormRow(topic.Label, wrap, isLast: isLast, compact: true, name: rowName, tooltipOverride: tip);
                if (topic.Scope == "Animal") StyleCompactSubjectRow(pickerRow);
                parent.Add(pickerRow);
                return;
            }

            if (topic.Kind == "Choice")
            {
                var options = new List<string> { "Unspecified" };
                options.AddRange(topic.Choices ?? Array.Empty<string>());
                options = options.Distinct().ToList();
                if (!string.IsNullOrEmpty(text) && !options.Contains(text)) options.Add(text);
                var choice = TopicChoice("", options, string.IsNullOrEmpty(text) ? "Unspecified" : text);
                choice.name = rowName;
                choice.tooltip = tip;
                if (topic.Scope == "Animal")
                {
                    choice.style.width = StyleKeyword.Auto;
                    choice.style.flexGrow = 1;
                    choice.style.flexShrink = 1;
                    choice.style.minWidth = 128;
                    choice.style.maxWidth = StyleKeyword.None;
                }
                else
                {
                    choice.style.width = 240;
                    choice.style.minWidth = 140;
                }
                choice.RegisterValueChangedCallback(e => Changed(e.newValue));
                var choiceRow = WorkbenchComponents.FormRow(topic.Label, choice, isLast: isLast, compact: true, tooltipOverride: tip);
                if (topic.Scope == "Animal") StyleCompactSubjectRow(choiceRow);
                parent.Add(choiceRow);
                return;
            }

            if (topic.Kind == "Checkbox")
            {
                var sw = WorkbenchComponents.CreatePillSwitch(
                    current?.Type == JTokenType.Boolean && (bool)current,
                    on => Changed(on),
                    name: rowName,
                    tooltip: tip);
                var swRow = WorkbenchComponents.FormRow(topic.Label, sw, isLast: isLast, compact: true, tooltipOverride: tip);
                if (topic.Scope == "Animal") StyleCompactSubjectRow(swRow);
                parent.Add(swRow);
                return;
            }

            var input = new TextField
            {
                name = rowName,
                value = text,
                isDelayed = topic.Kind == "Number",
                multiline = topic.Kind == "Text" && topic.Key == "Comments",
                tooltip = tip
            };
            input.textEdition.placeholder = topic.Key == "ExperimentName"
                ? ActiveSequenceDisplayTitle()
                : topic.Key == "AnimalID"
                    ? "Animal ID"
                    : "Optional";
            if (topic.Scope == "Animal")
            {
                input.style.width = StyleKeyword.Auto;
                input.style.flexGrow = 1;
                input.style.flexShrink = 1;
                input.style.minWidth = topic.Kind == "Number" && !string.IsNullOrEmpty(topic.Unit) ? 84 : 120;
                input.style.maxWidth = topic.Kind == "Number" && !string.IsNullOrEmpty(topic.Unit) ? 148 : StyleKeyword.None;
            }
            else
            {
                input.style.width = StyleKeyword.Auto;
                input.style.flexGrow = 1;
                input.style.flexShrink = 1;
                input.style.minWidth = topic.Kind == "Number" && !string.IsNullOrEmpty(topic.Unit) ? 104 : 160;
                input.style.maxWidth = topic.Key == "Comments" ? StyleKeyword.None : (topic.Kind == "Number" && !string.IsNullOrEmpty(topic.Unit) ? 156 : 340);
            }

            string selectedUnit = current is JObject q ? (string)q["unit"] ?? topic.Unit : topic.Unit;
            void CommitNumber(string value)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    Changed(JValue.CreateNull());
                    input.RemoveFromClassList("warning");
                    return;
                }
                if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    input.SetValueWithoutNotify(text);
                    input.tooltip = "Enter a number using a decimal point.";
                    return;
                }
                text = value;
                Changed(string.IsNullOrEmpty(selectedUnit) ? (JToken)new JValue(number) : new JObject { { "value", number }, { "unit", selectedUnit } });
            }

            input.RegisterValueChangedCallback(e =>
            {
                if (e.target != input) return;
                if (topic.Kind == "Number") CommitNumber(e.newValue);
                else Changed(e.newValue);
            });

            VisualElement controlToMount = input;
            if (topic.Kind == "Number" && !string.IsNullOrEmpty(topic.Unit))
            {
                var numWrap = new VisualElement();
                numWrap.AddToClassList("ui-numeric");
                numWrap.Add(input);
                var units = topic.Key == "Pressure" ? new List<string> { "hPa", "mbar", "kPa", "mmHg" } : new List<string> { topic.Unit };
                if (!units.Contains(selectedUnit)) units.Add(selectedUnit);
                if (units.Count > 1)
                {
                    var unitDropdown = TopicChoice("", units, selectedUnit);
                    unitDropdown.style.width = 76;
                    unitDropdown.style.marginLeft = 6;
                    unitDropdown.RegisterValueChangedCallback(e => { selectedUnit = e.newValue; CommitNumber(input.value); });
                    numWrap.Add(unitDropdown);
                }
                else
                {
                    var suffix = new Label(selectedUnit);
                    suffix.AddToClassList("ui-unit-suffix");
                    numWrap.Add(suffix);
                }
                controlToMount = numWrap;
            }

            var formRow = WorkbenchComponents.FormRow(topic.Label, controlToMount, isLast: isLast, compact: true, tooltipOverride: tip);
            formRow.style.maxWidth = StyleKeyword.None;
            if (topic.Scope == "Animal") StyleCompactSubjectRow(formRow);
            else
            {
                var rhs = formRow.Q(className: "ui-form-control");
                if (rhs != null) { rhs.style.flexGrow = 1; rhs.style.flexShrink = 1; rhs.style.minWidth = 0; rhs.style.justifyContent = Justify.FlexEnd; }
            }
            parent.Add(formRow);
        }

        internal static void StyleCompactSubjectRow(VisualElement formRow)
        {
            if (formRow == null) return;
            var lhs = formRow.Q(className: "ui-form-label");
            if (lhs != null)
            {
                lhs.style.minWidth = 68;
                lhs.style.width = 80;
                lhs.style.marginRight = 8;
                lhs.style.flexShrink = 0;
            }
            var rhs = formRow.Q(className: "ui-form-control");
            if (rhs != null)
            {
                rhs.style.flexGrow = 1;
                rhs.style.flexShrink = 1;
                rhs.style.minWidth = 0;
                rhs.style.justifyContent = Justify.FlexEnd;
            }
        }

        private void BuildCompactPreExperimentTopicField(
            VisualElement parent,
            object target,
            SessionTopics.Topic topic,
            JToken current,
            string text,
            string tip,
            string rowName,
            Action<JToken> changed)
        {
            void FormatCompact(VisualElement field, Label label)
            {
                field.name = rowName;
                field.tooltip = tip;
                CompactPreparationField(field, label);
                parent.Add(field);
            }

            if (topic.Kind == "Condition" || topic.Kind == "Timestamp")
            {
                var row = Row();
                row.style.marginTop = row.style.marginBottom = 0;
                row.style.height = row.style.minHeight = row.style.maxHeight = 20;
                row.style.flexShrink = 0;
                var label = new Label(topic.Label);
                label.style.width = 100;
                label.style.minWidth = 100;
                label.style.fontSize = 11;
                row.Add(label);
                var button = new Button { name = "topic-" + topic.Key };
                button.style.flexGrow = 1;
                button.style.minWidth = 0;
                button.style.height = button.style.minHeight = 18;
                button.style.fontSize = 11;
                button.style.marginTop = button.style.marginBottom = 0;
                button.style.paddingTop = button.style.paddingBottom = 0;
                Action refresh = () =>
                {
                    var val = SessionTopics.Get(target, topic);
                    string summary = topic.Kind == "Condition"
                        ? string.Join(", ", (val as JArray ?? new JArray()).Select(v => v.ToString()))
                        : val?.ToString();
                    button.tooltip = summary;
                    if (topic.Kind == "Timestamp" && SessionTopics.TryTimestamp(summary, out var date))
                        button.text = date.ToLocalTime().ToString("dd MMM HH:mm");
                    else
                        button.text = string.IsNullOrWhiteSpace(summary)
                            ? "Unknown"
                            : val is JArray arr && arr.Count > 1 ? arr.Count + " conditions" : summary;
                };
                refresh();
                button.clicked += () =>
                {
                    if (topic.Kind == "Condition") ShowConditionPicker(target, topic, refresh, parent);
                    else ShowTimestampPicker(target, topic, refresh, parent);
                };
                row.Add(button);
                parent.Add(row);
                return;
            }

            if (topic.Kind == "Choice")
            {
                var options = new List<string> { "Unspecified" };
                options.AddRange(topic.Choices ?? Array.Empty<string>());
                options = options.Distinct().ToList();
                if (!string.IsNullOrEmpty(text) && !options.Contains(text)) options.Add(text);
                var field = TopicChoice(topic.Label, options, string.IsNullOrEmpty(text) ? "Unspecified" : text);
                field.RegisterValueChangedCallback(e => changed(e.newValue));
                FormatCompact(field, field.labelElement);
                return;
            }

            if (topic.Kind == "Checkbox")
            {
                var field = new Toggle(topic.Label) { value = current?.Type == JTokenType.Boolean && (bool)current };
                field.RegisterValueChangedCallback(e => changed(e.newValue));
                FormatCompact(field, field.labelElement);
                return;
            }

            string selectedUnit = current is JObject q ? (string)q["unit"] ?? topic.Unit : topic.Unit;
            string compactLabel = topic.Kind == "Number" && !string.IsNullOrEmpty(selectedUnit)
                ? topic.Label + " (" + selectedUnit + ")"
                : topic.Label;
            var input = new TextField(compactLabel) { value = text, isDelayed = topic.Kind == "Number" };
            input.textEdition.placeholder = "Optional";
            input.RegisterValueChangedCallback(e =>
            {
                if (e.target != input) return;
                if (topic.Kind == "Number")
                {
                    if (string.IsNullOrWhiteSpace(e.newValue)) { changed(JValue.CreateNull()); return; }
                    if (!decimal.TryParse(e.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
                    {
                        input.SetValueWithoutNotify(text);
                        return;
                    }
                    text = e.newValue;
                    changed(string.IsNullOrEmpty(selectedUnit) ? (JToken)new JValue(num) : new JObject { { "value", num }, { "unit", selectedUnit } });
                }
                else changed(e.newValue);
            });
            FormatCompact(input, input.labelElement);
        }

        private void ShowConditionPicker(object target, SessionTopics.Topic topic, Action refresh, VisualElement owner = null)
        {
            var picked = (SessionTopics.Get(target, topic) as JArray ?? new JArray()).Select(v => v.ToString()).ToList();
            var editor = OpenTopicEditor("General condition", "Select all that apply, and add a description if needed.", owner);
            var dialog = editor.Body;
            var toggles = new Dictionary<string, Toggle>();
            foreach (string option in SessionTopics.Conditions)
            {
                var toggle = new Toggle(option) { value = picked.Contains(option) };
                toggles.Add(option, toggle);
                dialog.Add(toggle);
                toggle.RegisterValueChangedCallback(e =>
                {
                    if (!e.newValue) return;
                    foreach (var pair in toggles)
                        if (pair.Key != option && (option == SessionTopics.Conditions[0] || pair.Key == SessionTopics.Conditions[0]))
                            pair.Value.value = false;
                });
            }
            var custom = new TextField("Other / description") { value = string.Join("; ", picked.Where(v => !SessionTopics.Conditions.Contains(v))) };
            dialog.Add(custom);
            dialog.Add(StudioButton("Apply", "check", () =>
            {
                var values = toggles.Where(p => p.Value.value).Select(p => p.Key).ToList();
                if (!string.IsNullOrWhiteSpace(custom.value))
                {
                    values.Remove(SessionTopics.Conditions[0]);
                    values.Add(custom.value.Trim());
                }
                SessionTopics.Set(target, topic, JArray.FromObject(values));
                editor.Close();
                refresh();
                UpdateStatus();
            }, "primary"));
        }

        private void ShowTimestampPicker(object target, SessionTopics.Topic topic, Action refresh, VisualElement owner = null)
        {
            string value = SessionTopics.Get(target, topic)?.ToString();
            var local = SessionTopics.TryTimestamp(value, out var existing) ? existing.LocalDateTime : DateTime.Now;
            var editor = OpenTopicEditor(topic.Label, "Choose local date and time. The saved timestamp includes the UTC offset.", owner);
            var dialog = editor.Body;
            if (!PreExperimentOpen) dialog.AddToClassList("small-dialog");
            var dateRow = Row();
            if (PreExperimentOpen) { dateRow.style.flexDirection = FlexDirection.Column; dateRow.style.alignItems = Align.Stretch; }
            dialog.Add(dateRow);
            var year = new IntegerField("Year") { value = local.Year };
            var months = Enumerable.Range(1, 12).Select(m => new DateTime(2000, m, 1).ToString("MMM")).ToList();
            var month = TopicChoice("Month", months, months[local.Month - 1]);
            var day = new IntegerField("Day") { value = local.Day };
            void DateControl(VisualElement field, Label label)
            {
                field.style.flexDirection = FlexDirection.Column;
                if (!PreExperimentOpen) { field.style.flexGrow = 1; field.style.flexBasis = 0; }
                field.style.flexShrink = 0;
                field.style.minWidth = 0;
                label.style.width = StyleKeyword.Auto;
                label.style.minWidth = 0;
                label.style.marginBottom = 4;
            }
            DateControl(year, year.labelElement);
            DateControl(month, month.labelElement);
            DateControl(day, day.labelElement);
            foreach (var field in new VisualElement[] { year, month, day }) dateRow.Add(field);

            var timeRow = Row();
            if (PreExperimentOpen) { timeRow.style.flexDirection = FlexDirection.Column; timeRow.style.alignItems = Align.Stretch; }
            dialog.Add(timeRow);
            var hour = new IntegerField("Hour (0–23)") { value = local.Hour };
            var minute = new IntegerField("Minute") { value = local.Minute };
            DateControl(hour, hour.labelElement);
            DateControl(minute, minute.labelElement);
            timeRow.Add(hour);
            timeRow.Add(minute);

            if (PreExperimentOpen && SessionTopics.TryTimestamp(value, out var previousTime))
                dialog.Add(new Label((topic.Key == "LastFedAt" ? "Starved for " : "Without water for ") + Math.Max(0, (DateTimeOffset.Now - previousTime).TotalHours).ToString("0.0", CultureInfo.InvariantCulture) + " h"));

            var error = new Label();
            error.AddToClassList("error");
            dialog.Add(error);
            dialog.Add(StudioButton("Clear value", "back", () =>
            {
                SessionTopics.Set(target, topic, JValue.CreateNull());
                editor.Close();
                refresh();
                UpdateStatus();
            }, "quiet"));
            dialog.Add(StudioButton("Apply", "check", () =>
            {
                try
                {
                    var chosen = new DateTime(year.value, months.IndexOf(month.value) + 1, day.value, hour.value, minute.value, 0, DateTimeKind.Unspecified);
                    if (TimeZoneInfo.Local.IsInvalidTime(chosen)) { error.text = "This local time does not exist due to the clock change."; return; }
                    if (TimeZoneInfo.Local.IsAmbiguousTime(chosen)) { error.text = "This local time occurs twice due to the clock change. Choose an unambiguous time."; return; }
                    var stamp = new DateTimeOffset(chosen, TimeZoneInfo.Local.GetUtcOffset(chosen));
                    if (stamp > DateTimeOffset.Now) { error.text = "Choose a time in the past."; return; }
                    SessionTopics.Set(target, topic, stamp.ToString("o", CultureInfo.InvariantCulture));
                    editor.Close();
                    refresh();
                    UpdateStatus();
                }
                catch (ArgumentOutOfRangeException) { error.text = "Enter a valid date and time."; }
            }, "primary"));
        }
    }
}
