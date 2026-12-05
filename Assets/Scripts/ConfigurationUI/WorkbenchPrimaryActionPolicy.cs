using System;

namespace ConfigurationUI
{
    /// <summary>Top-level 4-area navigation destinations in MATREX VR.</summary>
    public enum WorkbenchArea
    {
        Run = 0,
        Experiment = 1,
        Recordings = 2,
        RigSetup = 3
    }

    /// <summary>3-level progressive reveal inside the Experiment area.</summary>
    public enum ExperimentStage
    {
        Presets = 1,
        Steps = 2,
        StepDetails = 3
    }

    /// <summary>Resolved footer primary action behavior.</summary>
    public enum PrimaryActionKind
    {
        StartExperiment = 0,
        PreparePreExperiment = 1,
        SaveApparatus = 2,
        ApplyRigConfiguration = SaveApparatus,
        ReplayRecording = 3,
        LinkUnlinkedStimulus = 4
    }

    public sealed class WorkbenchActionContext
    {
        public WorkbenchArea Area { get; set; }
        public ExperimentStage Stage { get; set; } = ExperimentStage.Steps;
        public bool IsApparatusConfigured { get; set; }
        public bool IsQuickStart { get; set; }
        public bool IsDemo { get; set; }
        public bool UsePreExperimentScene { get; set; }
        public bool HasSelectedRecording { get; set; }
        public bool SelectedRecordingPlayable { get; set; }
        public bool HasRawJsonDraft { get; set; }
        public bool IsPreparing { get; set; }
        public bool IsSequenceStopping { get; set; }
        public int ValidationErrorCount { get; set; }
        public string ActiveSequenceTitle { get; set; } = "Experiment Sequence";
        public int SequenceStepCount { get; set; }
        public bool EditingUnlinkedDocument { get; set; }
        public string EditingDocumentTitle { get; set; }
    }

    public sealed class WorkbenchActionDecision
    {
        public PrimaryActionKind Kind { get; set; }
        public string Label { get; set; }
        public string Icon { get; set; }
        public string Tooltip { get; set; }
        public bool Enabled { get; set; }
        public string RunTargetBadge { get; set; }
        public string RunTargetTitle { get; set; }
    }

    /// <summary>
    /// Pure, host-testable policy computing context-honest footer CTAs and run-target badges
    /// across Run, Experiment (Stages 1/2/3), Recordings, and Rig Setup.
    /// </summary>
    public static class WorkbenchPrimaryActionPolicy
    {
        public static bool IsApparatusDraft(bool isApparatusConfigured, bool isQuickStart) =>
            !isApparatusConfigured && !isQuickStart;

        public static WorkbenchActionDecision Evaluate(WorkbenchActionContext ctx)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));

            if (ctx.Area == WorkbenchArea.Recordings)
            {
                return new WorkbenchActionDecision
                {
                    Kind = PrimaryActionKind.ReplayRecording,
                    Label = "Replay selected",
                    Icon = "play",
                    Tooltip = ctx.HasSelectedRecording
                        ? "Open read-only Same-Build Replay for the selected recording."
                        : "Select a finalized recording from the list to launch Same-Build Replay.",
                    Enabled = ctx.HasSelectedRecording && ctx.SelectedRecordingPlayable && !ctx.IsPreparing && !ctx.IsSequenceStopping,
                    RunTargetBadge = null,
                    RunTargetTitle = null
                };
            }

            bool apparatusDraft = IsApparatusDraft(ctx.IsApparatusConfigured, ctx.IsQuickStart);
            if (ctx.Area == WorkbenchArea.RigSetup)
            {
                return new WorkbenchActionDecision
                {
                    Kind = PrimaryActionKind.SaveApparatus,
                    Label = "Save Rig Setup",
                    Icon = "system",
                    Tooltip = apparatusDraft
                        ? "Validate and save the apparatus, then return to the Run launchpad. The experiment does not start."
                        : "Validate and save rig hardware settings to system.json. This does not start an experiment.",
                    Enabled = ctx.ValidationErrorCount == 0 && !ctx.HasRawJsonDraft && !ctx.IsPreparing && !ctx.IsSequenceStopping,
                    RunTargetBadge = apparatusDraft ? "RIG DRAFT" : "RIG SETUP",
                    RunTargetTitle = apparatusDraft ? "Save rig setup before running" : "Saves system.json · does not start run"
                };
            }

            if (apparatusDraft)
            {
                return new WorkbenchActionDecision
                {
                    Kind = PrimaryActionKind.SaveApparatus,
                    Label = "Use configuration",
                    Icon = "system",
                    Tooltip = "Validate and save the apparatus, then return to the experiment workspace. The experiment does not start.",
                    Enabled = ctx.ValidationErrorCount == 0 && !ctx.HasRawJsonDraft && !ctx.IsPreparing && !ctx.IsSequenceStopping,
                    RunTargetBadge = "RIG DRAFT",
                    RunTargetTitle = "Save rig setup before running"
                };
            }

            if (ctx.Area == WorkbenchArea.Experiment && ctx.Stage == ExperimentStage.StepDetails && ctx.EditingUnlinkedDocument)
            {
                string docTitle = string.IsNullOrWhiteSpace(ctx.EditingDocumentTitle) ? "this stimulus" : ctx.EditingDocumentTitle;
                return new WorkbenchActionDecision
                {
                    Kind = PrimaryActionKind.LinkUnlinkedStimulus,
                    Label = "Add to sequence",
                    Icon = "plus",
                    Tooltip = $"Append '{docTitle}' as a step in '{ctx.ActiveSequenceTitle}' so it will run when you start the experiment.",
                    Enabled = !ctx.HasRawJsonDraft && !ctx.IsPreparing && !ctx.IsSequenceStopping,
                    RunTargetBadge = "UNLINKED FILE",
                    RunTargetTitle = $"Active sequence: {ctx.ActiveSequenceTitle}"
                };
            }

            string stepSuffix = ctx.SequenceStepCount == 1 ? "1 step" : $"{ctx.SequenceStepCount} steps";
            string targetSummary = string.IsNullOrWhiteSpace(ctx.ActiveSequenceTitle)
                ? stepSuffix
                : $"{ctx.ActiveSequenceTitle} · {stepSuffix}";

            bool canStart = ctx.ValidationErrorCount == 0 && !ctx.HasRawJsonDraft && !ctx.IsPreparing && !ctx.IsSequenceStopping;

            if (ctx.UsePreExperimentScene)
            {
                return new WorkbenchActionDecision
                {
                    Kind = PrimaryActionKind.PreparePreExperiment,
                    Label = ctx.IsDemo ? "Prepare demo" : "Prepare experiment",
                    Icon = "play",
                    Tooltip = $"Save '{ctx.ActiveSequenceTitle}' and open the live pre-experiment scene. Recording begins after Start experiment.",
                    Enabled = canStart,
                    RunTargetBadge = ctx.IsDemo ? "DEMO TARGET" : "NEXT RUN",
                    RunTargetTitle = targetSummary
                };
            }

            return new WorkbenchActionDecision
            {
                Kind = PrimaryActionKind.StartExperiment,
                Label = ctx.IsDemo ? "Start demo" : "Start experiment",
                Icon = "play",
                Tooltip = ctx.IsDemo
                    ? $"Start '{ctx.ActiveSequenceTitle}' in hardware-free demo mode with keyboard controls and simulated movement."
                    : $"Save and validate '{ctx.ActiveSequenceTitle}', connect configured tracking inputs, and start recording.",
                Enabled = canStart,
                RunTargetBadge = ctx.IsDemo ? "DEMO TARGET" : "NEXT RUN",
                RunTargetTitle = targetSummary
            };
        }
    }
}
