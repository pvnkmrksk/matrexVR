#!/usr/bin/env python3
"""Verify WorkbenchPrimaryActionPolicy footer CTA decisions and MainController/ExperimentInput Escape gating offline."""
from pathlib import Path
from xml.sax.saxutils import escape
from test_system_display_routing import declaration
import os
import re
import subprocess
import tempfile

from _dotnet_test_env import find_dotnet

ROOT = Path(__file__).resolve().parents[1]

PRELUDE = r'''
using System;
using System.Collections.Generic;
using ConfigurationUI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ConfigurationUI
{
    public static class ConfigWorkbench { public static bool IsOpen; }
}
public static class RuntimeFrameRateEditor { public static bool IsOpen; }
namespace UnityEngine
{
    public sealed class Canvas { public bool isActiveAndEnabled = true; }
    public sealed class GameObject
    {
        public bool activeInHierarchy = true;
        public object input;
        public T GetComponent<T>() where T : class => input as T;
        public T GetComponentInParent<T>() where T : class => null;
    }
}
namespace UnityEngine.UI
{
    public sealed class InputField { public bool isActiveAndEnabled = true, isFocused = true; public bool IsInteractable() => true; }
}
namespace TMPro
{
    public sealed class TMP_InputField { public bool isActiveAndEnabled = true, isFocused = true; public bool IsInteractable() => true; }
}
namespace UnityEngine.EventSystems
{
    public sealed class EventSystem { public static EventSystem current; public GameObject currentSelectedGameObject; }
}
public static class ExperimentInput
{
    public sealed class ActionState { public bool pressed; public bool WasPressedThisFrame() => pressed; }
    public static readonly ActionState Cancel = new ActionState();
    private static ActionState Action(string name) => Cancel;
    INPUT_PRODUCTION
}
public sealed class MainController
{
    private bool sequenceStarted;
    public int escapes;
    private void HandleBogongGainInput() { }
    private void ManageTimerAndTransitions() { }
    private void HandleEscape() { escapes++; }
    public void Tick() => Update();
    CONTROLLER_PRODUCTION
}

static class Program
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    public static void Main()
    {
        // 1. Recordings area: Replay selected (never starts acquisition or completes hardware)
        var recNone = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Recordings,
            HasSelectedRecording = false,
            SelectedRecordingPlayable = false
        });
        Check(recNone.Kind == PrimaryActionKind.ReplayRecording && recNone.Label == "Replay selected" && !recNone.Enabled,
            "Unselected recording library must disable Replay selected");

        var recPlayable = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Recordings,
            HasSelectedRecording = true,
            SelectedRecordingPlayable = true
        });
        Check(recPlayable.Kind == PrimaryActionKind.ReplayRecording && recPlayable.Label == "Replay selected" && recPlayable.Enabled && recPlayable.RunTargetBadge == null,
            "Playable recording selection must enable Replay selected without run-target badge");

        var recBusy = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Recordings,
            HasSelectedRecording = true,
            SelectedRecordingPlayable = true,
            IsPreparing = true
        });
        Check(!recBusy.Enabled, "Preparing state must disable Replay selected");

        // 2. Rig Setup ALWAYS evaluates to SaveApparatus ("Save Rig Setup"), whether draft or configured
        Check(WorkbenchPrimaryActionPolicy.IsApparatusDraft(false, false) &&
              !WorkbenchPrimaryActionPolicy.IsApparatusDraft(true, false) &&
              !WorkbenchPrimaryActionPolicy.IsApparatusDraft(false, true),
            "IsApparatusDraft must trigger only when unconfigured and not QuickStart");

        var draftOk = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.RigSetup,
            IsApparatusConfigured = false,
            IsQuickStart = false,
            ValidationErrorCount = 0
        });
        Check(draftOk.Kind == PrimaryActionKind.SaveApparatus &&
              draftOk.Label == "Save Rig Setup" &&
              draftOk.Enabled,
            "Draft Rig Setup CTA must expose Save Rig Setup without implying experiment start");

        var configuredRigOk = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.RigSetup,
            IsApparatusConfigured = true,
            IsQuickStart = false,
            ActiveSequenceTitle = "Optomotor Sweep",
            SequenceStepCount = 3,
            ValidationErrorCount = 0
        });
        Check(configuredRigOk.Kind == PrimaryActionKind.SaveApparatus &&
              configuredRigOk.Label == "Save Rig Setup" &&
              configuredRigOk.Enabled,
            "Configured Rig Setup CTA must still expose Save Rig Setup and never fall through to Start experiment");

        var draftErr = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.RigSetup,
            IsApparatusConfigured = true,
            IsQuickStart = false,
            ValidationErrorCount = 1
        });
        Check(draftErr.Kind == PrimaryActionKind.SaveApparatus &&
              draftErr.Label == "Save Rig Setup" &&
              !draftErr.Enabled,
            "Hardware errors on Rig Setup must disable Save Rig Setup");

        // 3. Unlinked stimulus in Experiment Stage 3 (StepDetails): context-honest Add to sequence
        var unlinked = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Experiment,
            Stage = ExperimentStage.StepDetails,
            IsApparatusConfigured = true,
            EditingUnlinkedDocument = true,
            EditingDocumentTitle = "Yaw Grating Sweep",
            ActiveSequenceTitle = "Locust Social Coupling",
            SequenceStepCount = 2
        });
        Check(unlinked.Kind == PrimaryActionKind.LinkUnlinkedStimulus &&
              unlinked.Label == "Add to sequence" &&
              unlinked.RunTargetBadge == "UNLINKED FILE" &&
              unlinked.Tooltip.Contains("Yaw Grating Sweep") &&
              unlinked.Tooltip.Contains("Locust Social Coupling") &&
              unlinked.Enabled,
            "Editing an unlinked stimulus in StepDetails must prevent silent sequence mismatch");

        // 4. Configured live experiment across Run & Experiment Stages 1/2/3
        var live = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Run,
            IsApparatusConfigured = true,
            ActiveSequenceTitle = "Optomotor Sweep",
            SequenceStepCount = 3
        });
        Check(live.Kind == PrimaryActionKind.StartExperiment &&
              live.Label == "Start experiment" &&
              live.Enabled &&
              live.RunTargetBadge == "NEXT RUN" &&
              live.RunTargetTitle == "Optomotor Sweep · 3 steps",
            "Configured live session must expose Start experiment and clear NEXT RUN summary");

        var liveInvalid = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Experiment,
            Stage = ExperimentStage.Steps,
            IsApparatusConfigured = true,
            ValidationErrorCount = 2
        });
        Check(!liveInvalid.Enabled, "Validation errors must disable Start experiment");

        var liveRawJson = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Experiment,
            Stage = ExperimentStage.StepDetails,
            IsApparatusConfigured = true,
            HasRawJsonDraft = true
        });
        Check(!liveRawJson.Enabled, "Unapplied raw JSON draft must disable Start experiment");

        // 5. Hardware-free Demo & Pre-Experiment staging
        var demo = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Run,
            IsQuickStart = true,
            IsDemo = true,
            ActiveSequenceTitle = "Milky Way Sky",
            SequenceStepCount = 1
        });
        Check(demo.Kind == PrimaryActionKind.StartExperiment &&
              demo.Label == "Start demo" &&
              demo.RunTargetBadge == "DEMO TARGET" &&
              demo.RunTargetTitle == "Milky Way Sky · 1 step",
            "Demo session must clearly label Start demo and DEMO TARGET");

        var livePre = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Run,
            IsApparatusConfigured = true,
            UsePreExperimentScene = true,
            ActiveSequenceTitle = "Selwyn Flight"
        });
        Check(livePre.Kind == PrimaryActionKind.PreparePreExperiment &&
              livePre.Label == "Prepare experiment" &&
              livePre.Tooltip.Contains("Recording begins after"),
            "Pre-experiment option must relabel CTA to Prepare experiment");

        var demoPre = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
        {
            Area = WorkbenchArea.Run,
            IsQuickStart = true,
            IsDemo = true,
            UsePreExperimentScene = true,
            ActiveSequenceTitle = "Forest Walk"
        });
        Check(demoPre.Kind == PrimaryActionKind.PreparePreExperiment && demoPre.Label == "Prepare demo",
            "Pre-experiment demo must relabel CTA to Prepare demo");

        // 6. Runtime Escape & hotkey input-gate boundary (MainController.Update + ExperimentInput)
        var dispatcher = new MainController();
        ConfigurationUI.ConfigWorkbench.IsOpen = true;
        ExperimentInput.Cancel.pressed = true;
        Check(ExperimentInput.IsEditingText && !ExperimentInput.Pressed("Cancel"),
            "Open workbench must suppress ordinary gameplay shortcuts via IsEditingText");
        dispatcher.Tick();
        Check(dispatcher.escapes == 1,
            "MainController.Update must still route explicit Escape press-edge to HandleEscape during setup");
        ExperimentInput.Cancel.pressed = false;
        dispatcher.Tick();
        Check(dispatcher.escapes == 1, "Setup Escape must not fire without a press edge");

        ConfigurationUI.ConfigWorkbench.IsOpen = false;
        ExperimentInput.Cancel.pressed = true;
        EventSystem.current = new EventSystem { currentSelectedGameObject = new GameObject { input = new InputField() } };
        dispatcher.Tick();
        Check(dispatcher.escapes == 1, "Focused runtime InputField must retain its Escape guard");

        EventSystem.current = null;
        RuntimeFrameRateEditor.IsOpen = true;
        dispatcher.Tick();
        Check(dispatcher.escapes == 1, "Live frame-rate cap editor must suppress experiment shortcuts and Escape stop");

        RuntimeFrameRateEditor.IsOpen = false;
        dispatcher.Tick();
        Check(dispatcher.escapes == 2, "Ordinary experiment/replay Escape must reach HandleEscape");

        Console.WriteLine($"PASS: {checks} WorkbenchPrimaryActionPolicy and runtime Escape-gate checks.");
    }
}
'''


def main():
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    version = max(map(int, re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M)))

    inputs = (ROOT / "Assets/Scripts/ExperimentInput.cs").read_text(encoding="utf-8")
    input_production = declaration(inputs, "public static bool IsEditingText")
    for signature in ("public static bool Pressed(string name) =>", "public static bool CancelPressed =>"):
        start = inputs.index(signature)
        input_production += "\n" + inputs[start:inputs.index(";", start) + 1]
    controller = declaration((ROOT / "Assets/Scripts/MainController.cs").read_text(encoding="utf-8"), "void Update()")
    policy_path = ROOT / "Assets/Scripts/ConfigurationUI/WorkbenchPrimaryActionPolicy.cs"

    with tempfile.TemporaryDirectory(prefix="matrex-primary-action-") as folder:
        temporary = Path(folder)
        (temporary / "Program.cs").write_text(
            PRELUDE.replace("INPUT_PRODUCTION", input_production).replace("CONTROLLER_PRODUCTION", controller),
            encoding="utf-8",
        )
        (temporary / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        project = temporary / "Regression.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f'<ItemGroup><Compile Include="{escape(str(policy_path))}" /></ItemGroup>'
            f"</Project>"
        )
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        result = subprocess.run(
            [dotnet, "build", str(project), "--configfile", str(temporary / "NuGet.Config"), "-p:UseSharedCompilation=false", "-v:q"],
            env=env,
            capture_output=True,
            text=True,
        )
        if result.returncode:
            raise SystemExit(result.stdout + result.stderr)
        subprocess.run([dotnet, str(temporary / f"bin/Debug/net{version}.0/Regression.dll")], env=env, check=True)


if __name__ == "__main__":
    main()
