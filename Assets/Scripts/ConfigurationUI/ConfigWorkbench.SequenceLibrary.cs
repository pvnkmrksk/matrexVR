using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private sealed class SequenceStarter
        {
            public readonly string Title, Reference, Description;
            public SequenceStarter(string title,string reference,string description)
            { Title=title;Reference=reference;Description=description; }
        }
        private static readonly SequenceStarter[] SequenceStarters = {
            new SequenceStarter("Ant · path-angle pilot","Experiments/PathAnglePilot/sequence.json",
                "Nine two-black-bar path angles (40°–210°), plus 85° without bars. Randomized complete blocks; hard stop after three hours. Uses your current apparatus."),
            new SequenceStarter("Ant · historical reproduction","Experiments/HistoricalReplicationPreview/sequence.json",
                "The original six-condition protocol: scaling bars, original contrasts and goal contacts, and the empty-world trial. Repeating one-hour sequence. Uses your current apparatus."),
            new SequenceStarter("Locusts · Vincent dot barrage · 65 min","Sequences/VincentDots/hour.json",
                "Dots against blank, gregarious walking locusts and black fixed-leg locusts, with both side assignments. Ten repeats each, shuffled at run start."),
            new SequenceStarter("Locusts · Vincent dot barrage · 58 min 30 s","Sequences/VincentDots/under-hour.json",
                "Nine repeats of each side assignment. Every trial shows the empty arena for five seconds and the stimulus for sixty."),
            new SequenceStarter("Locusts · Vincent dot barrage · single pass","Sequences/VincentDots/single-pass.json",
                "Six shuffled trials, one per side assignment, in 6 min 30 s."),
            new SequenceStarter("Locusts · Vincent full barrage · 22 min 45 s","Sequences/VincentDots/full-set.json",
                "Locust pairs, the GI/BA cue conflict, unilateral controls and all three dot comparisons. Both side assignments plus one empty-arena trial."),
            new SequenceStarter("Kannadi · entrainment then multiplayer","Examples/Sequences/kannadi-entrainment-multiplayer.sequence.json",
                "For 16 rigs. Each animal starts with 15 generated locusts, then sees the other 15 tracked animals. The visibility matrix starts with all peers on and self off."),
            new SequenceStarter("Kannadi · shared swarm and multiplayer","Examples/Sequences/kannadi-shared-swarm.sequence.json",
                "A 25-minute experiment for 16 rigs. Every five minutes, 30 simulated locusts are replaced with avatar copies. Each rig has 135 bodies throughout."),
            new SequenceStarter("Generated swarm · ordered then grid","Examples/Sequences/kannadi-entrainment-swarm.sequence.json",
                "120 seconds of ordered entrainment, then a 300-second grid swarm. Both use 64 locusts in a 1 m square."),
            new SequenceStarter("World examples · Flat world / open base","Examples/Worlds/flat-base.sequence.json",
                "A large flat textured ground for open or desert-style experiments. Add objects, a sky and sunlight without rebuilding."),
            new SequenceStarter("World examples · Forest floor","Examples/Worlds/forest-floor.sequence.json",
                "Start on the forest-floor runway at ant eye height. Choose the left and right terrain and which rugosity cues the animal receives."),
            new SequenceStarter("World examples · Dense forest","Examples/Worlds/dense-forest.sequence.json",
                "The packaged terrain with 90 grounded trees at their original scale and an open central corridor."),
            new SequenceStarter("World examples · Real-world terrain","Examples/Worlds/real-world-terrain.sequence.json",
                "The packaged Selwyn terrain without added stimulus objects. Choose your sky, sun and objects in the editor."),
            new SequenceStarter("World examples · Optomotor","Examples/Worlds/optomotor.sequence.json",
                "A centered procedural drum: 30 seconds of moderate-contrast yaw rotation. Edit its axis, speed, frequency and colors."),
            new SequenceStarter("Forest floor · Terrain-following walk","Examples/Rugosity/sequence-terrain-following-walk.json",
                ForestFloorTreatment.Modes[0].description),
            new SequenceStarter("Forest floor · Flat level walk","Examples/Rugosity/sequence-flat-level-walk.json",
                ForestFloorTreatment.Modes[1].description),
            new SequenceStarter("Forest floor · Level gaze over terrain","Examples/Rugosity/sequence-level-gaze-over-terrain.json",
                ForestFloorTreatment.Modes[2].description),
            new SequenceStarter("Forest floor · Terrain-following over flat ground","Examples/Rugosity/sequence-terrain-following-over-flat-ground.json",
                ForestFloorTreatment.Modes[3].description),
            new SequenceStarter("Kannadi · entrainment then social coupling","Examples/Sequences/kannadi-entrainment-social.sequence.json",
                "One Kannadi experiment: 120 seconds of entrainment, then 300 seconds of social coupling. Phases stay together and retain tracked pose without reloading."),
            new SequenceStarter("Kannadi · tight stock and black swarms","Examples/Sequences/kannadi-tight-swarms.sequence.json",
                "Two close-range 128-locust blocks. The second shows textured locusts on one side and black silhouettes on the other."),
            new SequenceStarter("Generated swarms · 64 and 206 locusts","Examples/Sequences/kannadi-centred-swarms.sequence.json",
                "Two centred stock-locust blocks, with 64 and 206 agents in the same 1 m square."),
            new SequenceStarter("Social coupling · control","Examples/Sequences/social-coupling-control.sequence.json",
                "The same linked Kannadi social scene without prior swarm entrainment.")
        };
        private void ShowSequenceLibrary()
        {
            RequireApplied();
            var dialog=OpenModal("Load a sequence","Choose a world example or prepared experiment sequence. Your current apparatus and other configuration drafts are retained.");
            dialog.AddToClassList("small-dialog");dialog.AddToClassList("sequence-starter-dialog");
            var chooser=new DropdownField("Sequence",SequenceStarters.Select(p=>p.Title).ToList(),0){name="sequence-starter-choice"};
            chooser.tooltip="Choose a complete sequence. Loading opens its blocks for review before you start.";dialog.Add(chooser);
            var description=SessionLabel("","apparatus-copy");description.name="sequence-starter-description";dialog.Add(description);
            var timing=SessionLabel("","sequence-starter-timing");timing.name="sequence-starter-timing";dialog.Add(timing);
            var reference=SessionLabel("","sequence-starter-reference");reference.name="sequence-starter-reference";dialog.Add(reference);
            var actions=Row("sequence-starter-actions");dialog.Add(actions);
            var custom=StudioButton("Open custom JSON…","file",()=>BrowseFile("Open sequence configuration","json",path=>OpenConfiguration("sequence",path)),"quiet");custom.name="sequence-starter-custom";actions.Add(custom);
            var load=StudioButton("Load sequence","sequence",()=>{
                RequireApplied();
                var preset=SequenceStarters[chooser.index];
                Workspace.SelectPrimary("sequence",preset.Reference);
                CloseModal();Select(Workspace.Sequence);
                UpdateStatus("Sequence loaded. Review its blocks, then start when ready.");
            },"primary");load.name="sequence-starter-load";actions.Add(load);
            Action refresh=()=>{
                var preset=SequenceStarters[chooser.index];description.text=preset.Description;reference.text=preset.Reference;reference.tooltip=preset.Reference;
                try
                {
                    var document=Workspace.Open(preset.Reference,"sequence");
                    if(document.LoadError!=null)throw new IOException(document.LoadError);
                    var blocks=document.Root["sequences"] as JArray??new JArray();
                    double seconds=blocks.OfType<JObject>().Sum(block=>{
                        string file=(string)(block["parameters"]?["design"]??block["parameters"]?["configFile"]);
                        var config=string.IsNullOrEmpty(file)?null:Workspace.Open(file,ConfigSchema.ForScene((string)block["sceneName"])).Root as JObject;
                        return ExperimentBlocks.EffectiveDuration(config,ExperimentBlocks.Number(block["duration"]));
                    });
                    timing.text=ExperimentBlocks.Time(seconds)+" · "+blocks.Count+(blocks.Count==1?" block":" blocks");
                    load.SetEnabled(true);
                }
                catch(Exception error){timing.text="Unavailable: "+error.Message;load.SetEnabled(false);}
            };
            chooser.RegisterValueChangedCallback(_=>refresh());refresh();
        }
    }
}
