using System;
using System.Collections.Generic;
using System.Linq;

namespace ConfigurationUI
{
    /// <summary>Structured entry for Stage 1 (Experiment Presets): 9 Publication Modalities + shipped protocols.</summary>
    public sealed class ExperimentStarterEntry
    {
        public string Id { get; }
        public string Category { get; }
        public int ModalityNumber { get; }
        public string Title { get; }
        public string Subtitle { get; }
        public string SceneName { get; }
        public string SequencePath { get; }
        public string Badge { get; }
        public bool IsFeaturedModality { get; }

        public ExperimentStarterEntry(
            string id,
            string category,
            int modalityNumber,
            string title,
            string subtitle,
            string sceneName,
            string sequencePath,
            string badge,
            bool isFeaturedModality = false)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Category = category ?? "General";
            ModalityNumber = modalityNumber;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Subtitle = subtitle ?? "";
            SceneName = sceneName ?? "Choice";
            SequencePath = sequencePath ?? throw new ArgumentNullException(nameof(sequencePath));
            Badge = badge ?? "";
            IsFeaturedModality = isFeaturedModality;
        }
    }

    /// <summary>
    /// Host-testable catalog of the 9 Publication Modality Presets and all shipped MATREX VR starter sequences.
    /// Every SequencePath resolves directly inside Assets/StreamingAssets without mutating apparatus setup.
    /// </summary>
    public static class ExperimentStarterCatalog
    {
        public static readonly IReadOnlyList<string> Categories = new[]
        {
            "All",
            "9 Modalities",
            "Choice & Landmarks",
            "Swarm & Kannadi",
            "Sky & Terrain",
            "Rugosity & Ant",
            "Optomotor"
        };

        private static readonly ExperimentStarterEntry[] Entries =
        {
            // ── The 9 Canonical Publication Modalities ──
            new ExperimentStarterEntry(
                "modality-01-optomotor",
                "Optomotor",
                1,
                "Optomotor Gratings & Sweeps",
                "360° spherical drum across Yaw, Pitch, and Roll with Sine, Square, Sawtooth, Checkerboard, or RandomDots waveforms.",
                "Optomotor",
                "Examples/Sequences/optomotor-axes.example.json",
                "° · cpr · Hz",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-02-simple-stimuli",
                "Choice & Landmarks",
                2,
                "Simple Visual Stimuli (Dots, Bars & Bands)",
                "Constant-subtense bars, angular dot fields, and counterbalanced visual comparison trials in a clean walking arena.",
                "Choice",
                "Sequences/VincentDots/single-pass.json",
                "Bars & Dots",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-03-choice-glb",
                "Choice & Landmarks",
                3,
                "2-Way & N-Object Choice + .glb Models",
                "Place built-in shapes or custom .glb 3D models (static, skeletal, or morph-animated) using Polar or XYZ coordinates.",
                "Choice",
                "Examples/Sequences/custom-models.sequence.json",
                "Polar & .glb",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-04-forest-swarm-kannadi",
                "Swarm & Kannadi",
                4,
                "Complex Forest, Swarms & Kannadi Peers",
                "Continuous ordered swarm entrainment followed by live multi-rig Kannadi social coupling without scene reload.",
                "Kannadi",
                "Examples/Sequences/kannadi-entrainment-social.sequence.json",
                "Swarm & Mirror",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-05-3d-scan-mesh",
                "Choice & Landmarks",
                5,
                "3D-Scanned Landscape Mesh Navigation",
                "Closed-loop exploration inside a textured photogrammetry mesh with canopy-safe floor raycasting.",
                "Choice_Hangar3d",
                "Examples/Sequences/hangar-3d-scan.sequence.json",
                "Inside-Mesh",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-06-photosphere",
                "Sky & Terrain",
                6,
                "Real-World 360° Photosphere Panoramas",
                "Equirectangular or horizon panoramas with configurable north azimuth alignment and automatic run archival.",
                "Choice",
                "Examples/Sequences/adaminaby-historical.example.json",
                "360° Panorama",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-07-milky-way-sky",
                "Sky & Terrain",
                7,
                "Milky Way & Arbitrary Earth Night Sky",
                "Calibrated NASA/ESA star sphere oriented for any Earth latitude, longitude, date, and UTC/IANA time.",
                "Choice_Selwyn",
                "Examples/Swarm/selwyn-milky-way-swarm-cycle.sequence.json",
                "Lat/Lon & UTC",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-08-satellite-terrain",
                "Sky & Terrain",
                8,
                "Continental Satellite Terrain (RWT)",
                "59.4 × 51.5 km Snowy Mountains SRTM elevation and satellite orthoimagery at 1 unit = 1 metre.",
                "Choice_Selwyn",
                "Examples/Worlds/real-world-terrain.sequence.json",
                "59×51 km DEM",
                isFeaturedModality: true),

            new ExperimentStarterEntry(
                "modality-09-heading-autotrim",
                "Sky & Terrain",
                9,
                "Heading Assessment, Gain & Auto-Trim",
                "Flight-gated Kinefly baseline auto-trim, per-step closed-loop gains, and circular heading reference alignment.",
                "Choice_Selwyn",
                "Examples/Sequences/kinefly-auto-trim.example.json",
                "Trim & Heading",
                isFeaturedModality: true),

            // ── Additional Shipped Starters & Published Study Protocols ──
            new ExperimentStarterEntry(
                "world-flat-base",
                "Choice & Landmarks",
                3,
                "Flat Arena · Open Base",
                "Large textured ground plane ready for custom objects, panoramas, or sky lighting.",
                "Choice",
                "Examples/Worlds/flat-base.sequence.json",
                "1 block · 60 s"),

            new ExperimentStarterEntry(
                "world-optomotor-single",
                "Optomotor",
                1,
                "Optomotor · Single Drum Starter",
                "Centered 30-second moderate-contrast yaw grating ready for Sweep Builder customization.",
                "Optomotor",
                "Examples/Worlds/optomotor.sequence.json",
                "1 block · 30 s"),

            new ExperimentStarterEntry(
                "world-dense-forest",
                "Sky & Terrain",
                4,
                "Dense Forest · 90 Grounded Trees",
                "Selwyn terrain populated with 90 grounded trees flanking an open central flight/walking corridor.",
                "Choice_Selwyn",
                "Examples/Worlds/dense-forest.sequence.json",
                "90 trees"),

            new ExperimentStarterEntry(
                "choice-dynamic-desync",
                "Choice & Landmarks",
                3,
                "Dynamic Choice · Independent Multi-Rig Steps",
                "Per-animal step progression with time or spatial goal-zone triggers and optional adaptive staircase.",
                "Choice_desync",
                "Examples/Sequences/dynamic-choice.example.json",
                "Async triggers"),

            new ExperimentStarterEntry(
                "ant-path-angle-pilot",
                "Rugosity & Ant",
                3,
                "Ant · Path-Angle Pilot",
                "Nine two-bar path angles (40°–210°) plus 85° control in randomized complete blocks with a 3-hour stop.",
                "Choice_desync",
                "Experiments/PathAnglePilot/sequence.json",
                "10 conditions · 3 h"),

            new ExperimentStarterEntry(
                "ant-historical-reproduction",
                "Rugosity & Ant",
                3,
                "Ant · Historical Reproduction",
                "Six-condition scaling-bar protocol with original contrasts, goal contacts, and empty-world control.",
                "Choice_desync",
                "Experiments/HistoricalReplicationPreview/sequence.json",
                "6 conditions · 1 h"),

            new ExperimentStarterEntry(
                "rugosity-forest-floor-starter",
                "Rugosity & Ant",
                4,
                "Forest Floor · Runway Starter",
                "Ant-eye-height runway decoupling visual rough/smooth relief from physical walking elevation and body tilt.",
                "TerrainChoice_RoughLeft_SmoothRight",
                "Examples/Worlds/forest-floor.sequence.json",
                "Cue isolation"),

            new ExperimentStarterEntry(
                "rugosity-terrain-following-walk",
                "Rugosity & Ant",
                4,
                "Forest Floor · Terrain-Following Walk (4 Layouts)",
                "Four rough/smooth side assignments where both eye height and body tilt track the surface.",
                "TerrainChoice_RoughLeft_SmoothRight",
                "Examples/Rugosity/sequence-terrain-following-walk.json",
                "4 blocks"),

            new ExperimentStarterEntry(
                "rugosity-flat-level-walk",
                "Rugosity & Ant",
                4,
                "Forest Floor · Visual Only / Flat Walk",
                "Visual rough/smooth terrain while physical walking elevation and gaze stay flat.",
                "TerrainChoice_RoughLeft_SmoothRight",
                "Examples/Rugosity/sequence-flat-level-walk.json",
                "4 blocks"),

            new ExperimentStarterEntry(
                "rugosity-level-gaze",
                "Rugosity & Ant",
                4,
                "Forest Floor · Level Gaze Over Terrain",
                "Eye height follows terrain relief while pitch/roll gaze horizon stays level.",
                "TerrainChoice_RoughLeft_SmoothRight",
                "Examples/Rugosity/sequence-level-gaze-over-terrain.json",
                "4 blocks"),

            new ExperimentStarterEntry(
                "rugosity-over-flat-ground",
                "Rugosity & Ant",
                4,
                "Forest Floor · Proprioceptive Over Flat Visuals",
                "Physical height and tilt follow hidden terrain relief over a visually flat floor.",
                "TerrainChoice_RoughLeft_SmoothRight",
                "Examples/Rugosity/sequence-terrain-following-over-flat-ground.json",
                "4 blocks"),

            new ExperimentStarterEntry(
                "vincent-dots-hour",
                "Choice & Landmarks",
                2,
                "Locusts · Vincent Dot Barrage (65 min)",
                "Ten shuffled repeats of dot fields vs blank, walking gregarious locusts, and black silhouettes.",
                "Choice",
                "Sequences/VincentDots/hour.json",
                "60 trials · 65 min"),

            new ExperimentStarterEntry(
                "vincent-dots-full-set",
                "Choice & Landmarks",
                2,
                "Locusts · Vincent Full Cue-Conflict Barrage",
                "Locust pairs, GI/BA cue conflicts, unilateral controls, and dot comparisons (22 min 45 s).",
                "Choice",
                "Sequences/VincentDots/full-set.json",
                "21 trials · 23 min"),

            new ExperimentStarterEntry(
                "kannadi-16rig-multiplayer",
                "Swarm & Kannadi",
                4,
                "Kannadi · Entrainment Then 16-Rig Multiplayer",
                "Each animal starts with 15 generated locusts, then transitions into live 16-rig peer visibility.",
                "Kannadi",
                "Examples/Sequences/kannadi-entrainment-multiplayer.sequence.json",
                "16 rigs"),

            new ExperimentStarterEntry(
                "kannadi-shared-swarm",
                "Swarm & Kannadi",
                4,
                "Kannadi · Shared Swarm & Progressive Avatars",
                "25-minute 16-rig protocol maintaining 135 locust bodies while progressively introducing live peer copies.",
                "Kannadi",
                "Examples/Sequences/kannadi-shared-swarm.sequence.json",
                "25 min · 16 rigs"),

            new ExperimentStarterEntry(
                "kannadi-entrainment-swarm",
                "Swarm & Kannadi",
                4,
                "Generated Swarm · Ordered Then Grid",
                "120 s of ordered marching entrainment followed by a 300 s grid swarm of 64 locusts.",
                "Kannadi",
                "Examples/Sequences/kannadi-entrainment-swarm.sequence.json",
                "64 agents · 7 min"),

            new ExperimentStarterEntry(
                "kannadi-centred-swarms",
                "Swarm & Kannadi",
                4,
                "Generated Swarms · 64 vs 206 Agents",
                "Two centered stock-locust density conditions inside a 1 m periodic arena.",
                "Kannadi",
                "Examples/Sequences/kannadi-centred-swarms.sequence.json",
                "2 densities"),

            new ExperimentStarterEntry(
                "kannadi-tight-swarms",
                "Swarm & Kannadi",
                4,
                "Kannadi · Stock vs Black Silhouette Groups",
                "Two 128-agent blocks showcasing multi-group appearance splits (textured vs black silhouettes).",
                "Kannadi",
                "Examples/Sequences/kannadi-tight-swarms.sequence.json",
                "Sub-groups"),

            new ExperimentStarterEntry(
                "swarm-heading-angles",
                "Swarm & Kannadi",
                9,
                "Swarm · Relative Heading Angles (0° / 90° / 180°)",
                "Aligned, crossed, and opposed swarm bearings referenced to the animal's heading.",
                "Swarm",
                "Examples/Sequences/swarm-heading-angles.example.json",
                "3 bearings"),

            new ExperimentStarterEntry(
                "flight-migration-heights",
                "Sky & Terrain",
                8,
                "Flight · Migration Altitudes (10 / 100 / 1000 m AGL)",
                "Three altitude blocks above Selwyn satellite terrain comparing optic-flow speed scaling.",
                "Choice_Selwyn",
                "Examples/Sequences/migration-heights.example.json",
                "3 altitudes")
        };

        public static IReadOnlyList<ExperimentStarterEntry> All => Entries;

        public static IReadOnlyList<ExperimentStarterEntry> ModalityPresets =>
            Entries.Where(e => e.IsFeaturedModality).OrderBy(e => e.ModalityNumber).ToList();

        public static IReadOnlyList<ExperimentStarterEntry> Filter(string category, string searchQuery)
        {
            IEnumerable<ExperimentStarterEntry> query = Entries;
            if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(category, "9 Modalities", StringComparison.OrdinalIgnoreCase))
                    query = query.Where(e => e.IsFeaturedModality);
                else
                    query = query.Where(e => string.Equals(e.Category, category, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string term = searchQuery.Trim();
                query = query.Where(e =>
                    e.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Subtitle.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.SceneName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Category.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Badge.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.SequencePath.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return query.ToList();
        }

        public static ExperimentStarterEntry FindBySequencePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string normalized = path.Replace('\\', '/');
            return Entries.FirstOrDefault(e =>
                string.Equals(e.SequencePath, normalized, StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("/" + e.SequencePath, StringComparison.OrdinalIgnoreCase));
        }

        public static string ResolveSequenceTitle(string path, string explicitTitle = null, string fallbackTitle = null)
        {
            if (!string.IsNullOrWhiteSpace(explicitTitle))
                return explicitTitle.Trim();
            var match = FindBySequencePath(path);
            if (match != null) return match.Title;
            return !string.IsNullOrWhiteSpace(fallbackTitle) ? fallbackTitle : "Experiment Sequence";
        }
    }
}
