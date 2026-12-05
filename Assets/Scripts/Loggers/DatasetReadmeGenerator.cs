using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// Generates a self-documenting <c>README.md</c> inside each finalized recording directory
/// describing provenance, rig/animal hardware assignments, coordinate frames, physical units,
/// executed stimulus/phase schedules, file checksums, and per-file column dictionaries.
/// </summary>
public static class DatasetReadmeGenerator
{
    /// <summary>Canonical filename written at the root of each finalized dataset directory.</summary>
    public const string FileName = "README.md";

    private const long MaxInspectableJsonBytes = 16 * 1024 * 1024;
    private const int MaxScheduleRows = 250;

    /// <summary>
    /// Atomically writes <c>README.md</c> inside <paramref name="directory"/> from the finalized
    /// <paramref name="summary"/> manifest and archived run journals.
    /// </summary>
    public static void WriteAtomic(string directory, JObject summary)
    {
        if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentNullException(nameof(directory));
        directory = Path.GetFullPath(directory);
        string markdown = Generate(directory, summary ?? new JObject());
        string target = Path.Combine(directory, FileName);
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".writing";
        try
        {
            File.WriteAllText(temporary, markdown, new UTF8Encoding(false));
            if (File.Exists(target)) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    /// <summary>
    /// Builds the Markdown text for <c>README.md</c> without mutating any files in <paramref name="directory"/>.
    /// </summary>
    public static string Generate(string directory, JObject summary)
    {
        directory = Path.GetFullPath(directory);
        summary = summary ?? new JObject();

        JObject systemConfig = null;
        JObject sequenceConfig = null;
        try
        {
            var archive = new ReplaySessionArchive(directory);
            systemConfig = archive.SystemConfiguration;
            sequenceConfig = archive.Sequence;
        }
        catch
        {
            // Fall back to direct JSON inspection when partial/synthetic test directories omit replay manifests.
        }
        systemConfig = systemConfig ?? ReadJsonFile(Path.Combine(directory, "system_config.json"));
        sequenceConfig = sequenceConfig ?? ReadJsonFile(Path.Combine(directory, "sequenceConfig.json"));

        JObject animalMetadata = ReadJsonFile(Path.Combine(directory, "AnimalMetadata.json"))
            ?? ReadJsonFile(Path.Combine(directory, "FlyMetaData.json"));
        JObject experimentStart = ReadJsonFile(Path.Combine(directory, "experiment_start.json"));
        JObject reproducibility = ReadJsonFile(Path.Combine(directory, "reproducibility.json"));
        JObject companionProvenance = ReadJsonFile(Path.Combine(directory, "companion_provenance.json"));
        JObject mediaManifest = ReadJsonFile(Path.Combine(directory, "media_manifest.json")) ?? summary["media"] as JObject;
        List<JObject> presentations = ReadJsonLines(Path.Combine(directory, "presentations.jsonl"), MaxScheduleRows * 2);
        List<JObject> phaseEvents = ReadJsonLines(Path.Combine(directory, "experiment_phases.jsonl"), MaxScheduleRows * 4);
        List<JObject> headingEvents = ReadJsonLines(Path.Combine(directory, "heading_reference.jsonl"), MaxScheduleRows * 2);

        string runFolderName = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string experimentName = NonEmpty((string)summary["metadata"]?["experimentName"])
            ?? NonEmpty((string)animalMetadata?["ExperimentName"]);
        string sequenceTitle = NonEmpty((string)summary["metadata"]?["sequenceConfigTitle"])
            ?? NonEmpty((string)sequenceConfig?["title"]);
        string headingTitle = experimentName ?? sequenceTitle ?? runFolderName;

        var sb = new StringBuilder(16384);
        sb.Append("# MATREX VR Dataset — ").AppendLine(EscapeInline(headingTitle));
        sb.AppendLine();
        sb.AppendLine("Self-documenting recording summary generated automatically when this run was finalized.");
        sb.AppendLine("All machine-verifiable checksums and row counts mirror `recording_manifest.json`.");
        sb.AppendLine();

        AppendOverviewSection(sb, runFolderName, summary, animalMetadata, systemConfig, sequenceConfig, experimentStart, reproducibility);
        AppendRigHardwareSection(sb, summary, systemConfig, animalMetadata, companionProvenance, mediaManifest);
        AppendCoordinateAndUnitsSection(sb, systemConfig, sequenceConfig, presentations);
        AppendScheduleSection(sb, sequenceConfig, presentations, phaseEvents, headingEvents);
        AppendFileInventorySection(sb, directory, summary, mediaManifest);
        AppendColumnDictionarySection(sb, directory, summary);
        AppendQuickStartSection(sb, runFolderName, summary);

        return sb.ToString();
    }

    private static void AppendOverviewSection(
        StringBuilder sb,
        string runFolderName,
        JObject summary,
        JObject animalMetadata,
        JObject systemConfig,
        JObject sequenceConfig,
        JObject experimentStart,
        JObject reproducibility)
    {
        sb.AppendLine("## 1. Run Overview & Provenance");
        sb.AppendLine();
        sb.AppendLine("| Field | Value |");
        sb.AppendLine("| --- | --- |");
        AppendKeyValueRow(sb, "Run Folder", "`" + EscapeCell(runFolderName) + "`");

        JObject lifecycle = summary["lifecycle"] as JObject;
        string status = NonEmpty((string)lifecycle?["status"]) ?? "unknown";
        string outcome = NonEmpty((string)lifecycle?["sequenceOutcome"]) ?? "unknown";
        string endReason = NonEmpty((string)lifecycle?["endReason"]) ?? "n/a";
        bool drained = (bool?)lifecycle?["writersDrained"] == true;
        AppendKeyValueRow(sb, "Lifecycle & Outcome",
            $"`{EscapeCell(status)}` (outcome: `{EscapeCell(outcome)}`, reason: `{EscapeCell(endReason)}`, writers drained: `{(drained ? "true" : "false")}`)");

        string expName = NonEmpty((string)summary["metadata"]?["experimentName"]) ?? NonEmpty((string)animalMetadata?["ExperimentName"]);
        string experimenter = NonEmpty((string)summary["metadata"]?["experimenterName"]) ?? NonEmpty((string)animalMetadata?["ExperimenterName"]);
        if (expName != null) AppendKeyValueRow(sb, "Experiment Name", EscapeCell(expName));
        if (experimenter != null) AppendKeyValueRow(sb, "Experimenter", EscapeCell(experimenter));
        string notes = NonEmpty((string)animalMetadata?["Notes"]) ?? NonEmpty((string)animalMetadata?["Comments"]);
        if (notes != null) AppendKeyValueRow(sb, "Operator Notes", EscapeCell(notes));

        string seqTitle = NonEmpty((string)summary["metadata"]?["sequenceConfigTitle"]) ?? NonEmpty((string)sequenceConfig?["title"]);
        if (seqTitle != null) AppendKeyValueRow(sb, "Sequence Title", EscapeCell(seqTitle));

        string[] plannedScenes = ReadStringArray(summary["metadata"]?["plannedSceneNames"] as JArray);
        string[] observedScenes = ReadStringArray(summary["observed"]?["sceneNames"] as JArray);
        if (plannedScenes.Length > 0 || observedScenes.Length > 0)
        {
            string plannedText = plannedScenes.Length > 0 ? string.Join(", ", plannedScenes.Select(s => "`" + EscapeCell(s) + "`")) : "none";
            string observedText = observedScenes.Length > 0 ? string.Join(", ", observedScenes.Select(s => "`" + EscapeCell(s) + "`")) : "none";
            AppendKeyValueRow(sb, "Scenes (Planned / Observed)", $"Planned: {plannedText} — Observed in pose logs: {observedText}");
        }

        string startLocal = NonEmpty((string)summary["wallClockStartLocal"]);
        string endLocal = NonEmpty((string)summary["wallClockEndLocal"]);
        double? spanSeconds = (double?)summary["wallClockSpanSeconds"];
        if (startLocal != null || endLocal != null)
        {
            string spanText = spanSeconds.HasValue ? string.Format(CultureInfo.InvariantCulture, " ({0:F3} s local wall-clock span)", spanSeconds.Value) : "";
            AppendKeyValueRow(sb, "Pose Wall-Clock Window", $"`{EscapeCell(startLocal ?? "n/a")}` to `{EscapeCell(endLocal ?? "n/a")}`{spanText}");
        }

        if (experimentStart != null)
        {
            string startUtc = NonEmpty((string)experimentStart["startedUtc"]) ?? NonEmpty((string)experimentStart["utc"]);
            double? prepSec = (double?)experimentStart["preparationSeconds"];
            string firstScene = NonEmpty((string)experimentStart["scene"]);
            string details = string.Join(", ", new[] {
                 startUtc != null ? $"UTC `{EscapeCell(startUtc)}`" : null,
                firstScene != null ? $"scene `{EscapeCell(firstScene)}`" : null,
                prepSec.HasValue ? string.Format(CultureInfo.InvariantCulture, "prep {0:F3} s", prepSec.Value) : null
            }.Where(x => x != null));
            if (!string.IsNullOrEmpty(details)) AppendKeyValueRow(sb, "Experiment Start Marker", details);
        }

        string finalizedUtc = NonEmpty(lifecycle?["finalizedUtc"]?.ToString(Formatting.None)?.Trim('"'));
        if (finalizedUtc != null) AppendKeyValueRow(sb, "Finalized UTC", "`" + EscapeCell(finalizedUtc) + "`");

        int? cycleCount = summary["observed"]?["sequenceCycleCount"]?.Type == JTokenType.Integer
            ? (int?)summary["observed"]["sequenceCycleCount"] : null;
        if (cycleCount.HasValue)
            AppendKeyValueRow(sb, "Observed Sequence Cycles", cycleCount.Value.ToString(CultureInfo.InvariantCulture));

        JObject poseRows = summary["poseRows"] as JObject;
        if (poseRows != null)
        {
            long stored = (long?)poseRows["stored"] ?? 0;
            long playable = (long?)poseRows["playable"] ?? 0;
            long rejected = (long?)poseRows["rejected"] ?? 0;
            long setupExcl = (long?)poseRows["excluded"]?["setupReplay"] ?? 0;
            long handoffExcl = (long?)poseRows["excluded"]?["handoffIdle"] ?? 0;
            AppendKeyValueRow(sb, "Animal Pose Rows",
                string.Format(CultureInfo.InvariantCulture,
                    "Playable: **{0}** | Stored: {1} | Excluded (setup/replay: {2}, handoff/idle: {3}) | Rejected: {4}",
                    playable, stored, setupExcl, handoffExcl, rejected));
        }

        if (systemConfig != null && (systemConfig["targetFrameRate"] != null || systemConfig["vSyncCount"] != null))
        {
            string fps = systemConfig["targetFrameRate"]?.ToString() ?? "default";
            string vsync = systemConfig["vSyncCount"]?.ToString() ?? "default";
            AppendKeyValueRow(sb, "Configured Frame Pacing", $"`targetFrameRate={EscapeCell(fps)}`, `vSyncCount={EscapeCell(vsync)}`");
        }

        if (reproducibility != null)
        {
            string mode = NonEmpty((string)reproducibility["mode"]) ?? "unknown";
            string resolvedSeed = reproducibility["resolvedSeed"]?.ToString() ?? "n/a";
            string configuredSeed = reproducibility["configuredSeed"]?.ToString() ?? "n/a";
            string algorithm = NonEmpty((string)reproducibility["algorithm"]) ?? "fnv1a-keyed-v1";
            AppendKeyValueRow(sb, "Random Seed & Stream Policy",
                $"Mode `{EscapeCell(mode)}`, resolved seed `{EscapeCell(resolvedSeed)}` (configured `{EscapeCell(configuredSeed)}`, `{EscapeCell(algorithm)}`)");
        }

        JObject player = lifecycle?["player"] as JObject;
        if (player != null)
        {
            string appVer = NonEmpty((string)player["applicationVersion"]) ?? "unknown";
            string unityVer = NonEmpty((string)player["unityVersion"]) ?? "unknown";
            string rev = NonEmpty((string)player["sourceRevision"]);
            string guid = NonEmpty((string)player["buildGuid"]);
            string dirty = (bool?)player["sourceTreeDirty"] == true ? " (dirty working tree)" : "";
            string buildInfo = $"MATREX `{EscapeCell(appVer)}` on Unity `{EscapeCell(unityVer)}`"
                + (rev != null ? $", commit `{EscapeCell(ShortHash(rev))}`{dirty}" : "")
                + (guid != null ? $", build `{EscapeCell(guid)}`" : "");
            AppendKeyValueRow(sb, "Acquisition Player", buildInfo);
        }

        string lifecycleError = NonEmpty((string)lifecycle?["error"]);
        if (lifecycleError != null)
            AppendKeyValueRow(sb, "Finalization Error", EscapeCell(lifecycleError));

        sb.AppendLine();

        string[] warnings = ReadStringArray(summary["warnings"] as JArray)
            .Where(w => !w.StartsWith("Durations are spans of local wall-clock timestamps", StringComparison.Ordinal))
            .ToArray();
        if (warnings.Length > 0)
        {
            sb.AppendLine("### Run Diagnostics & Warnings");
            sb.AppendLine();
            foreach (string warning in warnings)
                sb.Append("- ").AppendLine(EscapeInline(warning));
            sb.AppendLine();
        }
    }

    private static void AppendRigHardwareSection(
        StringBuilder sb,
        JObject summary,
        JObject systemConfig,
        JObject animalMetadata,
        JObject companionProvenance,
        JObject mediaManifest)
    {
        sb.AppendLine("## 2. Rig, Animal & Hardware Metadata");
        sb.AppendLine();

        var rigsById = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JObject rig in (systemConfig?["configs"] as JArray ?? new JArray()).OfType<JObject>())
        {
            string id = NonEmpty((string)rig["vrId"]);
            if (id != null) rigsById[id] = rig;
        }

        var animalsByRig = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
        JArray configuredAnimals = summary["metadata"]?["configuredAnimals"] as JArray
            ?? (animalMetadata?.Property("Animals") != null ? animalMetadata["Animals"] as JArray : animalMetadata?["Flies"] as JArray)
            ?? new JArray();
        foreach (JObject animal in configuredAnimals.OfType<JObject>())
        {
            string id = NonEmpty((string)animal["VR"]);
            if (id != null && !animalsByRig.ContainsKey(id)) animalsByRig[id] = animal;
        }

        var companionsByRig = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
        foreach (JObject tracker in (companionProvenance?["trackers"] as JArray ?? new JArray()).OfType<JObject>())
        {
            string id = NonEmpty((string)tracker["vrId"]);
            if (id != null) companionsByRig[id] = tracker;
        }

        var clipsByRig = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (JObject clip in (mediaManifest?["clips"] as JArray ?? mediaManifest?["sources"] as JArray ?? new JArray()).OfType<JObject>())
        {
            string id = NonEmpty((string)clip["vrId"]) ?? NonEmpty((string)clip["rigId"]);
            if (id == null) continue;
            clipsByRig.TryGetValue(id, out int count);
            clipsByRig[id] = count + 1;
        }

        var allRigIds = rigsById.Keys
            .Concat(animalsByRig.Keys)
            .Concat(ReadStringArray(summary["observed"]?["rigIds"] as JArray))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(ParseRigOrder)
            .ThenBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (allRigIds.Count == 0)
        {
            sb.AppendLine("No configured or recorded `VR1`–`VR16` rigs were found in this folder.");
            sb.AppendLine();
            return;
        }

        HashSet<string> observedRigs = new HashSet<string>(
            ReadStringArray(summary["observed"]?["rigIds"] as JArray), StringComparer.OrdinalIgnoreCase);

        sb.AppendLine("| Rig | Observed | Animal ID | Species | Tracker Backend | ZMQ Endpoint | Sphere Ø (cm) | Display | Manual Controls | Companion / Video |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");

        foreach (string rigId in allRigIds)
        {
            rigsById.TryGetValue(rigId, out JObject rig);
            animalsByRig.TryGetValue(rigId, out JObject animal);
            companionsByRig.TryGetValue(rigId, out JObject companion);

            string observed = observedRigs.Contains(rigId) ? "yes" : "no";
            string animalId = NonEmpty((string)(animal?.Property("AnimalID") != null ? animal["AnimalID"] : animal?["FlyID"])) ?? "—";
            string species = NonEmpty((string)animal?["SpeciesName"]) ?? NonEmpty((string)rig?["speciesName"]) ?? "—";
            string backend = FormatBackend(rig?["closedLoopMode"]?.ToString() ?? (string)companion?["configuredBackend"]);
            string address = NonEmpty((string)rig?["zmqAddress"]) ?? NonEmpty((string)companion?["configuredAddress"]);
            string port = rig?["zmqPort"]?.ToString() ?? companion?["configuredPort"]?.ToString();
            string endpoint = address != null && port != null ? $"`tcp://{EscapeCell(address)}:{EscapeCell(port)}`" : "—";
            string sphere = rig?["sphereDiameter"] != null
                ? FormatDouble(rig["sphereDiameter"], "0.###")
                : (IsWalkingBackend(rig?["closedLoopMode"]?.ToString()) ? "1" : "n/a");
            string display = rig?["targetDisplay"] != null ? rig["targetDisplay"].ToString() : "—";
            bool manualEnabled = (bool?)rig?["manualControls"]?["enabled"] != false;
            string manual = rig == null ? "—" : (manualEnabled ? "enabled" : "disabled");

            var companionParts = new List<string>();
            if (companion != null)
            {
                bool verified = (bool?)companion["identityVerified"] == true;
                companionParts.Add(verified ? "owned process verified" : "external/unverified");
                if ((bool?)companion["snapshotAvailable"] == true)
                    companionParts.Add("calibration archived");
            }
            if (clipsByRig.TryGetValue(rigId, out int clipCount) && clipCount > 0)
                companionParts.Add(clipCount + " media entry");
            string companionCell = companionParts.Count > 0 ? EscapeCell(string.Join(", ", companionParts)) : "—";

            sb.Append("| `").Append(EscapeCell(rigId)).Append("` | ")
              .Append(observed).Append(" | ")
              .Append(EscapeCell(animalId)).Append(" | ")
              .Append(EscapeCell(species)).Append(" | ")
              .Append(EscapeCell(backend)).Append(" | ")
              .Append(endpoint).Append(" | ")
              .Append(EscapeCell(sphere)).Append(" | ")
              .Append(EscapeCell(display)).Append(" | ")
              .Append(EscapeCell(manual)).Append(" | ")
              .Append(companionCell).AppendLine(" |");
        }
        sb.AppendLine();
    }

    private static void AppendCoordinateAndUnitsSection(
        StringBuilder sb,
        JObject systemConfig,
        JObject sequenceConfig,
        List<JObject> presentations)
    {
        sb.AppendLine("## 3. Coordinate Frames & Physical Units");
        sb.AppendLine();
        sb.AppendLine("- **Virtual World Coordinate Frame (Unity Left-Handed)**:");
        sb.AppendLine("  - `+X`: Right / East; `+Y`: Up (vertical); `+Z`: Forward / North.");
        sb.AppendLine("  - `GameObjectPosX`, `GameObjectPosY`, `GameObjectPosZ`: Virtual rig world position in scene world units (see scene scale table below).");
        sb.AppendLine("  - `GameObjectRotX`, `GameObjectRotY`, `GameObjectRotZ`: Virtual rig Euler angles `(pitch, yaw, roll)` in **degrees** `[0, 360)`. Yaw `0°` faces `+Z` (North); `+90°` faces `+X` (East). Treat `0°/360°` wraps and trial start pose resets as discontinuities.");

        var sceneScales = ResolveSceneScales(sequenceConfig, presentations);
        if (sceneScales.Count > 0)
        {
            sb.AppendLine("- **Resolved Scene World-Unit Scales**:");
            foreach (var item in sceneScales)
                sb.Append("  - `").Append(EscapeInline(item.Key)).Append("`: ").AppendLine(item.Value);
        }
        else
        {
            sb.AppendLine("- **Scene World-Unit Scale**: Standard walking/choice/swarm/optomotor arenas use `1 world unit = 1 cm` (`worldUnitsPerMetre = 100`, matching `sphereDiameter` in cm); metric migration/rugosity terrains use `1 world unit = 1 m` (`centimetersPerUnit = 100`) unless overridden in the archived presentation config.");
        }

        sb.AppendLine("- **Tracker Sensor Conventions & Wire Units**:");
        sb.AppendLine("  - **HejjéTrac / FicTrac (`WalkingDelta`)**: Native 25-column `FT` streams provide integrated ball rotation `(forward, east, heading)` in **sphere radians**. World translation per frame is `Δball_rad * (sphereDiameter / 2 cm) * positionGain`; yaw delta is `Δheading_deg * orientationGain`. Legacy walking JSON poses carry Euler angles in degrees.");
        sb.AppendLine("  - **Rekkefly / Kinefly (`YawRate` / `RawYawDelta`)**: `wireYaw` and `SensRot*Rad` record raw upstream values in **radians** (e.g. wingbeat-amplitude difference `L - R`). In `YawRate` mode, angular velocity is `yawGain * (wireYaw - yawDCOffsetRadians)` rad/s (`yawOutputDegPerSecond` deg/s), integrated over `dt`. `SensRotX/Y/Z` store wrapped `[0, 360)` degree projections for display.");
        sb.AppendLine("  - **Tirbala (`ForceTorque`)**: `SensPosX` and `wireYaw` drive translational velocity (`forceGain * sphereRadius` world units/s) and yaw angular velocity (`torqueGain` deg/s).");
        sb.AppendLine("- **Clocks & Synchronization**:");
        sb.AppendLine("  - `Current Time` / `poseWallTicks`: Workstation local wall-clock time (`yyyy-MM-dd HH:mm:ss.fffffff` and 100 ns `.NET` ticks).");
        sb.AppendLine("  - `monotonicTime` / `unityFrame`: Monotonic runtime seconds and Unity rendered frame index—use these for within-session Δt integration and exact frame joins against `world_state.jsonl` and `.matpop` streams.");
        sb.AppendLine();
    }

    private static Dictionary<string, string> ResolveSceneScales(JObject sequenceConfig, List<JObject> presentations)
    {
        var scales = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (JObject entry in presentations)
        {
            string scene = NonEmpty((string)entry["scene"]);
            if (scene == null || scales.ContainsKey(scene)) continue;
            JObject cfg = entry["config"] as JObject;
            double? wupm = (double?)cfg?["worldUnitsPerMetre"]
                ?? (entry["populationVisuals"] as JArray)?.OfType<JObject>()
                    .Select(v => (double?)v["worldUnitsPerMetre"]).FirstOrDefault(v => v.HasValue);
            double? cmPerUnit = (double?)cfg?["terrain"]?["centimetersPerUnit"] ?? (double?)cfg?["centimetersPerUnit"];
            if (cmPerUnit.HasValue && cmPerUnit.Value > 0)
            {
                scales[scene] = Math.Abs(cmPerUnit.Value - 100.0) < 1e-6
                    ? "1 world unit = 1 m (`centimetersPerUnit = 100`)"
                    : string.Format(CultureInfo.InvariantCulture, "1 world unit = {0:G6} cm (`centimetersPerUnit`)", cmPerUnit.Value);
            }
            else if (wupm.HasValue && wupm.Value > 0)
            {
                double cm = 100.0 / wupm.Value;
                scales[scene] = Math.Abs(cm - 1.0) < 1e-6
                    ? "1 world unit = 1 cm (`worldUnitsPerMetre = 100`)"
                    : Math.Abs(cm - 100.0) < 1e-6
                        ? "1 world unit = 1 m (`worldUnitsPerMetre = 1`)"
                        : string.Format(CultureInfo.InvariantCulture, "1 world unit = {0:G6} cm (`worldUnitsPerMetre = {1:G6}`)", cm, wupm.Value);
            }
            else
            {
                scales[scene] = DefaultScaleForSceneName(scene);
            }
        }

        if (scales.Count == 0)
        {
            foreach (JObject step in (sequenceConfig?["sequences"] as JArray ?? new JArray()).OfType<JObject>())
            {
                string scene = NonEmpty((string)step["sceneName"]);
                if (scene != null && !scales.ContainsKey(scene))
                    scales[scene] = DefaultScaleForSceneName(scene);
            }
        }
        return scales;
    }

    private static string DefaultScaleForSceneName(string scene)
    {
        if (scene.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
            scene.IndexOf("Rugosity", StringComparison.OrdinalIgnoreCase) >= 0 ||
            scene.IndexOf("NightSky", StringComparison.OrdinalIgnoreCase) >= 0 ||
            scene.IndexOf("Bogong", StringComparison.OrdinalIgnoreCase) >= 0)
            return "1 world unit = 1 m (metric terrain/sky scene convention unless overridden by experiment JSON)";
        return "1 world unit = 1 cm (100 world units = 1 m arena convention)";
    }

    private static void AppendScheduleSection(
        StringBuilder sb,
        JObject sequenceConfig,
        List<JObject> presentations,
        List<JObject> phaseEvents,
        List<JObject> headingEvents)
    {
        sb.AppendLine("## 4. Stimulus & Phase Schedule");
        sb.AppendLine();

        if (presentations.Count > 0)
        {
            sb.AppendLine("### Executed Presentations (`presentations.jsonl`)");
            sb.AppendLine();
            sb.AppendLine("Join `Presentation ID` directly to the `presentationId` column in animal pose CSVs and `world_state.jsonl`.");
            sb.AppendLine();
            sb.AppendLine("| # | Presentation ID | Trial | Exec Step | Authored Row | Scene | Initial Phase | First Frame | Stimulus & Configuration Summary |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");

            int shown = Math.Min(presentations.Count, MaxScheduleRows);
            for (int i = 0; i < shown; i++)
            {
                JObject p = presentations[i];
                string id = NonEmpty((string)p["id"]) ?? "—";
                string trial = p["trial"]?.ToString() ?? "0";
                string execStep = p["executionStep"]?.ToString() ?? "—";
                string authoredRow = p["authoredRow"]?.ToString() ?? "—";
                string scene = NonEmpty((string)p["scene"]) ?? "—";
                string phase = NonEmpty((string)p["phase"]) ?? "stimulus";
                string frame = p["firstUnityFrame"]?.ToString() ?? "—";
                string details = SummarizePresentationStimulus(p);

                sb.Append("| ").Append((i + 1).ToString(CultureInfo.InvariantCulture))
                  .Append(" | `").Append(EscapeCell(id)).Append("` | ")
                  .Append(EscapeCell(trial)).Append(" | ")
                  .Append(EscapeCell(execStep)).Append(" | ")
                  .Append(EscapeCell(authoredRow)).Append(" | `")
                  .Append(EscapeCell(scene)).Append("` | `")
                  .Append(EscapeCell(phase)).Append("` | ")
                  .Append(EscapeCell(frame)).Append(" | ")
                  .Append(EscapeCell(details)).AppendLine(" |");
            }
            if (presentations.Count > shown)
                sb.AppendLine($"| … | *({presentations.Count - shown} additional presentations in `presentations.jsonl`)* | | | | | | | |");
            sb.AppendLine();
        }
        else if (sequenceConfig?["sequences"] is JArray planned && planned.Count > 0)
        {
            sb.AppendLine("### Planned Sequence Schedule (`sequenceConfig.json`)");
            sb.AppendLine();
            sb.AppendLine("| Row | Title | Scene | Duration (s) | Gain | Reload Scene | Parameters |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
            int row = 0;
            foreach (JObject step in planned.OfType<JObject>().Take(MaxScheduleRows))
            {
                string title = NonEmpty((string)step["title"]) ?? "—";
                string scene = NonEmpty((string)step["sceneName"]) ?? "—";
                string duration = step["duration"] != null ? FormatDouble(step["duration"], "0.###") : "—";
                string gain = step["gain"] != null ? FormatDouble(step["gain"], "0.###") : "1";
                string reload = (bool?)step["reloadScene"] == false ? "false" : "true";
                string paramSummary = SummarizeParameters(step["parameters"] as JObject);
                sb.Append("| ").Append(row.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                  .Append(EscapeCell(title)).Append(" | `")
                  .Append(EscapeCell(scene)).Append("` | ")
                  .Append(EscapeCell(duration)).Append(" | ")
                  .Append(EscapeCell(gain)).Append(" | ")
                  .Append(reload).Append(" | ")
                  .Append(EscapeCell(paramSummary)).AppendLine(" |");
                row++;
            }
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("No `presentations.jsonl` or `sequenceConfig.json` steps were recorded in this folder.");
            sb.AppendLine();
        }

        if (phaseEvents.Count > 0)
        {
            sb.AppendLine("### Recorded Phase Transitions (`experiment_phases.jsonl`)");
            sb.AppendLine();
            sb.AppendLine("| # | Event | Phase | Kind | Scene | Trial / Step | Unity Frame | Details |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            int shown = Math.Min(phaseEvents.Count, MaxScheduleRows);
            for (int i = 0; i < shown; i++)
            {
                JObject ev = phaseEvents[i];
                string eventName = NonEmpty((string)ev["event"]) ?? NonEmpty((string)ev["status"]) ?? "transition";
                string phaseId = NonEmpty((string)ev["phaseId"]) ?? NonEmpty((string)ev["phase"]) ?? NonEmpty((string)ev["id"]) ?? "—";
                string kind = NonEmpty((string)ev["kind"]) ?? "—";
                string scene = NonEmpty((string)ev["scene"]) ?? "—";
                string trialStep = $"{ev["trial"]?.ToString() ?? "0"} / {ev["step"]?.ToString() ?? ev["executionStep"]?.ToString() ?? "0"}";
                string uFrame = ev["unityFrame"]?.ToString() ?? "—";
                string detail = NonEmpty((string)ev["reason"]) ?? NonEmpty((string)ev["error"])
                    ?? (ev["durationSeconds"] != null ? FormatDouble(ev["durationSeconds"], "0.###") + " s" : "—");
                sb.Append("| ").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(" | `")
                  .Append(EscapeCell(eventName)).Append("` | `")
                  .Append(EscapeCell(phaseId)).Append("` | ")
                  .Append(EscapeCell(kind)).Append(" | `")
                  .Append(EscapeCell(scene)).Append("` | ")
                  .Append(EscapeCell(trialStep)).Append(" | ")
                  .Append(EscapeCell(uFrame)).Append(" | ")
                  .Append(EscapeCell(detail)).AppendLine(" |");
            }
            if (phaseEvents.Count > shown)
                sb.AppendLine($"| … | *({phaseEvents.Count - shown} additional phase events in `experiment_phases.jsonl`)* | | | | | | |");
            sb.AppendLine();
        }

        if (headingEvents.Count > 0)
        {
            sb.AppendLine($"- **Heading Reference Measurements**: {headingEvents.Count.ToString(CultureInfo.InvariantCulture)} entry/entries archived in `heading_reference.jsonl` (circular mean heading, resultant vector length `R`, sample count, and assessment status per rig).");
            sb.AppendLine();
        }
    }

    private static string SummarizePresentationStimulus(JObject presentation)
    {
        var parts = new List<string>();
        JObject parameters = presentation["parameters"] as JObject;
        JObject config = presentation["config"] as JObject;

        string cfgFile = NonEmpty((string)parameters?["configFile"]) ?? NonEmpty((string)parameters?["design"]);
        if (cfgFile != null) parts.Add("config=`" + cfgFile + "`");
        if (parameters?["gain"] != null) parts.Add("gain=" + FormatDouble(parameters["gain"], "0.###"));

        if (config != null)
        {
            if (config["stimuli"] is JArray optoStimuli && optoStimuli.Count > 0)
            {
                JObject firstStim = optoStimuli.OfType<JObject>().FirstOrDefault();
                if (optoStimuli.Count == 1 && firstStim != null)
                {
                    string wf = NonEmpty((string)firstStim["waveform"]) ?? "Auto";
                    string axis = NonEmpty((string)firstStim["rotationAxis"]) ?? NonEmpty((string)firstStim["axis"]) ?? "Yaw";
                    parts.Add($"optomotor {wf} ({axis}, freq={FormatDouble(firstStim["frequency"], "0.###")}, speed={FormatDouble(firstStim["speed"], "0.###")}°/s, c={FormatDouble(firstStim["contrast"], "0.###")})");
                }
                else
                {
                    string waveforms = string.Join("/", optoStimuli.OfType<JObject>().Select(s => NonEmpty((string)s["waveform"]) ?? "Auto").Distinct());
                    string axes = string.Join("/", optoStimuli.OfType<JObject>().Select(s => NonEmpty((string)s["rotationAxis"]) ?? NonEmpty((string)s["axis"]) ?? "Yaw").Distinct());
                    parts.Add($"{optoStimuli.Count} optomotor stimuli ({waveforms}; axes={axes})");
                }
            }
            else if (config["spatialFrequency"] != null || config["temporalFrequency"] != null)
            {
                parts.Add($"grating sf={FormatDouble(config["spatialFrequency"], "0.###")}, tf={FormatDouble(config["temporalFrequency"], "0.###")}, c={FormatDouble(config["contrast"], "0.###")}");
            }
            if (config["objects"] is JArray objects && objects.Count > 0)
            {
                parts.Add($"{objects.Count} scene object(s)");
            }
            if (config["steps"] is JArray dynSteps && dynSteps.Count > 0)
            {
                parts.Add($"{dynSteps.Count} dynamic sub-step(s)");
            }
            if (config["numberOfLocusts"] != null)
            {
                parts.Add($"swarm n={InvariantToken(config["numberOfLocusts"])}, speed={FormatDouble(config["locustSpeed"], "0.###")}");
            }
            if (config["numberOfInstances"] != null)
            {
                parts.Add($"band n={InvariantToken(config["numberOfInstances"])}, speed={FormatDouble(config["speed"], "0.###")}");
            }
            string topSkyboxPath = NonEmpty((string)config["skyboxPath"]);
            JObject sky = config["nightSky"] as JObject ?? config["sky"] as JObject;
            bool nightSkyEnabled = sky != null && (sky["enabled"]?.Type == JTokenType.Boolean
                ? (bool)sky["enabled"]
                : (sky["skyboxPath"] != null || sky["mode"] != null || sky["latitude"] != null || sky["utc"] != null || sky["rotationDegrees"] != null));
            if (topSkyboxPath != null)
            {
                string skyDesc = topSkyboxPath;
                JToken rotToken = config["panoramaRotationDegrees"] ?? sky?["rotationDegrees"];
                if (rotToken != null && rotToken.Type != JTokenType.Null)
                    skyDesc += $", rot={FormatDouble(rotToken, "0.##")}°";
                parts.Add("sky=" + skyDesc);
            }
            else if (nightSkyEnabled)
            {
                string skyDesc = NonEmpty((string)sky["skyboxPath"]) ?? NonEmpty((string)sky["mode"]) ?? "ephemeris";
                JToken rotToken = sky["rotationDegrees"] ?? config["panoramaRotationDegrees"];
                if (rotToken != null && rotToken.Type != JTokenType.Null)
                    skyDesc += $", rot={FormatDouble(rotToken, "0.##")}°";
                parts.Add("sky=" + skyDesc);
            }
            else if (config["uniformSkyColor"] is JObject)
            {
                parts.Add("sky=uniformColor");
            }
            JObject terrain = config["terrain"] as JObject ?? config["rugosity"] as JObject;
            if (terrain != null && (terrain["wavelength"] != null || terrain["amplitude"] != null))
            {
                parts.Add($"terrain λ={FormatDouble(terrain["wavelength"], "0.###")}, A={FormatDouble(terrain["amplitude"], "0.###")}");
            }
        }

        if (presentation["populationVisuals"] is JArray visuals && visuals.Count > 0 && parts.All(p => !p.StartsWith("swarm", StringComparison.Ordinal)))
        {
            string families = string.Join("+", visuals.OfType<JObject>().Select(v => (string)v["kind"] ?? (string)v["family"]).Where(s => !string.IsNullOrEmpty(s)).Distinct());
            if (!string.IsNullOrEmpty(families)) parts.Add("populations=" + families);
        }

        return parts.Count > 0 ? string.Join("; ", parts) : "static scene";
    }

    private static string SummarizeParameters(JObject parameters)
    {
        if (parameters == null || !parameters.HasValues) return "—";
        var parts = new List<string>();
        foreach (var prop in parameters.Properties().Take(5))
        {
            string val = prop.Value.Type == JTokenType.Object || prop.Value.Type == JTokenType.Array
                ? prop.Value.ToString(Formatting.None)
                : prop.Value.ToString();
            if (val.Length > 40) val = val.Substring(0, 37) + "...";
            parts.Add($"{prop.Name}={val}");
        }
        return string.Join(", ", parts);
    }

    private static void AppendFileInventorySection(StringBuilder sb, string directory, JObject summary, JObject mediaManifest)
    {
        sb.AppendLine("## 5. Exported File Inventory & Checksums");
        sb.AppendLine();

        JArray files = summary["files"] as JArray ?? new JArray();
        if (files.Count > 0)
        {
            sb.AppendLine("### Primary Data Streams (`CSV` & `.matpop`)");
            sb.AppendLine();
            sb.AppendLine("| File | Role | Rigs | Stored Rows / Frames | Playable Rows | Span (s) | Size (bytes) | SHA-256 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");

            foreach (JObject item in files.OfType<JObject>())
            {
                string rel = NonEmpty((string)item["relativePath"]) ?? "—";
                string role = NonEmpty((string)item["role"]) ?? "unknown";
                string[] rigs = ReadStringArray(item["rigIds"] as JArray);
                string rigText = rigs.Length > 0 ? string.Join(", ", rigs) : "—";
                string storedRows = item["storedRows"] != null && item["storedRows"].Type != JTokenType.Null
                    ? item["storedRows"].ToString() : "—";
                string storedFrames = item["storedFrames"] != null && item["storedFrames"].Type != JTokenType.Null
                    ? $" ({item["storedFrames"]} frames)" : "";
                string playable = role == "animal-pose" ? (item["playableRows"]?.ToString() ?? "0") : "n/a";
                string span = item["wallClockSpanSeconds"] != null && item["wallClockSpanSeconds"].Type != JTokenType.Null
                    ? FormatDouble(item["wallClockSpanSeconds"], "0.###") : "—";
                string bytes = item["bytes"]?.ToString() ?? "0";
                string sha = NonEmpty((string)item["sha256"]) ?? "unhashed";

                sb.Append("| `").Append(EscapeCell(rel)).Append("` | `")
                  .Append(EscapeCell(role)).Append("` | ")
                  .Append(EscapeCell(rigText)).Append(" | ")
                  .Append(EscapeCell(storedRows + storedFrames)).Append(" | ")
                  .Append(EscapeCell(playable)).Append(" | ")
                  .Append(EscapeCell(span)).Append(" | ")
                  .Append(EscapeCell(bytes)).Append(" | `")
                  .Append(EscapeCell(sha)).AppendLine("` |");
            }
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("No top-level `CSV` or `.matpop` data streams were recorded in this folder.");
            sb.AppendLine();
        }

        sb.AppendLine("### Supporting Manifests, Journals & Snapshots");
        sb.AppendLine();
        var supporting = new (string Name, string Purpose)[]
        {
            ("recording_manifest.json", "Finalization seal, lifecycle outcome, pose-row audit, and file SHA-256 inventory"),
            ("config_manifest.json", "Content-addressed index of every archived system, sequence, stimulus, GLB, and calibration file under `Configs/`"),
            ("presentations.jsonl", "SHA-256-verified controller inputs, RNG checkpoints, and initial rig poses per stimulus presentation"),
            ("world_state.jsonl", "Per-rendered-frame replay checkpoints for dynamic targets, shaders, and camera culling"),
            ("experiment_phases.jsonl", "Chronological phase enter/exit/fail edges (`pre`, `heading`, `stimulus`, `post`, `iti`)"),
            ("heading_reference.jsonl", "Per-rig circular heading reference windows and behavioral gate results"),
            ("rugosity_states.jsonl", "Generated procedural heightfield parameters and world scales"),
            ("reproducibility.json", "Configured and resolved master seed and keyed FNV-1a stream derivation policy"),
            ("random_streams.jsonl", "Audit trail of individual component RNG stream seeds and occurrence counters"),
            ("companion_provenance.json", "Owned native tracker executable hashes, ZMQ ports, and startup calibration snapshots"),
            ("media_manifest.json", "Archived tracker camera video clips and frame-synchronization indices"),
            ("runtime_trace.log", "Timestamped Unity runtime log messages captured during the session")
        };

        bool anySupporting = false;
        foreach (var (name, purpose) in supporting)
        {
            var info = new FileInfo(Path.Combine(directory, name));
            if (!info.Exists && name != "recording_manifest.json") continue;
            anySupporting = true;
            // recording_manifest.json is sealed immediately after README.md is written; never report its pre-seal placeholder byte size.
            string sizeNote = name == "recording_manifest.json" || !info.Exists
                ? " (sealed alongside this README)"
                : $" ({info.Length.ToString(CultureInfo.InvariantCulture)} bytes)";
            sb.Append("- `").Append(name).Append("`").Append(sizeNote).Append(": ").AppendLine(purpose);
        }
        if (Directory.Exists(Path.Combine(directory, "Configs")))
            sb.AppendLine("- `Configs/Files/` & `Configs/Snapshots/`: Exact immutable copies of experiment JSONs, 3D models, and calibration files consumed by this run.");
        if (Directory.Exists(Path.Combine(directory, "Skyboxes")))
            sb.AppendLine("- `Skyboxes/`: Rendered celestial/panoramic sky textures (`<skyboxId>.png` + `<skyboxId>.json`) presented during the session.");
        if (mediaManifest != null && Directory.Exists(Path.Combine(directory, "media")))
            sb.AppendLine("- `media/`: Collected tracker camera recordings and `.index.jsonl` frame-alignment tables.");
        if (anySupporting) sb.AppendLine();
    }

    private static void AppendColumnDictionarySection(StringBuilder sb, string directory, JObject summary)
    {
        sb.AppendLine("## 6. Data Column Dictionary");
        sb.AppendLine();

        var schemas = new List<(string Label, string Role, List<string> Files, string[] Columns)>();
        var schemaIndexByKey = new Dictionary<string, int>(StringComparer.Ordinal);

        JArray files = summary["files"] as JArray ?? new JArray();
        foreach (JObject item in files.OfType<JObject>())
        {
            string rel = NonEmpty((string)item["relativePath"]);
            if (rel == null) continue;
            string fullPath = Path.Combine(directory, rel);
            if (!File.Exists(fullPath)) continue;
            string role = NonEmpty((string)item["role"]) ?? "data";

            try
            {
                string[] columns = null;
                string schemaRole = role;
                if (PopulationRecording.IsFile(fullPath))
                {
                    using (var reader = new PopulationRecording.Reader(fullPath, loadIdentities: false))
                    {
                        schemaRole = "matpop-" + reader.Layout.ToString().ToLowerInvariant();
                        columns = string.IsNullOrWhiteSpace(reader.Header)
                            ? DefaultMatpopColumns(reader.Layout)
                            : ReplaySessionArchive.Csv(reader.Header.TrimStart('\ufeff'));
                    }
                }
                else
                {
                    using (var reader = ReplaySessionArchive.OpenCsv(fullPath))
                    {
                        string headerLine = ReplaySessionArchive.ReadCsvRecord(reader);
                        if (!string.IsNullOrWhiteSpace(headerLine))
                            columns = ReplaySessionArchive.Csv(headerLine.TrimStart('\ufeff'));
                    }
                }

                if (columns == null || columns.Length == 0) continue;
                string[] normalizedCols = NormalizeHeaderColumns(columns);
                string key = schemaRole + "|" + string.Join("\u001f", normalizedCols);
                if (!schemaIndexByKey.TryGetValue(key, out int idx))
                {
                    idx = schemas.Count;
                    schemaIndexByKey[key] = idx;
                    schemas.Add((FormatSchemaHeading(schemaRole), schemaRole, new List<string>(), normalizedCols));
                }
                schemas[idx].Files.Add(rel);
            }
            catch
            {
                // Unreadable or empty files are already reported in Section 5 / warnings.
            }
        }

        if (schemas.Count == 0)
        {
            sb.AppendLine("No tabular `CSV` or `.matpop` headers were present to document.");
            sb.AppendLine();
            return;
        }

        foreach (var schema in schemas)
        {
            sb.Append("### ").AppendLine(schema.Label);
            sb.AppendLine();
            sb.Append("Applies to: ")
              .AppendLine(string.Join(", ", schema.Files.Select(f => "`" + EscapeInline(f) + "`")));
            sb.AppendLine();
            sb.AppendLine("| Column | Units | Coordinate Frame / Domain | Description |");
            sb.AppendLine("| --- | --- | --- | --- |");
            foreach (string col in schema.Columns)
            {
                var meta = DescribeColumn(col, schema.Role);
                sb.Append("| `").Append(EscapeCell(col)).Append("` | ")
                  .Append(EscapeCell(meta.Units)).Append(" | ")
                  .Append(EscapeCell(meta.Domain)).Append(" | ")
                  .Append(EscapeCell(meta.Description)).AppendLine(" |");
            }
            sb.AppendLine();
        }
    }

    private static string[] DefaultMatpopColumns(AsyncSwarmWriter.RowLayout layout)
    {
        return new[] {
            "Timestamp", "Name", "Layer", "X", "Y", "Z",
            "RotationX", "RotationY", "RotationZ", "ScaleX", "ScaleY", "ScaleZ",
            "AnimationState", "Speed", "VisibilityPhase", "Visible", "UnityFrame",
            "skyboxId", "skyboxSampleUtc", "experimentPhase"
        };
    }

    private static string[] NormalizeHeaderColumns(string[] raw)
    {
        var list = new List<string>(raw.Length);
        bool addedEmbedded = false;
        foreach (string col in raw)
        {
            if (string.IsNullOrEmpty(col)) continue;
            if (col.Contains(":") && !col.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                if (!addedEmbedded)
                {
                    list.Add("<HeaderKey:Value>");
                    addedEmbedded = true;
                }
                continue;
            }
            list.Add(col);
        }
        return list.ToArray();
    }

    private static string FormatSchemaHeading(string role)
    {
        switch (role)
        {
            case "animal-pose": return "Animal Pose & Closed-Loop Telemetry CSV";
            case "matpop-swarm": return "Binary Simulated Swarm Population Stream (`.matpop`, `Swarm` layout)";
            case "matpop-band": return "Binary Band Population Stream (`.matpop`, `Band` layout)";
            case "matpop-kannadi": return "Binary Kannadi Peer/Avatar Stream (`.matpop`, `Kannadi` layout)";
            case "agent-population": return "Agent Population CSV Stream";
            default: return "Scene / Stimulus Auxiliary CSV (`" + EscapeInline(role) + "`)";
        }
    }

    private static (string Units, string Domain, string Description) DescribeColumn(string column, string role)
    {
        switch (column)
        {
            case "Current Time": return ("ISO-like local time", "Workstation local clock", "Frame timestamp (`yyyy-MM-dd HH:mm:ss.fffffff`) captured at LateUpdate pose sampling.");
            case "poseWallTicks": return ("100 ns ticks", ".NET DateTime.Ticks (local)", "Exact integer wall-clock ticks corresponding to `Current Time`.");
            case "monotonicTime": return ("s", "Unity monotonic clock", "High-precision monotonic elapsed seconds within the player process; preferred for Δt calculations.");
            case "unityFrame":
            case "UnityFrame": return ("frame index", "Unity render loop", "Rendered Unity `Time.frameCount` used to join pose rows with `world_state.jsonl` and `.matpop` frames.");
            case "VR": return ("identifier", "`VR1`–`VR16` / object", "Rig or logged GameObject name.");
            case "Scene": return ("scene name", "Unity active scene", "Loaded Unity scene active when the row was sampled.");
            case "CurrentSequenceScene": return ("scene name", "Resolved sequence target", "Resolved runtime scene expected for the active sequence step.");
            case "sourceSequenceScene": return ("scene name", "Authored sequence JSON", "Original `sceneName` string authored in `sequenceConfig.json` before alias resolution.");
            case "ConfigFile": return ("relative path", "Archived `Configs/`", "Per-step stimulus `configFile` or `design` JSON reference.");
            case "CurrentTrial": return ("0-based index", "Outer sequence cycle", "Outer repetition / cycle counter across the full sequence.");
            case "CurrentStep": return ("0-based index", "Execution order", "Step index in the run's actual execution order (after optional randomization).");
            case "stepIndex": return ("0-based index / -1", "Inner controller step", "Sub-step index inside multi-step scene controllers (`-1` when unused).");
            case "stepName": return ("label", "Inner controller step", "Human-readable name of the active inner sub-step when provided.");
            case "loopIndex": return ("0-based index", "Inner controller loop", "Loop repetition index within a dynamic sub-sequence.");
            case "cumulativeStep": return ("count", "Session-wide sub-step", "Monotonically increasing inner sub-step counter across loops.");
            case "presentationId": return ("32-hex GUID", "`presentations.jsonl` key", "Unique presentation identifier joining this row to `presentations.jsonl` and `world_state.jsonl`.");
            case "experimentPhase": return ("phase label", "Phase state machine", "Active phase at sampling (`pre`, `heading`, `stimulus`, `post`, `iti`, `idle`, etc.).");
            case "sequenceConfigTitle": return ("text", "`sequenceConfig.json`", "Top-level title of the loaded sequence configuration.");
            case "sequenceTitle": return ("text", "Sequence step", "Authored `title` of the current outer sequence step.");
            case "experimentTitle": return ("text", "Stimulus JSON", "Title from the active scene stimulus configuration.");
            case "resolvedRandomSeed": return ("int32", "`ExperimentRandom`", "Master session seed resolved for deterministic FNV-1a stream derivation.");
            case "GameObjectPosX": return ("world units (cm or m)", "Unity world `+X` (East/Right)", "Virtual rig X coordinate presented to the animal.");
            case "GameObjectPosY": return ("world units (cm or m)", "Unity world `+Y` (Up)", "Virtual rig vertical Y coordinate (terrain elevation or flight altitude).");
            case "GameObjectPosZ": return ("world units (cm or m)", "Unity world `+Z` (North/Forward)", "Virtual rig Z coordinate presented to the animal.");
            case "GameObjectRotX": return ("deg `[0, 360)`", "Unity world Euler pitch", "Virtual rig pitch angle in degrees.");
            case "GameObjectRotY": return ("deg `[0, 360)`", "Unity world Euler yaw (heading)", "Virtual rig heading angle in degrees (`0°` = `+Z`, `90°` = `+X`).");
            case "GameObjectRotZ": return ("deg `[0, 360)`", "Unity world Euler roll", "Virtual rig roll angle in degrees.");
            case "SensPosX": return ("sphere rad or wire units", "Tracker sensor X", "Raw tracker X / forward ball displacement from the ZMQ frame.");
            case "SensPosY": return ("sphere rad or wire units", "Tracker sensor Y", "Raw tracker Y / east ball displacement from the ZMQ frame.");
            case "SensPosZ": return ("wire units", "Tracker sensor Z", "Raw tracker Z sensor value (`0` for 2D ball/flight trackers).");
            case "SensRotX": return ("deg `[0, 360)`", "Tracker display Euler X", "Sensor pitch projected to `[0, 360)` degrees.");
            case "SensRotY": return ("deg `[0, 360)`", "Tracker display Euler Y", "Sensor yaw/heading projected to `[0, 360)` degrees.");
            case "SensRotZ": return ("deg `[0, 360)`", "Tracker display Euler Z", "Sensor roll projected to `[0, 360)` degrees.");
            case "SensRotXRad": return ("rad", "Tracker wire X", "Unwrapped raw wire X angle in radians (flight/Bogong backends).");
            case "SensRotYRad": return ("rad", "Tracker wire Y", "Unwrapped raw wire yaw signal in radians (flight/Bogong backends).");
            case "SensRotZRad": return ("rad", "Tracker wire Z", "Unwrapped raw wire Z angle in radians (flight/Bogong backends).");
            case "wireYaw": return ("rad or deg", "Raw ZMQ yaw", "Exact unmodified `rotation.y` value decoded from the wire sample (`trackingInputUnits`).");
            case "trackingImplementation": return ("id string", "`ClosedLoop`", "Kinematics implementation tag (`walking-delta/11cba7d` or `BogongAustralia/ef8a68b`).");
            case "trackingMode": return ("mode enum", "`ClosedLoop`", "Active closed-loop law (`WalkingDelta`, `YawRate`, `RawYawDelta`, or `ForceTorque`).");
            case "trackingInputUnits": return ("unit name", "Tracker wire", "Nominal angular unit of the wire input (`radians` or `degrees`).");
            case "yawGain": return ("dimensionless / (rad·s⁻¹)/rad", "Flight closed-loop", "Applied closed-loop yaw gain.");
            case "yawDCOffsetRadians": return ("rad", "Flight baseline trim", "Subtracted baseline yaw offset in wire radians (`wireYaw - yawDCOffsetRadians`).");
            case "yawDCOffsetDegrees": return ("deg", "Flight baseline trim", "`yawDCOffsetRadians` converted to degrees.");
            case "yawDCCompensationDegPerSecond": return ("deg/s", "Flight baseline trim", "Equivalent angular drift rate removed by `yawGain * yawDCOffset`.");
            case "yawOutputDegPerSecond": return ("deg/s", "Flight closed-loop", "Instantaneous closed-loop yaw angular velocity applied before `* dt`.");
            case "autoTrimEnabled": return ("bool", "`KineflyAutoTrim`", "Whether automatic flight baseline trimming was enabled for this step.");
            case "autoTrimState": return ("state label", "`KineflyAutoTrim`", "Auto-trim state (`disabled`, `collecting`, `applied`, `awaiting-flight`, etc.).");
            case "flightDetected": return ("bool", "`KineflyAutoTrim`", "Whether wingbeat variance exceeded `flightThresholdRadiansSquared`.");
            case "flightVarianceRadiansSquared": return ("rad²", "`KineflyAutoTrim`", "Rolling variance of `wireYaw` used to detect active flight.");
            case "autoTrimMedianDegPerSecond": return ("deg/s", "`KineflyAutoTrim`", "Median turn-rate bias estimated over the trim window.");
            case "autoTrimMeanDegPerSecond": return ("deg/s", "`KineflyAutoTrim`", "Mean turn-rate bias estimated over the trim window.");
            case "autoTrimUncertaintyDegPerSecond": return ("deg/s", "`KineflyAutoTrim`", "Bootstrap/dispersion uncertainty of the trim estimate.");
            case "autoTrimMeasurementSeconds": return ("s", "`KineflyAutoTrim`", "Accumulated valid flight seconds in the current trim window.");
            case "autoTrimPasses": return ("count", "`KineflyAutoTrim`", "Number of completed auto-trim updates in the current step.");
            case "flightCheckEnabled": return ("bool", "`KineflyAutoTrim`", "Whether non-flying epochs are gated out via variance check.");
            case "flightThresholdRadiansSquared": return ("rad²", "`KineflyAutoTrim`", "Configured variance threshold for flight detection.");
            case "flightSamples": return ("count", "`KineflyAutoTrim`", "Sample count inside the rolling flight-detection window.");
            case "trackerAppliedThisFrame": return ("bool", "`ClosedLoop`", "`true` when a fresh tracker sample updated the virtual rig on this rendered frame.");
            case "trackerInputSessionId": return ("session id", "Upstream tracker", "Session identifier emitted by the upstream tracker process, when present.");
            case "trackerReceiverSessionId": return ("32-hex GUID", "`ZmqListener`", "Receiver session GUID generated each time Unity starts/restarts the ZMQ subscriber.");
            case "trackerInputEpoch": return ("count", "`ZmqListener`", "Incremented whenever upstream `trackerInputFrame` wraps backwards.");
            case "trackerInputFrame": return ("frame index", "Camera / tracker", "Upstream camera frame number (`FT` col 1 or JSON `frame_number`); used for `consumed-frame-id` video sync.");
            case "trackerInputSequence": return ("sequence index", "Upstream tracker", "Upstream packet sequence counter (`FT` col 23) when provided.");
            case "trackerInputTimestamp": return ("s or ms", "`trackerInputClock`", "Upstream acquisition timestamp in the clock named by `trackerInputClock`.");
            case "trackerInputClock": return ("clock label", "Upstream tracker", "Clock domain of `trackerInputTimestamp` (`unix-host-receive-seconds` or `tracker-source-milliseconds`).");
            case "trackerReceiveSequence": return ("count", "`ZmqListener`", "Monotonic packet count received by Unity on the ZMQ socket.");
            case "trackerReceivedUtcTicks": return ("100 ns ticks", "UTC DateTime.Ticks", "Host UTC ticks when `ZmqListener` decoded the consumed packet.");
            case "swapElapsedSec": return ("s", "Choice stimulus", "Seconds elapsed within the trial when a scheduled left/right stimulus swap occurred.");
            case "swapWallClock": return ("local time", "Workstation clock", "Wall-clock timestamp of a stimulus swap event.");
            case "grayAtTrialStart": return ("`[0, 1]`", "Choice background", "Linear/normalized gray intensity active at trial onset.");
            case "blackSideAtTrialStart": return ("side label", "Choice stimulus", "Initial dark/target side (`left`/`right`) at trial onset.");
            case "skyboxId": return ("hash id", "`Skyboxes/<id>.png`", "Content identifier of the active rendered night-sky panorama.");
            case "skyboxSampleUtc": return ("ISO-8601 UTC", "Simulated ephemeris", "Astronomical UTC timestamp represented by the rendered sky (`Skyboxes/<id>.json`).");
            case "Active GameObjects": return ("count", "Unity active scene", "Total active-in-hierarchy GameObjects (`SceneDataLogger`).");
            case "Timestamp": return ("ISO-like local time", "Workstation local clock", "Frame timestamp for population/stimulus rows.");
            case "Name": return ("agent id", "Population stream", "Simulated agent, clone, or stimulus instance identifier.");
            case "Layer": return ("Unity layer", "Per-rig visibility", "Stimulus visibility layer (`SimulatedLocustsVR1..4`, `AgentsVR5..16`, or `SharedSwarm`).");
            case "X": return ("world units (cm or m)", "Unity world `+X`", "Agent world X position.");
            case "Y": return ("world units (cm or m)", "Unity world `+Y`", "Agent world Y position.");
            case "Z": return ("world units (cm or m)", "Unity world `+Z`", "Agent world Z position.");
            case "RotationX": return ("deg `[0, 360)`", "Unity world Euler X", "Agent world pitch angle in degrees.");
            case "RotationY": return ("deg `[0, 360)`", "Unity world Euler Y", "Agent world heading/yaw angle in degrees.");
            case "RotationZ": return ("deg `[0, 360)`", "Unity world Euler Z", "Agent world roll angle in degrees.");
            case "ScaleX": return ("multiplier", "Local transform X", "Agent local X scale.");
            case "ScaleY": return ("multiplier", "Local transform Y", "Agent local Y scale.");
            case "ScaleZ": return ("multiplier", "Local transform Z", "Agent local Z scale.");
            case "AnimationState": return ("clip/state name", "Animator", "Active locomotion/wingbeat animation state name.");
            case "Speed":
                if (role != null && (role.StartsWith("matpop", StringComparison.Ordinal) || role == "agent-population"))
                    return ("world units/s or multiplier", "Agent kinematics", "Instantaneous agent speed or animation playback speed.");
                return ("deg/s", "Optomotor stimulus", "Configured unsigned angular speed of the grating before direction sign.");
            case "VisibilityPhase": return ("`[0, 1]` or rad", "Intermittent band", "Flicker/visibility cycle phase for `Band` agents.");
            case "Visible": return ("bool", "Renderer state", "Whether the agent renderer was visible on this frame.");
            case "StimulusIndex": return ("0-based index", "Optomotor schedule", "Active stimulus entry index inside `stimuli[]`.");
            case "Frequency": return ("cycles/rev", "Optomotor sphere", "Configured azimuthal/polar cycles per 360° revolution (`SpatialFrequencyCpd = Frequency / 360`).");
            case "SpatialFrequency":
            case "SpatialFrequencyCpd": return ("cycles/deg", "Optomotor grating", "Angular spatial frequency of the visual grating.");
            case "SpatialWavelengthDeg": return ("deg/cycle", "Optomotor grating", "Angular spatial wavelength (`1 / SpatialFrequencyCpd`).");
            case "TemporalFrequency":
            case "TemporalFrequencyHz": return ("Hz", "Optomotor grating", "Temporal drift frequency (`SpatialFrequencyCpd * |DrumVelocityDegPerSec|`).");
            case "Contrast": return ("`[0, 1]`", "Optomotor grating", "Luminance contrast amplitude of the visual pattern.");
            case "ContrastCurve": return ("curve mode", "Optomotor grating", "Contrast transfer law (`linear` Michelson or `legacy` clipped).");
            case "Waveform": return ("waveform enum", "Optomotor grating", "Grating waveform (`Sine`, `Square`, `Sawtooth`, `Checkerboard`, `RandomDots`).");
            case "DutyCycle": return ("`[0, 1]`", "Optomotor grating", "Bright-bar / active-dot fraction for binary waveforms.");
            case "RotationAxis":
            case "Axis": return ("axis label", "Optomotor sphere", "3D stimulus rotation axis (`Yaw`, `Pitch`, or `Roll`).");
            case "ClockwiseRotation": return ("bool", "Optomotor sphere", "`true` for clockwise (`+Speed`), `false` for counter-clockwise (`-Speed`).");
            case "Direction": return ("`-1`, `0`, `+1`", "Optomotor drum", "Rotation sign (`+1` CW / `-1` CCW / `0` static).");
            case "ClosedLoopOrientation": return ("bool", "Optomotor closed-loop", "Whether animal yaw feedback remained coupled to stimulus orientation during this step.");
            case "ClosedLoopPosition": return ("bool", "Optomotor closed-loop", "Whether animal translational closed-loop remained active during this step.");
            case "DrumVelocityDegPerSec":
            case "Velocity": return ("deg/s", "Optomotor sphere", "Signed angular velocity of the optomotor stimulus.");
            case "RetinalSlipDegPerSec": return ("deg/s", "Closed-loop vision", "Instantaneous angular slip (`DrumVelocityDegPerSec - animalYawRateDegPerSec`).");
            case "CurrentRotationY":
            case "DrumAngle":
            case "DrumAngleDeg": return ("deg", "Stimulus spin angle", "Instantaneous accumulated or wrapped spin angle of the optomotor stimulus.");
            case "<HeaderKey:Value>": return ("metadata token", "CSV header suffix", "Run-constant spawner configuration embedded as trailing `Key:Value` header columns.");
            default:
                return ("recorded value", role, "Scene- or controller-specific column recorded in `" + column + "`.");
        }
    }

    private static void AppendQuickStartSection(StringBuilder sb, string runFolderName, JObject summary)
    {
        sb.AppendLine("## 7. Quick-Start Analysis");
        sb.AppendLine();

        JArray files = summary["files"] as JArray ?? new JArray();
        string firstPoseCsv = files.OfType<JObject>()
            .Where(f => (string)f["role"] == "animal-pose")
            .Select(f => (string)f["relativePath"])
            .FirstOrDefault() ?? "<run>_<Scene>_VR1_.csv";
        string firstMatpop = files.OfType<JObject>()
            .Select(f => (string)f["relativePath"])
            .FirstOrDefault(p => p != null && PopulationRecording.IsFile(p));

        sb.AppendLine("### Python (`pandas`) — Load Playable Animal Poses & Join Stimulus Presentations");
        sb.AppendLine();
        sb.AppendLine("```python");
        sb.AppendLine("import json");
        sb.AppendLine("from pathlib import Path");
        sb.AppendLine("import pandas as pd");
        sb.AppendLine();
        sb.AppendLine("run_dir = Path(\".\")  # path to " + runFolderName);
        sb.AppendLine("manifest = json.loads((run_dir / \"recording_manifest.json\").read_text(encoding=\"utf-8\"))");
        sb.AppendLine("assert manifest[\"lifecycle\"][\"status\"] == \"finalized\"");
        sb.AppendLine();
        sb.Append("df = pd.read_csv(run_dir / \"").Append(firstPoseCsv).AppendLine("\")");
        sb.AppendLine("# Exclude setup/replay/idle handoff rows so analysis matches MATREX playable-pose policy:");
        sb.AppendLine("playable = df[~df[\"Scene\"].isin([\"ControlScene\", \"ReplayScene\"]) & (df[\"experimentPhase\"].fillna(\"\") != \"idle\")].copy()");
        sb.AppendLine();
        sb.AppendLine("if (run_dir / \"presentations.jsonl\").exists() and \"presentationId\" in playable.columns:");
        sb.AppendLine("    presentations = pd.DataFrame([");
        sb.AppendLine("        json.loads(line) for line in (run_dir / \"presentations.jsonl\").read_text(encoding=\"utf-8\").splitlines() if line.strip()");
        sb.AppendLine("    ]).rename(columns={\"id\": \"presentationId\"})");
        sb.AppendLine("    playable = playable.merge(presentations[[\"presentationId\", \"authoredRow\", \"executionStep\", \"config\", \"parameters\"]], on=\"presentationId\", how=\"left\")");
        sb.AppendLine("```");
        sb.AppendLine();

        if (firstMatpop != null)
        {
            sb.AppendLine("### Unpack Binary Population Stream (`.matpop`) to CSV");
            sb.AppendLine();
            sb.AppendLine("Write exported CSVs **outside** the sealed run folder so `recording_manifest.json` inventory checks stay intact:");
            sb.AppendLine();
            sb.AppendLine("```sh");
            sb.Append("python3 tools/unpack_population.py \"").Append(firstMatpop).AppendLine("\" \"../exports/population.csv\"");
            sb.AppendLine("```");
            sb.AppendLine();
        }
    }

    private static JObject ReadJsonFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length == 0 || info.Length > MaxInspectableJsonBytes) return null;
            using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path))) { DateParseHandling = DateParseHandling.None })
                return JToken.Load(reader) as JObject;
        }
        catch
        {
            return null;
        }
    }

    private static List<JObject> ReadJsonLines(string path, int maxLines)
    {
        var list = new List<JObject>();
        try
        {
            if (!File.Exists(path)) return list;
            foreach (string line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    using (var reader = new JsonTextReader(new StringReader(line)) { DateParseHandling = DateParseHandling.None })
                    {
                        if (JToken.Load(reader) is JObject obj) list.Add(obj);
                    }
                }
                catch
                {
                    // Skip truncated or malformed trailing lines without aborting README generation.
                }
                if (list.Count >= maxLines) break;
            }
        }
        catch
        {
            // Optional journal unavailable.
        }
        return list;
    }

    private static string[] ReadStringArray(JArray array) =>
        array == null
            ? Array.Empty<string>()
            : array.Select(t => t?.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();

    private static int ParseRigOrder(string rigId)
    {
        if (rigId != null && rigId.StartsWith("VR", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(rigId.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0)
            return n;
        return int.MaxValue;
    }

    private static bool IsWalkingBackend(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string v = raw.Trim();
        return v == "0" || v == "3" ||
               v.Equals("FicTrac", StringComparison.OrdinalIgnoreCase) ||
               v.Equals("Hejjetrac", StringComparison.OrdinalIgnoreCase) ||
               v.Equals("HejjéTrac", StringComparison.OrdinalIgnoreCase) ||
               v.Equals("hejjetrak", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatBackend(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "unspecified";
        string v = raw.Trim();
        if (IsWalkingBackend(v)) return "HejjéTrac / FicTrac (walking)";
        if (v == "1" || v == "4" || v.Equals("Kinefly", StringComparison.OrdinalIgnoreCase) || v.Equals("Rekkefly", StringComparison.OrdinalIgnoreCase))
            return "Rekkefly / Kinefly (flight)";
        if (v == "2" || v.Equals("Tirbala", StringComparison.OrdinalIgnoreCase))
            return "Tirbala (force/torque)";
        return v;
    }

    private static string FormatDouble(JToken token, string format)
    {
        if (token == null || token.Type == JTokenType.Null) return "—";
        if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
        {
            double numeric = token.Value<double>();
            if (!double.IsNaN(numeric) && !double.IsInfinity(numeric))
                return numeric.ToString(format, CultureInfo.InvariantCulture);
        }
        string raw = InvariantToken(token);
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && !double.IsNaN(d) && !double.IsInfinity(d))
            return d.ToString(format, CultureInfo.InvariantCulture);
        return raw ?? "—";
    }

    private static string InvariantToken(JToken token)
    {
        if (token == null || token.Type == JTokenType.Null) return null;
        if (token is JValue jv && jv.Value != null)
            return Convert.ToString(jv.Value, CultureInfo.InvariantCulture);
        return token.ToString(Formatting.None);
    }

    private static string ShortHash(string hash) =>
        hash != null && hash.Length > 12 ? hash.Substring(0, 12) : hash;

    private static string NonEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AppendKeyValueRow(StringBuilder sb, string key, string value)
    {
        sb.Append("| **").Append(EscapeCell(key)).Append("** | ").Append(value).AppendLine(" |");
    }

    private static string EscapeCell(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return text.Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|").Trim();
    }

    private static string EscapeInline(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return text.Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
