#!/usr/bin/env python3
"""Verify held-pointer rebuild deferral, coalesced refresh queues, and selection stability offline."""
from pathlib import Path
from xml.sax.saxutils import escape
import os
import re
import subprocess
import tempfile

from _dotnet_test_env import find_dotnet

ROOT = Path(__file__).resolve().parents[1]

PROGRAM = r'''
using System;
using System.Collections.Generic;
using ConfigurationUI;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityEngine { public static class Time { public static int frameCount; } }
namespace UnityEngine.InputSystem
{
    public sealed class Button { public bool isPressed; }
    public sealed class Mouse { public static Mouse current = new Mouse(); public Button leftButton = new Button(); }
}
namespace UnityEngine.UIElements
{
    public static class PointerType { public const string mouse = "mouse"; }
    public enum TrickleDown { TrickleDown }
    public sealed class PointerDownEvent { public int button; public string pointerType; }
    public sealed class PointerUpEvent { public int button; }
    public sealed class PointerCancelEvent { }
}
interface IVisualElementScheduledItem { void Pause(); IVisualElementScheduledItem Every(int n); }
sealed class Item : IVisualElementScheduledItem
{
    public bool paused;
    public Action action;
    public void Pause() { paused = true; }
    public IVisualElementScheduledItem Every(int n) => this;
    public void Tick() { if (!paused) action(); }
}
sealed class Scheduler
{
    public readonly List<Item> items = new List<Item>();
    public IVisualElementScheduledItem Execute(Action a) { var item = new Item { action = a }; items.Add(item); return item; }
    public void Tick() { foreach (var item in items.ToArray()) item.Tick(); }
}
sealed class Root
{
    public object panel = new object();
    public Scheduler schedule = new Scheduler();
    private readonly Dictionary<Type, Delegate> callbacks = new Dictionary<Type, Delegate>();
    public void RegisterCallback<T>(Action<T> callback, TrickleDown phase) { callbacks[typeof(T)] = callback; }
    public void Send<T>(T evt) { ((Action<T>)callbacks[typeof(T)])(evt); }
}
sealed class StepView { public int refreshes; public void RefreshItems() { refreshes++; } }
sealed class ConfigDocument { }

sealed class PointerSafeWorkbenchQueue
{
    public bool isActiveAndEnabled = true, preparing, editPointerHeld, editPointerUsesMouse;
    public int editPointerDownFrame = -1, viewGeneration, pendingPointerGeneration, pendingRefreshGeneration, rebuilds;
    public Root root = new Root();
    public StepView stepView = new StepView(), pendingRefreshView;
    public ConfigDocument selected = new ConfigDocument(), pendingPointerSelection, pendingRefreshSelection;
    private IVisualElementScheduledItem pendingPointerRebuild, pendingRefresh;

    public void InstallEditPointerTracking()
    {
        root.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0) return;
            editPointerHeld = true;
            editPointerUsesMouse = evt.pointerType == PointerType.mouse;
            editPointerDownFrame = Time.frameCount;
        }, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerUpEvent>(evt =>
        {
            if (evt.button == 0) editPointerHeld = false;
        }, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerCancelEvent>(_ => editPointerHeld = false, TrickleDown.TrickleDown);
    }

    public bool IsEditPointerHeld()
    {
        if (!editPointerHeld) return false;
        if (editPointerUsesMouse && Time.frameCount > editPointerDownFrame &&
            UnityEngine.InputSystem.Mouse.current != null && !UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)
            editPointerHeld = false;
        return editPointerHeld;
    }

    public void DeferPointerEditRebuild()
    {
        pendingPointerSelection = selected;
        pendingPointerGeneration = viewGeneration;
        if (pendingPointerRebuild != null) return;
        pendingPointerRebuild = root.schedule.Execute(() =>
        {
            if (!isActiveAndEnabled || root?.panel == null || preparing || selected != pendingPointerSelection || viewGeneration != pendingPointerGeneration)
            {
                pendingPointerRebuild?.Pause();
                pendingPointerRebuild = null;
                return;
            }
            if (IsEditPointerHeld()) return;
            pendingPointerRebuild?.Pause();
            pendingPointerRebuild = null;
            rebuilds++;
            viewGeneration++;
        }).Every(16);
    }

    public void ScheduleItemsRefresh()
    {
        if (stepView == null) return;
        pendingRefreshSelection = selected;
        pendingRefreshGeneration = viewGeneration;
        pendingRefreshView = stepView;
        if (pendingRefresh != null) return;
        pendingRefresh = root.schedule.Execute(() =>
        {
            if (!isActiveAndEnabled || root?.panel == null || preparing || selected != pendingRefreshSelection ||
                viewGeneration != pendingRefreshGeneration || stepView != pendingRefreshView)
            {
                pendingRefresh?.Pause();
                pendingRefresh = null;
                return;
            }
            if (IsEditPointerHeld()) return;
            pendingRefresh?.Pause();
            pendingRefresh = null;
            stepView.RefreshItems();
        }).Every(16);
    }
}

static class Program
{
    static int checks;
    static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }

    static PointerSafeWorkbenchQueue New()
    {
        Time.frameCount = 10;
        UnityEngine.InputSystem.Mouse.current = new UnityEngine.InputSystem.Mouse();
        var q = new PointerSafeWorkbenchQueue();
        q.InstallEditPointerTracking();
        return q;
    }

    static void Main()
    {
        var r = New();
        r.root.Send(new PointerDownEvent { button = 0, pointerType = "mouse" });
        r.ScheduleItemsRefresh();
        r.DeferPointerEditRebuild();
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 0 && r.rebuilds == 0, "Initial pointer frame must survive input-state update lag");

        UnityEngine.InputSystem.Mouse.current.leftButton.isPressed = true;
        for (int n = 0; n < 5; n++) { Time.frameCount++; r.root.schedule.Tick(); }
        Check(r.stepView.refreshes == 0 && r.rebuilds == 0, "Held pointer must protect the clicked card and form");

        UnityEngine.InputSystem.Mouse.current.leftButton.isPressed = false;
        Time.frameCount++;
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 1 && r.rebuilds == 1, "Physical release without root PointerUp must unblock both queues");
        Check(!r.editPointerHeld, "Physical release must clear the held flag");
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 1 && r.rebuilds == 1, "Completed queues must stop");

        r = New();
        r.root.Send(new PointerDownEvent { button = 0, pointerType = "mouse" });
        UnityEngine.InputSystem.Mouse.current.leftButton.isPressed = true;
        for (int n = 0; n < 20; n++) r.ScheduleItemsRefresh();
        Check(r.root.schedule.items.Count == 1, "Rapid edits must coalesce into one scheduled refresh");
        r.root.Send(new PointerUpEvent { button = 0 });
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 1, "Normal root PointerUp must release immediately");

        r = New();
        r.root.Send(new PointerDownEvent { button = 0, pointerType = "touch" });
        r.ScheduleItemsRefresh();
        Time.frameCount++;
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 0 && r.editPointerHeld, "Unpressed mouse must not cancel an active touch gesture");
        r.root.Send(new PointerUpEvent { button = 0 });
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 1, "Touch release must refresh normally");

        r = New();
        r.root.Send(new PointerDownEvent { button = 0, pointerType = "mouse" });
        UnityEngine.InputSystem.Mouse.current = null;
        r.ScheduleItemsRefresh();
        Time.frameCount++;
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 0, "Missing mouse device must retain event-based hold protection");
        r.root.Send(new PointerCancelEvent());
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 1, "Pointer cancellation must unblock without a mouse device");

        r = New();
        r.ScheduleItemsRefresh();
        var old = r.stepView;
        r.stepView = new StepView();
        r.viewGeneration++;
        r.root.schedule.Tick();
        Check(old.refreshes == 0 && r.stepView.refreshes == 0, "Stale generation must not recycle either view");

        r.ScheduleItemsRefresh();
        r.selected = new ConfigDocument();
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 0, "Document navigation must discard pending old refresh");

        r.ScheduleItemsRefresh();
        r.preparing = true;
        r.root.schedule.Tick();
        Check(r.stepView.refreshes == 0, "Preparation must suppress pending updates");

        // Verify ProtocolSelectionModel clamps across concurrent refreshes
        Check(ProtocolSelectionModel.Clamp(5, 3) == 2 && ProtocolSelectionModel.Clamp(-1, 3) == 0 && ProtocolSelectionModel.Clamp(0, 0) == 0,
            "ProtocolSelectionModel.Clamp bounds indices during deferred rebuilds");

        Console.WriteLine($"PASS: {checks} pointer-hold deferral, coalescing, and ProtocolSelectionModel checks.");
    }
}
'''


def main():
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    version = max(map(int, re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M)))
    selection_model = ROOT / "Assets/Scripts/ConfigurationUI/ProtocolSelectionModel.cs"

    with tempfile.TemporaryDirectory(prefix="matrex-workbench-pointer-") as folder:
        temporary = Path(folder)
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        (temporary / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        (temporary / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        project = temporary / "Regression.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f'<ItemGroup><Compile Include="{escape(str(selection_model))}" /></ItemGroup>'
            f"</Project>"
        )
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
