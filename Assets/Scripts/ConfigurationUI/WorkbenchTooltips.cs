using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>
    /// Shared standalone-compatible rich tooltip controller for UI Toolkit documents.
    /// Resolves the innermost annotated element, suppresses redundant label-echo popups,
    /// and formats structured scientific descriptions with technical metadata footers.
    /// </summary>
    public sealed class WorkbenchTooltips
    {
        private readonly VisualElement root;
        private readonly VisualElement card;
        private readonly Label titleLabel;
        private readonly Label bodyLabel;
        private readonly Label factsLabel;
        private VisualElement activeTarget;
        private IVisualElementScheduledItem delayItem;
        private Vector2 anchorPoint;

        private WorkbenchTooltips(VisualElement rootElement)
        {
            root = rootElement ?? throw new ArgumentNullException(nameof(rootElement));
            card = new VisualElement { name = "runtime-hover-help", pickingMode = PickingMode.Ignore };
            card.AddToClassList("hover-help");

            titleLabel = new Label { name = "runtime-hover-help-title", pickingMode = PickingMode.Ignore };
            titleLabel.AddToClassList("hover-help-title");
            card.Add(titleLabel);

            bodyLabel = new Label { name = "runtime-hover-help-body", pickingMode = PickingMode.Ignore };
            bodyLabel.AddToClassList("hover-help-body");
            card.Add(bodyLabel);

            factsLabel = new Label { name = "runtime-hover-help-facts", pickingMode = PickingMode.Ignore };
            factsLabel.AddToClassList("hover-help-facts");
            card.Add(factsLabel);

            card.RegisterCallback<GeometryChangedEvent>(_ => PositionCard());
            root.Add(card);
            Hide();

            root.RegisterCallback<PointerMoveEvent>(evt =>
            {
                var target = ResolveTarget(evt.target as VisualElement);
                if (target == activeTarget) return;
                Hide();
                activeTarget = target;
                if (target == null) return;
                var point = root.WorldToLocal(evt.position);
                delayItem = root.schedule.Execute(() => Show(target, point)).StartingIn(420);
            });
            root.RegisterCallback<PointerDownEvent>(_ => Hide(), TrickleDown.TrickleDown);
            root.RegisterCallback<WheelEvent>(_ => Hide(), TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(_ => Hide(), TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(evt =>
            {
                var target = ResolveTarget(evt.target as VisualElement);
                if (target == null) return;
                Hide();
                activeTarget = target;
                var point = root.WorldToLocal(new Vector2(target.worldBound.xMin, target.worldBound.yMax));
                delayItem = root.schedule.Execute(() => Show(target, point)).StartingIn(550);
            });
            root.RegisterCallback<FocusOutEvent>(_ => Hide());
            root.RegisterCallback<PointerLeaveEvent>(evt =>
            {
                if (evt.target == root) Hide();
            });
        }

        /// <summary>Installs a runtime hover and keyboard-focus tooltip overlay on <paramref name="root"/>.</summary>
        public static WorkbenchTooltips Attach(VisualElement root) => new WorkbenchTooltips(root);

        /// <summary>Creates a compact '(?)' affordance badge for scientific or non-obvious parameters.</summary>
        public static Label CreateHelpBadge(string tooltip)
        {
            var badge = new Label("?") { tooltip = tooltip };
            badge.AddToClassList("help-badge");
            return badge;
        }

        /// <summary>Returns true when <paramref name="key"/> benefits from an explicit visible '(?)' badge.</summary>
        public static bool NeedsHelpBadge(string key)
        {
            switch (key)
            {
                case "kappa":
                case "mu":
                case "kappaElevation":
                case "muElevation":
                case "directionDistribution":
                case "aglHeight":
                case "groundLayerMask":
                case "autoTrim":
                case "autoTrimSettings":
                case "headingReference":
                case "useHeadingReference":
                case "headingReferenceId":
                case "frequency":
                case "contrast":
                case "dutyCycle":
                case "waveform":
                case "faintDetailCutoff":
                case "exposure":
                case "northYawDegrees":
                case "horizonMaskDegrees":
                case "rugosity":
                case "heightSmoothingCm":
                case "normalRadiusCm":
                case "tiltResponse":
                case "visibilityMatrix":
                case "volumeHalfExtentMetres":
                case "sphereDiameter":
                case "walkingPositionGain":
                case "walkingOrientationGain":
                case "numberOfRings":
                case "hexRadius":
                case "seamlessPeriodicView":
                case "visualAngleDegrees":
                case "targetSizeMeters":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Finds the innermost ancestor (or self) carrying a non-empty tooltip.</summary>
        public static VisualElement ResolveTarget(VisualElement leaf)
        {
            for (var current = leaf; current != null; current = current.parent)
                if (!string.IsNullOrWhiteSpace(current.tooltip))
                    return current;
            return null;
        }

        /// <summary>Suppresses unhelpful popups that merely repeat a control's already-visible text.</summary>
        public static bool ShouldShowTooltip(string visibleLabel, string tooltipText)
        {
            if (string.IsNullOrWhiteSpace(tooltipText)) return false;
            string cleanTip = NormalizeText(tooltipText);
            if (cleanTip.Length == 0) return false;
            string cleanLabel = NormalizeText(visibleLabel);
            if (cleanLabel.Length == 0) return true;
            return !string.Equals(cleanLabel, cleanTip, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Splits a tooltip into main prose and an optional structured JSON/range footer.</summary>
        public static (string body, string facts) SplitBodyAndFacts(string tooltipText)
        {
            if (string.IsNullOrWhiteSpace(tooltipText)) return ("", "");
            int marker = tooltipText.IndexOf("\n\nJSON:", StringComparison.Ordinal);
            if (marker < 0) marker = tooltipText.IndexOf("\n\nShortcut:", StringComparison.Ordinal);
            if (marker < 0) return (tooltipText.Trim(), "");
            return (tooltipText.Substring(0, marker).Trim(), tooltipText.Substring(marker + 2).Trim());
        }

        private static string NormalizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            return text.Trim().TrimEnd('.', '…', ':');
        }

        private static string ExtractVisibleLabel(VisualElement target, out VisualElement settingOwner)
        {
            settingOwner = target;
            while (settingOwner != null &&
                   !settingOwner.ClassListContains("studio-setting") &&
                   !settingOwner.ClassListContains("ui-form-row") &&
                   !settingOwner.ClassListContains("schema-browser-row"))
            {
                settingOwner = settingOwner.parent;
            }

            if (target.ClassListContains("studio-setting") || target.ClassListContains("setting-title") || target.ClassListContains("help-badge") ||
                target.ClassListContains("ui-form-row") || target.ClassListContains("ui-form-label-title") ||
                target.ClassListContains("schema-browser-row") || target.ClassListContains("schema-browser-title"))
            {
                return settingOwner?.Q<Label>(className: "ui-form-label-title")?.text
                    ?? settingOwner?.Q<Label>(className: "schema-browser-title")?.text
                    ?? settingOwner?.Q<Label>(className: "setting-title")?.text ?? "";
            }

            if (target.ClassListContains("schema-card-header"))
                return target.Q<Label>(className: "schema-card-title")?.text ?? "";

            if (target is Button button)
            {
                if (!string.IsNullOrWhiteSpace(button.text)) return button.text;
                var inner = button.Q<Label>();
                return inner?.text ?? "";
            }
            var ownLabel = target.Q<Label>(className: "unity-base-field__label") ?? target.Q<Label>(className: "ui-form-label-title") ?? target.Q<Label>();
            if (ownLabel != null && !string.IsNullOrWhiteSpace(ownLabel.text)) return ownLabel.text;
            return settingOwner?.Q<Label>(className: "ui-form-label-title")?.text
                ?? settingOwner?.Q<Label>(className: "schema-browser-title")?.text
                ?? settingOwner?.Q<Label>(className: "setting-title")?.text ?? "";
        }

        private void Show(VisualElement target, Vector2 point)
        {
            if (target == null || target.panel == null || string.IsNullOrWhiteSpace(target.tooltip)) return;
            string text = target.tooltip;
            string visibleLabel = ExtractVisibleLabel(target, out var owner);
            bool iconOnlyCollapsedNav = false;
            for (var cur = target; cur != null; cur = cur.parent)
                if (cur.ClassListContains("navigation-collapsed")) { iconOnlyCollapsedNav = true; break; }
            if (!iconOnlyCollapsedNav && !ShouldShowTooltip(visibleLabel, text)) return;

            string ownerTitle = owner?.Q<Label>(className: "ui-form-label-title")?.text
                ?? owner?.Q<Label>(className: "setting-title")?.text;
            string heading = !string.IsNullOrWhiteSpace(visibleLabel) && visibleLabel != "?"
                ? visibleLabel
                : (!string.IsNullOrWhiteSpace(ownerTitle) ? ownerTitle : (!string.IsNullOrWhiteSpace(target.name) && !target.name.Contains("-") ? target.name : "Control help"));
            if (!string.IsNullOrWhiteSpace(ownerTitle) && !string.Equals(ownerTitle, heading, StringComparison.OrdinalIgnoreCase) && heading.Length <= 18 && owner != target)
                heading = ownerTitle + " · " + heading;

            var (body, facts) = SplitBodyAndFacts(text);
            titleLabel.text = heading;
            bodyLabel.text = body;
            factsLabel.text = facts;
            factsLabel.style.display = string.IsNullOrEmpty(facts) ? DisplayStyle.None : DisplayStyle.Flex;

            anchorPoint = point;
            card.style.display = DisplayStyle.Flex;
            card.BringToFront();
            float width = Mathf.Min(420f, Mathf.Max(220f, root.resolvedStyle.width - 32f));
            card.style.width = width;
            PositionCard();
        }

        private void PositionCard()
        {
            if (card == null || card.resolvedStyle.display == DisplayStyle.None) return;
            float width = card.resolvedStyle.width, height = card.resolvedStyle.height;
            if (float.IsNaN(width) || width <= 0) width = Mathf.Min(420f, root.resolvedStyle.width - 32f);
            if (float.IsNaN(height) || height <= 0) height = 180f;
            float x = anchorPoint.x + 14f, y = anchorPoint.y + 18f;
            if (x + width > root.resolvedStyle.width - 16f) x = anchorPoint.x - width - 14f;
            if (y + height > root.resolvedStyle.height - 16f) y = anchorPoint.y - height - 14f;
            card.style.left = Mathf.Clamp(x, 12f, Mathf.Max(12f, root.resolvedStyle.width - width - 12f));
            card.style.top = Mathf.Clamp(y, 12f, Mathf.Max(12f, root.resolvedStyle.height - height - 12f));
        }

        /// <summary>Dismisses any active or scheduled tooltip immediately.</summary>
        public void Hide()
        {
            delayItem?.Pause();
            activeTarget = null;
            if (card != null) card.style.display = DisplayStyle.None;
        }
    }
}
