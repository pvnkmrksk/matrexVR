# Adding satellite terrains with Real World Terrain

MATREX VR renders continental- and field-scale digital elevation models (such as `Choice_Selwyn`, spanning 59.4 km × 51.5 km at 1 Unity unit = 1 metre) as standard Unity `Terrain`, `TerrainData`, `TerrainCollider`, and `TerrainLayer` assets.

Because Unity's runtime terrain components are built into the engine, **only the person authoring a new terrain tile needs the Infinity Code Real World Terrain (RWT) Asset Store plugin installed locally**. Once exported into `Assets/RWT_Result/<SiteName>/`, every collaborator, lab workstation, Linux/Windows/macOS release builder, and Same-Build Replay session renders the terrain natively **without RWT installed**.

---

## 1. Prerequisites and `.gitignore` hygiene

1. Open the repository in **Unity 6000.3.16f1** (`ProjectSettings/ProjectVersion.txt`) inside a clean worktree.
2. Import **Real World Terrain** (Infinity Code) from Unity Package Manager -> *My Assets* on your authoring workstation.
3. **Verify `.gitignore` protection (never remove these rules):**
   - `Assets/Infinity*` — keeps commercial Infinity Code editor scripts out of the public open-source Git repository.
   - `/RWT_Cache/` — prevents multi-hundred-megabyte raw SRTM/Mercator download caches from exceeding GitHub's 100 MiB file limit.
   - `/RealWorldTerrainPrefs.xml` — keeps personal API keys (Mapbox / ArcGIS / Bing / Sentinel) local to your machine.
   - Generated terrain assets under `Assets/RWT_Result/<SiteName>/` **are** tracked in Git (along with their `.meta` files) provided every individual file is **`<= 95 MiB`**.

---

## 2. Configure Real World Terrain for MATREX metre scale

Open **Window -> Infinity Code -> Real World Terrain** and configure the generator window:

1. **Geographic Coordinates (Top-Left & Bottom-Right):**
   - Enter WGS84 `Latitude` (North positive, South negative) and `Longitude` (East positive, West negative) bounding your field site (for example, `30 km × 30 km` to `60 km × 60 km` for high-altitude migratory flight, or `2 km × 2 km` for local landmark homing).
   - Record the exact center `(latitude, longitude)` and elevation range—you will use these in your `nightSky` configuration and terrain provenance notes.
2. **Terrain Count & Scale (`1 Unity unit = 1 metre`):**
   - **Size Type:** `Mercator` or `Fixed Geographic Scale` so **1 Unity world unit equals 1 physical metre** (`X` = East–West metres, `Y` = altitude metres, `Z` = South–North metres).
   - **Terrains Count (`X × Y` tiles):** Use `1 × 1` or `2 × 1` / `2 × 2` tiles. Splitting large regions into 2–4 tiles keeps individual `TerrainData.asset` and satellite `.jpg` files well below `95 MiB`.
3. **Elevation Provider & Heightmap Resolution:**
   - **Elevation Provider:** `SRTM v4.1` / `SRTM30` (global 30 m) or `Mapbox` / local GeoTIFF DEM where higher resolution is needed.
   - **Heightmap Resolution:** `257` or `513` (up to `1025` for local valleys; note `2049` increases `.asset` binary size rapidly—verify file size `< 95 MiB` after generation!).
   - Enable **Generate Colliders** (`TerrainCollider` matching the heightmap is required for `MigrationMotion` AGL altitude tracking and `groundOnTerrain` object placement).
4. **Satellite Orthoimagery (`Texture`):**
   - **Result Type:** `Terrain Layer` (creates native `.terrainlayer` + diffuse texture).
   - **Provider:** `ArcGIS`, `Bing Maps`, `Mapbox`, or `Sentinel-2` (ensure imagery terms permit your intended distribution, or use public-domain NASA/Sentinel/government orthoimagery for public releases).
   - **Max Texture Size:** `4096 × 4096` or `4096 × 8192` compressed **JPEG** (`.jpg`, quality 85–90) rather than uncompressed `.png` (remember `.gitignore` ignores root `*.png` by default and uncompressed 8K PNGs can exceed `95 MiB`!).
5. **Output Directory:**
   - Set output folder to `Assets/RWT_Result/<SiteName>/` (avoid spaces where practical, e.g. `Assets/RWT_Result/ColDeJaman/`), then click **Start**.

---

## 3. Assemble the MATREX scene from `Choice_Selwyn`

Never build rig hierarchies from scratch—duplicate `Choice_Selwyn.unity` so all 6-camera cube-map faces, `ClosedLoop`, `ZmqListener`, `ViewportSetter`, `ChoiceController`, and `RuntimeRigRegistry` bindings are preserved:

1. **Duplicate the template scene:**
   - In Unity's Project window, copy `Assets/Scenes/Choice_Selwyn.unity` to `Assets/Scenes/Choice_<SiteName>.unity` and open `Choice_<SiteName>.unity`.
2. **Replace the terrain GameObject & strip RWT authoring MonoBehaviours:**
   - Delete the `Selwyn` terrain parent from `Choice_<SiteName>.unity` and drag your newly generated terrain root from `Assets/RWT_Result/<SiteName>/` into the scene.
   - **CRITICAL — Strip RWT-only MonoBehaviours:** Remove `RealWorldTerrainContainer` and `RealWorldTerrainItem` components from the parent and tile GameObjects (leaving only `Transform`, `Terrain`, and `TerrainCollider`!). That eliminates "Missing MonoScript" warnings on machines without the commercial RWT plugin!
3. **Center the focal experimental location at world origin `(0, y, 0)`:**
   - Translate the terrain parent `Transform` so your animal release site sits near `(X = 0, Z = 0)` and ground level near `(0, 0)` sits near `Y = 0` (matching how `Selwyn` offsets its parent to `(-28246, -1929, -27082)`). Keeping animal motion near `(0, 0, 0)` avoids 32-bit floating-point vertex jitter on 50 km terrains and allows `initialPosition: {"x": 0, "y": 100, "z": 0}`!
   - Multi-tile seams: `ChoiceController` automatically connects adjacent `Terrain` tiles (`Terrain.SetNeighbors`) at runtime when tiles align on a grid, preventing horizon seam cracks.
4. **Verify continental camera clip planes:**
   - Confirm rig cameras (or your experiment JSON `nearClipPlane` / `farClipPlane`) use **`nearClipPlane: 0.05`** and **`farClipPlane: 65000`** so distant mountain ridges up to 65 km away render without Z-fighting or far-plane clipping.

---

## 4. Register the scene for GUI, JSON, MCP, and standalone builds

1. **Build Settings (`ProjectSettings/EditorBuildSettings.asset`):**
   - Open **File -> Build Profiles / Build Settings -> Scene List** and add `Assets/Scenes/Choice_<SiteName>.unity` with its checkbox **enabled** (`enabled: 1`).
2. **Schema & Object Catalog (`choice-assets.json`):**
   - Any scene containing `ChoiceController` automatically maps to the `"choice"` schema in `ConfigSchema.ForScene`—no C# schema code change is required!
   - Run **Tools -> Experiment setup -> Refresh available choice objects** (or copy the `Choice_Selwyn` entry in `Assets/Resources/ConfigurationUI/choice-assets.json` under `"Choice_<SiteName>"`) so `Stimulus Studio` and `matrex_discover` list built-in prefabs and materials for your new scene.
3. **Create a calibrated starter config (`Assets/StreamingAssets/Examples/Flight/<site>-night-sky.example.json`):**
   - Set `"aglHeight"` in **metres** (e.g. `100.0` for 100 m above ground level; `walkingPositionGain: 0.01` if walking on a centimetre treadmill over a metre-scale terrain).
   - Set `nightSky.latitude` and `nightSky.longitude` to your exact site coordinates, and set `nightSky.northYawDegrees: 0` (since RWT Mercator tiles align geographic North with Unity `+Z`!).

```json
{
  "title": "Alpine Pass · Satellite Terrain & Live Milky Way",
  "comments": "1 unit = 1 metre. Geographic North aligned with Unity +Z.",
  "aglHeight": 120.0,
  "nearClipPlane": 0.05,
  "farClipPlane": 65000.0,
  "closedLoopOrientation": true,
  "closedLoopPosition": true,
  "autopilotEnabled": true,
  "autopilotSpeed": 7.0,
  "sun": { "enabled": false, "intensity": 0.0, "color": { "r": 1, "g": 1, "b": 1 }, "rotation": { "x": 50, "y": 330, "z": 0 } },
  "nightSky": {
    "enabled": true,
    "latitude": 46.4539,
    "longitude": 6.9936,
    "utcOffsetHours": 2,
    "date": "2026-09-15",
    "localTime": "22:30:00",
    "advanceWithRealTime": true,
    "updateIntervalMinutes": 30,
    "northYawDegrees": 0,
    "exposure": 0.8,
    "maskBelowHorizon": false,
    "imageWidth": 4096
  },
  "objects": []
}
```

---

## 5. Pre-commit verification & Same-Build Replay check

Before committing your new terrain scene:

```sh
# 1. Verify all RWT files <= 95 MiB, zero missing/orphan .meta files, zero missing script GUIDs, and build-scene registration
python3 tools/validate_extension_contracts.py
python3 tools/validate_kannadi_assets.py
python3 tools/validate_config_templates.py

# 2. Prepare a disposable copy (without RWT installed, if testing portability) and run a record -> replay roundtrip
python3 tools/build_local_desktop.py --prepare-only --project .local/rwt-check/project
python3 tools/run_replay_roundtrip.py --project .local/rwt-check/project --output .local/rwt-check/roundtrip
```

Confirm in `ReplayScene` (**God's-eye** perspective view + animal view) that terrain elevation, satellite orthoimagery, `aglHeight` ground clearance, and the archived `Skyboxes/` panorama restore cleanly with zero missing-script warnings in `runtime_trace.log`.

> **Alternative for photogrammetry / LiDAR meshes (`MeshToTerrain` / `Object2Terrain`):** If you are starting from a local drone photogrammetry `.obj`/`.glb` mesh rather than satellite SRTM coordinates, either load the `.glb` directly with `"enableCollider": true` (Modality 5) or convert it to a Unity `TerrainData` asset using `Assets/Editor/Object2Terrain.cs`, saving the output asset under `Assets/` (`< 95 MiB`) with paired `.meta` files.
