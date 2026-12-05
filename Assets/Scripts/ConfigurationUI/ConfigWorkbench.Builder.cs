using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool advancedMode;
        private int activeBlock;
        private string settingsTab="Basics",activePhase="stimulus";
        private ListView blockList;
        private readonly List<int> blockIndices=new List<int>();
        private VisualElement modal;
        private string modalTitle,modalSubtitle;
        private EventCallback<KeyDownEvent> modalTabKey;
        private EventCallback<NavigationMoveEvent> modalTabNavigation;
        private EventCallback<FocusInEvent> modalFocusInTrace;
        private EventCallback<FocusOutEvent> modalFocusOutTrace;
        private readonly HashSet<string> expandedSections=new HashSet<string>();
        private VisualElement sequenceCompactHost;
        public static string Pretty(string key)
        {
            if(string.IsNullOrEmpty(key))return key;
            if(key=="2D"||key=="3D")return key;
            if(key=="clearanceCm")return "Eye height above ground (cm)";
            if(key=="heightSmoothingCm")return "Eye height smoothing (cm)";
            if(key=="normalRadiusCm")return "Gaze smoothing radius (cm)";
            if(key=="tiltResponse")return "Gaze tilt response (1/s)";
            var names=new Dictionary<string,string> {
                ["durationSeconds"]="Duration (s)",
                ["modelPath"]="Custom GLB",
                ["kannadiModelPath"]="Custom GLB",
                ["type"]="Built-in object",
                ["kannadiTilePrefab"]="Built-in model",
                ["agentVisual"]="Population model",
                ["closedLoopOrientation"]="Track heading (yaw)",
                ["closedLoopPosition"]="Track position",
                ["closedLoopMode"]="Input mode",
                ["vrId"]="VR ID",
                ["ledPanelWidth"]="LED panel width",
                ["ledPanelHeight"]="LED panel height",
                ["vSyncCount"]="VSync count",
                ["autoTrim"]="Auto-trim",
                ["reloadScene"]="Reload environment",
                ["autoStart"]="Start automatically",
                ["randomise"]="Shuffle blocks",
                ["loop"]="Loop sequence",
                ["aglHeight"]="Height above ground (AGL)",
                ["mu"]="Mean heading (°)",
                ["kappa"]="Heading concentration (κ)",
                ["muElevation"]="Mean elevation (°)",
                ["kappaElevation"]="Elevation concentration (κ)",
                ["numberOfLocusts"]="Agent count",
                ["agentCount"]="Agent count",
                ["locustSpeed"]="Agent speed",
                ["locoSpeed"]="Agent speed",
                ["agentSpeed"]="Agent speed",
                ["locustSpeedStdDev"]="Agent speed SD",
                ["agentSpeedStdDev"]="Agent speed SD",
                ["speciesName"]="Species name",
                ["nightSky"]="Night sky",
                ["zmqAddress"]="Input host",
                ["zmqPort"]="Input port",
                ["vrConfigs"]="Per-rig overrides",
                ["bgColor"]="Background color",
                ["useHeadingReference"]="Align to measured heading",
                ["headingReferenceId"]="Saved heading reference",
                ["faintDetailCutoff"]="Faint star cutoff",
                ["panoramaRotationDegrees"]="Panorama north yaw (°)",
                ["horizonMaskDegrees"]="Horizon mask angle (°)",
                ["targetSizeMeters"]="Physical size (m)",
                ["visualAngleDegrees"]="Visual angle (°)",
                ["waveform"]="Grating waveform",
                ["dutyCycle"]="Bar duty cycle",
                ["contrastCurve"]="Contrast response",
                ["resetPhase"]="Reset phase on step",
                ["nearClipPlane"]="Camera near clip",
                ["farClipPlane"]="Camera far clip",
                ["nearClipMetres"]="Camera near clip (m)",
                ["farClipMetres"]="Camera far clip (m)",
                ["sessionSeconds"]="Session hard stop (s)",
                ["pathWidthCm"]="Walking path width (cm)",
                ["timeZoneId"]="Time zone",
                ["utcOffsetHours"]="UTC offset",
                ["utcOffsetMinutes"]="UTC offset (minutes)",
                ["updateIntervalMinutes"]="Sky update interval",
                ["roundToInterval"]="Snap to interval",
                ["advanceWithRealTime"]="Advance sky with real time",
                ["localTime"]="Local time",
                ["skyboxPath"]="Panorama image",
                ["uniformSkyColor"]="Sky color",
                ["northYawDegrees"]="North alignment",
                ["maskBelowHorizon"]="Mask below horizon",
                ["animationClip"]="Animation clip",
                ["animationSpeed"]="Animation speed",
                ["groundOnTerrain"]="Ground on terrain",
                ["enableCollider"]="Enable 3D collider",
                ["startGray"]="Starting gray level",
                ["grayStep"]="Staircase step",
                ["controlEvery"]="Control trial interval",
                ["noBarControlSeconds"]="Control duration"
            };
            if(names.TryGetValue(key,out string label)) return label;
            string text=Human(key).ToLowerInvariant(); return string.IsNullOrEmpty(text)?text:char.ToUpperInvariant(text[0])+text.Substring(1);
        }
        private Button StudioButton(string text,string icon,Action action,string css=null)
        {
            var button=Button("",action,css); button.AddToClassList("studio-button");
            if(!string.IsNullOrEmpty(icon)) button.Add(new WorkbenchIcon(icon));
            if(!string.IsNullOrEmpty(text)) button.Add(new Label(text));
            button.tooltip=text;
            return button;
        }
        private Button IconButton(string icon,string tooltip,Action action)
        { var button=StudioButton("",icon,action,"icon-button"); button.tooltip=tooltip; button.name=tooltip; return button; }
        private Label Pill(string text,string css=null)
        { var pill=new Label(text); pill.AddToClassList("pill"); if(css!=null) pill.AddToClassList(css); return pill; }
        private void BuildStudioNavigation()
        {
            side.Clear();side.AddToClassList("studio-sidebar");
            var area=CurrentArea;
            side.Add(new Label("WORKSPACE") {name="navigation-title"});

            var session=StudioButton("Run","home",OpenRun,area==WorkbenchArea.Run?"nav-active":null);
            session.name="back-to-session";
            session.tooltip="Review your active protocol, enter subject metadata, or launch the hardware-free desktop demo.";
            side.Add(session);

            var experimentNav=StudioButton("Experiment","sequence",()=>{
                if(area==WorkbenchArea.Experiment && currentStage==ExperimentStage.Presets) OpenSequenceSteps();
                else if(area==WorkbenchArea.Experiment && currentStage==ExperimentStage.StepDetails) OpenSequenceSteps();
                else if(currentStage==ExperimentStage.Presets) OpenExperimentPresets();
                else if(currentStage==ExperimentStage.StepDetails && selected!=null && selected!=Workspace.Sequence && selected!=Workspace.System) BuildContent();
                else OpenSequenceSteps();
            },area==WorkbenchArea.Experiment?"nav-active":null);
            experimentNav.name="open-sequence";
            experimentNav.tooltip="Choose an experiment preset (①), arrange sequence steps (②), and edit schema-aligned step details (③).";
            if(area==WorkbenchArea.Experiment)
            {
                string stageTag=currentStage==ExperimentStage.Presets?"①":currentStage==ExperimentStage.Steps?"②":"③";
                var stageBadge=new Label(stageTag){pickingMode=PickingMode.Ignore};
                stageBadge.AddToClassList("nav-stage-pill");
                experimentNav.Add(stageBadge);
            }
            side.Add(experimentNav);

            var replay=StudioButton("Recordings","play",OpenRecordings,area==WorkbenchArea.Recordings?"nav-active":null);
            replay.name="open-recorded-replay";
            replay.tooltip="Browse finalized recordings, inspect dataset READMEs, and launch Same-Build Replay.";
            side.Add(replay);

            var system=StudioButton("Rig Setup","system",OpenRigSetup,area==WorkbenchArea.RigSetup?"nav-active":null);
            system.name="open-system";
            system.tooltip="Configure hardware, VR1–VR16 rigs, LED panels, calibrated monitors, and tracking inputs.";
            side.Add(system);

            var spacer=new VisualElement();spacer.AddToClassList("nav-spacer");side.Add(spacer);
            side.Add(new Label("HELP & APP"));
            var docsBtn=StudioButton("Manual & Guides","help",()=>Application.OpenURL("https://pvnkmrksk.github.io/matrexVR/manual/"),"quiet");
            docsBtn.tooltip="Open the MATREX VR operator manual and 9-modality guide in your web browser.";
            side.Add(docsBtn);
            var quitBtn=StudioButton("Quit","power",()=>Application.Quit(),"quiet");
            quitBtn.tooltip="Exit MATREX VR.";
            side.Add(quitBtn);
            foreach(var heading in side.Children().OfType<Label>())heading.AddToClassList("nav-heading");
        }
        internal void BuildExperimentHierarchyBar(VisualElement target, VisualElement rightActions = null)
        {
            string seqTitle = ExperimentStarterCatalog.ResolveSequenceTitle(
                Workspace.Sequence.Path,
                Workspace.Sequence.Root["title"]?.Type == JTokenType.String ? Workspace.Sequence.Root["title"].ToString() : null,
                ExperimentBlocks.CleanTitle(Workspace.Sequence.Path, Workspace.Sequence.Root as JObject, BuilderSteps));
            int stepCount = BuilderSteps.Count;
            string stepsSummary = $"{stepCount} {(stepCount == 1 ? "step" : "steps")} · {SequenceDuration()}";

            bool editingUnlinked = currentStage == ExperimentStage.StepDetails && selected != null &&
                selected != Workspace.Sequence && selected != Workspace.System &&
                !BuilderSteps.OfType<JObject>().Any(s =>
                {
                    string r = BlockReference(s);
                    if (string.IsNullOrEmpty(r)) return false;
                    try { return Path.GetFullPath(ExperimentConfigFiles.Resolve(r)) == selected.Path; }
                    catch { return false; }
                });

            string detailsSub = editingUnlinked
                ? "Unlinked · " + ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject)
                : stepCount > 0 && Block(ActiveStepIndex) is JObject activeStep
                    ? $"Step {(ActiveStepIndex + 1):00} · {BlockCaption(activeStep)}"
                    : "Add a step first";

            bool canOpenDetails = editingUnlinked || (stepCount > 0 && BlockDocument(ActiveStepIndex) != null);
            var stepper = WorkbenchComponents.HierarchyBreadcrumbStepper(
                currentStage,
                seqTitle,
                stepsSummary,
                detailsSub,
                canOpenDetails,
                stage =>
                {
                    if (stage == ExperimentStage.Presets) OpenExperimentPresets();
                    else if (stage == ExperimentStage.Steps) OpenSequenceSteps();
                    else if (stage == ExperimentStage.StepDetails && stepCount > 0) OpenStepDetails(ActiveStepIndex);
                },
                rightActions);
            target.Add(stepper);
        }
        private void BuildStudio()
        {
            body.AddToClassList("studio-body"); inspector.AddToClassList("studio-inspector");
            if(selected!=Workspace.System)
            {
                currentStage=selected==Workspace.Sequence?ExperimentStage.Steps:ExperimentStage.StepDetails;
                BuildExperimentHierarchyBar(body);
            }
            var top=Row("studio-title-row"); body.Add(top);
            var titles=new VisualElement(); titles.style.flexGrow=1; top.Add(titles);
            if(selected==Workspace.System){var title=new Label("Rig Setup");title.AddToClassList("title");titles.Add(title);}
            else BuildConfigIdentity(titles);
            string relPath=Path.GetRelativePath(RuntimePaths.ConfigRoot,selected.Path).Replace('\\','/');
            var subtitle=new Label(relPath){tooltip="Source JSON file: "+selected.Path};subtitle.AddToClassList("studio-subtitle");titles.Add(subtitle);
            if(selected==Workspace.Sequence)
            {
                var changePresetBtn=StudioButton("Presets…","overview",OpenExperimentPresets,"quiet");
                changePresetBtn.name="open-experiment-presets";
                changePresetBtn.tooltip="Browse the 9 modality presets and ready-made sequence starters.";
                top.Add(changePresetBtn);
            }
            if(selected.SchemaId!="system" && selected.SchemaId!="sequence")top.Add(EditorPresetButton(selected));
            var jsonBtn=StudioButton("JSON","code",()=>{ RequireApplied(); jsonMode=true; BuildContent(); },"quiet");
            jsonBtn.name="open-json-editor";
            jsonBtn.tooltip="Inspect or edit the underlying lossless JSON document directly.";
            top.Add(jsonBtn);
            var toolsBtn=StudioButton("Tools","more",ShowEditorTools,"quiet");
            toolsBtn.tooltip="Open full schema tree, effective defaults, variations, or revert to saved disk state.";
            top.Add(toolsBtn);
            if(selected==Workspace.Sequence) BuildSequenceBuilder();
            else if(selected==Workspace.System) BuildSystemEditor();
            else BuildExperimentEditor();
            BuildStudioOverview(); UpdateStatus();
        }
        private void BuildConfigIdentity(VisualElement parent)
        {
            var identity=Row("config-identity");parent.Add(identity);
            var field=new TextField {name="config-title",value=selected.Root["title"]?.Type==JTokenType.String?selected.Root["title"].ToString():"",isDelayed=true};
            field.tooltip="Edit the human-readable experiment or paradigm title. The JSON file name is shown below.";field.textEdition.placeholder=ExperimentBlocks.Title(selected.Root as JObject,selected.Path);identity.Add(field);
            BindDelayedText(field,text=>StudioEdit(selected,root=>root["title"]=text,false));
            BindViewState(field,()=>RefreshBoundText(field,selected.Root["title"]?.ToString()));
            var notes=IconButton("file","Edit configuration notes",()=>{
                var dialog=OpenModal("Notes","Optional notes saved with this configuration.");
                var comments=new TextField {name="config-comments",value=selected.Root["comments"]?.ToString()??"",multiline=true,isDelayed=true};comments.style.minHeight=120;dialog.Add(comments);
                BindDelayedText(comments,text=>StudioEdit(selected,root=>root["comments"]=text,false));
                dialog.Add(StudioButton("Done","next",()=>{RequireApplied();CloseModal();},"primary"));
            });notes.name="config-notes";identity.Add(notes);
        }
        private JArray BuilderSteps => Workspace.Sequence.Root["sequences"] as JArray??new JArray();
        private JObject Block(int index) => index>=0 && index<BuilderSteps.Count?BuilderSteps[index] as JObject:null;
        private string BlockReference(JObject step) => (string)(step?["parameters"]?["configFile"]??step?["parameters"]?["design"]);
        private ConfigDocument BlockDocument(int index)
        {
            var step=Block(index); string reference=BlockReference(step); if(string.IsNullOrWhiteSpace(reference)) return null;
            try { return Workspace.Open(reference,ConfigSchema.ForScene((string)step["sceneName"])); } catch { return null; }
        }
        private void BuildSequenceBuilder()
        {
            var stats=Row("sequence-stats"); body.Add(stats);
            stats.Add(Pill(BuilderSteps.Count+(BuilderSteps.Count==1?" block":" blocks"),"accent"));
            var total=Pill(SequenceDuration()+" total");total.name="sequence-total-duration";stats.Add(total);
            var order=Pill(""); stats.Add(order); BindViewState(order,()=>order.text=ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"])?"Shuffled order":"Listed order");
            var repeats=Pill(""); stats.Add(repeats); BindViewState(repeats,()=>repeats.text=ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"],true)?"Repeats":"One pass");
            body.Add(BuildSequenceFlags());
            blockIndices.Clear(); blockIndices.AddRange(Enumerable.Range(0,BuilderSteps.Count));
            blockList=new ListView(blockIndices,156,()=>new VisualElement(),BindBlockCard) { selectionType=SelectionType.Single,reorderable=true,reorderMode=ListViewReorderMode.Animated,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight };
            blockList.AddToClassList("block-list"); body.Add(blockList);
            blockList.selectionChanged+=values=>{ FlushNumbers(); if(blockList.selectedIndex>=0) { activeBlock=blockList.selectedIndex; BuildStudioOverview(); UpdateStatus(); } };
            blockList.itemIndexChanged+=(from,to)=>{
                FlushNumbers();
                // The ListView reorders only its index list; mutate the original JSON array as one undoable edit.
                Workspace.Sequence.Edit(root=>ExperimentBlocks.Move(root,from,to)); activeBlock=to;
                root.schedule.Execute(()=>{ BuildContent(); BuildNavigation(); });
            };
            if(BuilderSteps.Count>0) blockList.SetSelectionWithoutNotify(new[]{Mathf.Clamp(activeBlock,0,BuilderSteps.Count-1)});
            if(BuilderSteps.Count==0) body.Add(new Label("Your sequence is empty. Add a config from the library to create the first block."));
            sequenceCompactHost=new VisualElement {name="sequence-compact-host"};
            sequenceCompactHost.style.display=DisplayStyle.None;
            body.Add(sequenceCompactHost);
            var add=Row("builder-add-row"); body.Add(add);
            var addBtn=StudioButton("Add block","plus",()=>ShowBlockLibrary(),"primary");
            addBtn.tooltip="Choose a stimulus configuration to append as a reusable sequence block.";
            add.Add(addBtn);
        }
        private void BindBlockCard(VisualElement holder,int index)
        {
            holder.Clear(); holder.AddToClassList("block-holder");
            JObject step=Block(index); if(step==null) { holder.Add(new Label("Invalid block · use All fields to repair it")); return; }
            var card=new VisualElement(); card.AddToClassList("block-card"); holder.Add(card);
            var heading=Row("block-heading"); card.Add(heading);
            var number=new Label((index+1).ToString("00")); number.AddToClassList("block-number"); heading.Add(number);
            string scene=(string)step["sceneName"]??"No scene"; heading.Add(new WorkbenchIcon(scene=="Swarm"?"swarm":scene=="Optomotor"?"settings":"motion"));
            var name=new Label(BlockCaption(step)); name.AddToClassList("block-name"); heading.Add(name);
            if(ForestFloorTreatment.LayoutIndex(scene)>=0)
            {
                var terrain=StudioButton(SceneCaption(scene),"settings",()=>ShowForestFloorTreatment(index),"quiet");
                terrain.name="edit-forest-floor";terrain.tooltip="Choose forest-floor layout and rugosity mode for this block.";heading.Add(terrain);
            }
            else { var sceneLabel=Pill(SceneCaption(scene));sceneLabel.tooltip="Unity scene: "+scene;heading.Add(sceneLabel); }
            heading.Add(IconButton("copy","Duplicate block",()=>DuplicateBlock(index)));
            heading.Add(IconButton("trash","Remove block",()=>RemoveBlock(index)));
            var doc=BlockDocument(index); JObject config=doc?.Root as JObject;
                var description=new Label(BlockDescription(step,config)); description.AddToClassList("block-description"); card.Add(description);
            var bottom=Row("block-bottom"); card.Add(bottom);
            bottom.Add(Pill(ExperimentBlocks.Time(ExperimentBlocks.EffectiveDuration(config,ExperimentBlocks.Number(step["duration"])))));
            if(ExperimentBlocks.Phased(config)) bottom.Add(Pill("Phase timeline","muted-pill"));
            if(ExperimentBlocks.Flag(step["autoTrim"])) bottom.Add(Pill("Auto-trim ON","accent"));
            var reference=new Label(BlockReference(step)??"Choose a config"); reference.AddToClassList("block-reference"); bottom.Add(reference);
            bottom.Add(StudioButton("Edit config","settings",()=>EditBlock(index),"quiet"));
            bottom.Add(IconButton("file","Replace config",()=>ShowBlockLibrary(index)));
            card.RegisterCallback<PointerDownEvent>(e=>{ FlushNumbers(); activeBlock=index; BuildStudioOverview(); UpdateStatus(); });
        }
        public void AddPresetBlock(ExperimentPreset preset,string scene=null,int? replace=null)
        {
            RequireApplied();
            Workspace.Sequence.Edit(root=>{
                if(!(root["sequences"] is JArray)) root["sequences"]=new JArray();
                var steps=(JArray)root["sequences"];
                if(replace.HasValue)
                {
                    var step=steps[replace.Value] as JObject??throw new ArgumentException("Block must be an object.");
                    // Retain all tuning and extensions while changing only the selected scene/reference.
                    ForestFloorTreatment.ReplaceExperiment(step,preset,scene??preset.Scene);
                    var parameters=step["parameters"] as JObject;
                    if(parameters==null) { step["parameters"]=new JObject(); parameters=(JObject)step["parameters"]; }
                    string key=preset.Schema=="dynamic-choice"?"design":"configFile";
                    parameters.Remove(key=="design"?"configFile":"design"); parameters[key]=preset.Reference;
                }
                else steps.Add(ExperimentBlocks.NewBlock(preset,scene));
            });
            activeBlock=replace??BuilderSteps.Count-1; CloseModal(); Select(Workspace.Sequence);
        }
        public void ReorderBlock(int from,int to) { Workspace.Sequence.Edit(root=>ExperimentBlocks.Move(root,from,to)); activeBlock=to; BuildContent(); }
        public void DuplicateBlock(int index)
        { activeBlock=index+1; StudioEdit(Workspace.Sequence,root=>ExperimentBlocks.Steps(root).Insert(index+1,ExperimentBlocks.Steps(root)[index].DeepClone())); }
        public void RemoveBlock(int index)
        { activeBlock=Math.Max(0,Math.Min(index,BuilderSteps.Count-2)); StudioEdit(Workspace.Sequence,root=>ExperimentBlocks.Steps(root).RemoveAt(index)); }
        private void EditBlock(int index)
        { var doc=BlockDocument(index); if(doc==null) throw new IOException("Choose a readable configuration for this block."); activeBlock=index; Select(doc); }
        private void StudioEdit(ConfigDocument doc,Action<JToken> change,bool rebuild=true)
        {
            if(rebuild) FlushNumbers();
            // Capture before changing the document: summaries and rig headings may change.
            var state=rebuild?WorkbenchViewState.Capture(root):null;
            doc.Edit(change);
            if(rebuild)
            {
                // A delayed field commits during the next control's pointer-down.
                // Keep that control alive through pointer-up so its click still runs.
                if(IsEditPointerHeld())DeferPointerEditRebuild();
                else RebuildEditedView(state);
            }
            else { RefreshStudioValues(); UpdateStatus(); }
        }
        private bool editPointerHeld;
        private bool editPointerUsesMouse;
        private int editPointerDownFrame=-1;
        private int pendingPointerGeneration;
        private ConfigDocument pendingPointerSelection;
        private IVisualElementScheduledItem pendingPointerRebuild;
        private IVisualElementScheduledItem pendingBlockRefresh;
        private ListView pendingBlockRefreshList;
        private int pendingBlockRefreshGeneration;
        private ConfigDocument pendingBlockRefreshSelection;
        private void InstallEditPointerTracking()
        {
            root.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0)return;
                editPointerHeld=true;editPointerUsesMouse=e.pointerType==UnityEngine.UIElements.PointerType.mouse;editPointerDownFrame=Time.frameCount;
            },TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>{if(e.button==0)editPointerHeld=false;},TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_=>editPointerHeld=false,TrickleDown.TrickleDown);
        }
        private bool IsEditPointerHeld()
        {
            // Captured ListView/button releases need not reach the root callback.
            // Read physical state on a later frame; never change input device state.
            if(editPointerHeld&&editPointerUsesMouse&&Time.frameCount>editPointerDownFrame)
            {
                var mouse=UnityEngine.InputSystem.Mouse.current;
                if(mouse!=null&&!mouse.leftButton.isPressed)editPointerHeld=false;
            }
            return editPointerHeld;
        }
        private void RebuildEditedView(WorkbenchViewState state)
        {
            BuildNavigation();BuildContent();
            int version=viewGeneration;state.Restore(root,()=>version==viewGeneration);
        }
        private void DeferPointerEditRebuild()
        {
            if(pendingPointerRebuild!=null&&pendingPointerGeneration==viewGeneration&&pendingPointerSelection==selected)return;
            pendingPointerRebuild?.Pause();pendingPointerGeneration=viewGeneration;pendingPointerSelection=selected;
            pendingPointerRebuild=root.schedule.Execute(()=>{
                if(!isActiveAndEnabled||preparing||root.panel==null||pendingPointerGeneration!=viewGeneration||pendingPointerSelection!=selected)
                {pendingPointerRebuild?.Pause();pendingPointerRebuild=null;return;}
                if(IsEditPointerHeld())return;
                pendingPointerRebuild.Pause();pendingPointerRebuild=null;
                // The clicked control may have opened a foldout or moved focus.
                // Preserve its completed action, rather than the pre-blur state.
                RebuildEditedView(WorkbenchViewState.Capture(root));
            }).Every(1);
        }
        private void ScheduleBlockItemsRefresh()
        {
            var list=blockList;if(list==null)return;
            if(pendingBlockRefresh!=null&&pendingBlockRefreshList==list&&pendingBlockRefreshGeneration==viewGeneration&&pendingBlockRefreshSelection==selected)return;
            pendingBlockRefresh?.Pause();pendingBlockRefreshList=list;
            pendingBlockRefreshGeneration=viewGeneration;pendingBlockRefreshSelection=selected;
            pendingBlockRefresh=root.schedule.Execute(()=>{
                if(!isActiveAndEnabled||preparing||root.panel==null||pendingBlockRefreshGeneration!=viewGeneration||pendingBlockRefreshSelection!=selected||blockList!=list)
                {pendingBlockRefresh?.Pause();pendingBlockRefresh=null;return;}
                if(IsEditPointerHeld())return;
                pendingBlockRefresh.Pause();pendingBlockRefresh=null;list.RefreshItems();
            }).Every(1);
        }
        private Toggle StateSwitch(bool value,Action<bool> changed,string name=null)
        {
            var toggle=new Toggle { name=name }; toggle.AddToClassList("studio-switch"); toggle.SetValueWithoutNotify(value);
            toggle.EnableInClassList("is-on",value);
            var input=toggle.Q(className:"unity-toggle__input");
            if(input!=null && input.Q(className:"switch-track")==null)
            {
                var track=new VisualElement { pickingMode=PickingMode.Ignore }; track.AddToClassList("switch-track");
                var knob=new VisualElement { pickingMode=PickingMode.Ignore }; knob.AddToClassList("switch-knob");
                track.Add(knob); input.Insert(0,track);
            }
            toggle.RegisterValueChangedCallback(e=>{ if(e.target!=toggle)return; toggle.EnableInClassList("is-on",e.newValue); Guard(()=>{FlushEditorDrafts();FlushNumbers();changed(e.newValue);}); }); return toggle;
        }
        private string SequenceDuration()
        {
            double total=0;
            var cache=new Dictionary<string,JObject>();
            foreach(var step in BuilderSteps.OfType<JObject>())
            {
                string reference=BlockReference(step)??"";
                if(!cache.TryGetValue(reference,out JObject config))
                { string full=Path.GetFullPath(ExperimentConfigFiles.Resolve(reference)); config=Workspace.Documents.FirstOrDefault(d=>d.Path==full)?.Root as JObject; cache[reference]=config; }
                total+=ExperimentBlocks.EffectiveDuration(config,ExperimentBlocks.Number(step["duration"]));
            }
            return ExperimentBlocks.Time(total);
        }
        private void PopulateSelectedBlockControls(VisualElement container,JObject step,int blockIndex)
        {
            var config=BlockDocument(blockIndex)?.Root as JObject;
            container.Add(new Label(BlockDescription(step,config)));
            if(ExperimentBlocks.Phased(config)) container.Add(new Label("Its phase timeline owns run timing. The outer duration is retained as a fallback."));
            var sceneChoices=ScenesFor(ConfigSchema.ForScene((string)step["sceneName"]));
            string scene=(string)step["sceneName"]??"Choice"; if(!sceneChoices.Contains(scene)) sceneChoices.Add(scene);
            var dropdown=new DropdownField("Environment",sceneChoices,Math.Max(0,sceneChoices.IndexOf(scene))) { name="selected-block-scene", tooltip="Unity world scene used for this block. Its linked stimulus file controls objects, sky, and motion." };
            dropdown.formatSelectedValueCallback=SceneOptionCaption;dropdown.formatListItemCallback=SceneCaption;container.Add(dropdown);
            dropdown.RegisterValueChangedCallback(e=>StudioEdit(Workspace.Sequence,r=>ForestFloorTreatment.ChangeScene((JObject)r["sequences"][blockIndex],config,e.newValue)));
            var schema=(JObject)Workspace.Schemas.Get("sequence")["properties"]["sequences"]["items"];
            foreach(string key in new[]{"title","comments","group","duration","gain","autoTrim","reloadScene"})
            {
                var control=Setting(Workspace.Sequence,new[]{"sequences",blockIndex.ToString(),key},ConfigSchema.Child(schema,key),step,schema);
                if(key=="duration" && ExperimentBlocks.Phased(config)) control.SetEnabled(false);
                container.Add(control);
            }
            var editStimBtn=StudioButton("Edit stimulus","settings",()=>EditBlock(blockIndex),"primary");
            editStimBtn.tooltip="Open this block's stimulus file in Stimulus Studio.";
            container.Add(editStimBtn);
            if(BlockDocument(blockIndex) is ConfigDocument document)container.Add(EditorPresetButton(document));
            var replaceBtn=StudioButton("Choose another config","file",()=>ShowBlockLibrary(blockIndex));
            replaceBtn.tooltip="Point this sequence block at a different stimulus JSON file while keeping its duration and gain.";
            container.Add(replaceBtn);
            var copyBtn=StudioButton("Make an independent copy","copy",()=>ShowVariation(blockIndex));
            copyBtn.tooltip="Save a dedicated copy of this block's stimulus JSON so edits do not affect other blocks.";
            container.Add(copyBtn);
            var allFieldsBtn=StudioButton("All block settings","settings",()=>{ advancedMode=true; path.Clear(); path.AddRange(new[]{"sequences",blockIndex.ToString()}); BuildContent(); },"quiet");
            allFieldsBtn.tooltip="Inspect all raw JSON properties on this sequence block.";
            container.Add(allFieldsBtn);
        }
        private void BuildStudioOverview()
        {
            if(advancedMode || jsonMode || metadataMode || path.Count>0) return;
            inspector.Clear();
            bool compactSequence=selected==Workspace.Sequence && (root.ClassListContains("compact-layout") || (root.resolvedStyle.width>0 && root.resolvedStyle.width<1440f));
            if(sequenceCompactHost!=null)
            {
                sequenceCompactHost.Clear();
                if(compactSequence && Block(activeBlock) is JObject compactStep)
                {
                    sequenceCompactHost.style.display=DisplayStyle.Flex;
                    const string compactKey="sequence-compact-inspector";
                    var drawer=new Foldout {
                        name=compactKey,
                        text="Selected block "+(activeBlock+1).ToString("00")+" · "+BlockCaption(compactStep)+" — Duration, gain & auto-trim",
                        value=expandedSections.Contains(compactKey)
                    };
                    drawer.AddToClassList("sequence-compact-inspector");
                    drawer.RegisterValueChangedCallback(e=>{ if(e.target!=drawer)return; if(e.newValue)expandedSections.Add(compactKey); else expandedSections.Remove(compactKey); });
                    var drawerScroll=new ScrollView { horizontalScrollerVisibility=ScrollerVisibility.Hidden };
                    drawerScroll.style.maxHeight=210;
                    var grid=Row(); grid.style.flexWrap=Wrap.Wrap; drawerScroll.Add(grid);
                    drawer.Add(drawerScroll);
                    PopulateSelectedBlockControls(grid,compactStep,activeBlock);
                    sequenceCompactHost.Add(drawer);
                }
                else sequenceCompactHost.style.display=DisplayStyle.None;
            }
            if(compactSequence) return;
            inspector.Add(new Label("RUN OVERVIEW") { name="overview-title" });
            var big=new Label(SequenceDuration()); big.AddToClassList("overview-duration"); inspector.Add(big);
            inspector.Add(new Label(BuilderSteps.Count+" blocks · "+(Workspace.System.Root["configs"] as JArray)?.Count+" VR rigs"));
            var loopSummary=Pill("","accent");inspector.Add(loopSummary);BindViewState(loopSummary,()=>loopSummary.text=ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"],true)?"LOOP ON · repeating":"ONE PASS");
            if(selected==Workspace.Sequence && Block(activeBlock) is JObject step)
            {
                inspector.Add(new Label("SELECTED BLOCK "+(activeBlock+1).ToString("00")));
                inspector.Add(new Label(BlockCaption(step)) { name="selected-block-title" });
                PopulateSelectedBlockControls(inspector,step,activeBlock);
            }
            else if(selected!=Workspace.System)
            {
                var payload=EditingPayload(); inspector.Add(new Label("CURRENT CONFIG"));
                bool off=ExperimentBlocks.Phased((JObject)selected.Root) && (!(selected.Root[activePhase] is JObject) || !ExperimentBlocks.Flag(payload["enabled"],activePhase=="stimulus"));
                if(off) inspector.Add(Pill(Pretty(activePhase)+" OFF","muted-pill"));
                inspector.Add(new Label(off?"Saved settings are inactive for this phase.":ExperimentBlocks.Describe(payload)) { name="config-effects" });
                int uses=BuilderSteps.OfType<JObject>().Count(s=>!string.IsNullOrEmpty(BlockReference(s)) && Path.GetFullPath(ExperimentConfigFiles.Resolve(BlockReference(s)))==selected.Path);
                inspector.Add(Pill(uses>1?"SHARED · used by "+uses+" blocks":uses==1?"Used by 1 block":"Not in this sequence",uses>1?"warm-pill":null));
                if(uses>1) inspector.Add(new Label("Edits here affect every block using this file. Make a variation to change only one."));
                inspector.Add(StudioButton("Back to sequence","sequence",()=>Select(Workspace.Sequence)));
            }
            else
            {
                inspector.Add(new Label("SYSTEM OUTPUT"));
                var rigs=(Workspace.System.Root["configs"] as JArray??new JArray()).OfType<JObject>().ToList();
                foreach(var mode in rigs.GroupBy(RigMode)) inspector.Add(Pill(mode.Key+" · "+mode.Count()+" rigs","accent"));
                inspector.Add(new Label(SystemSyncSummary()) { name="system-sync" });
                inspector.Add(new Label(SystemDisplaySummary()) { name="system-display" });
                inspector.Add(Pill("Telemetry "+(ExperimentBlocks.Flag(Workspace.System.Root["telemetry"]?["enabled"],true)?"ON":"OFF")));
                inspector.Add(Pill("Overview camera "+(ExperimentBlocks.Flag(Workspace.System.Root["overheadCamera"]?["enabled"],true)?"ON":"OFF")));
            }
            var health=new VisualElement(); health.AddToClassList("health-card"); inspector.Add(health); health.Add(new Label("CONFIGURATION CHECK")); summary=new Label(); health.Add(summary);
        }
        private string SystemSyncSummary()
        { int sync=(int)ExperimentBlocks.Number(Workspace.System.Root["vSyncCount"]); return sync>0?"vSync /"+sync+" · software FPS target overridden":"Software FPS target: "+(Workspace.System.Root["targetFrameRate"]?.ToString()??"60"); }
        private string SystemDisplaySummary()
        {
            var counts=new Dictionary<int,int>();
            foreach(var rig in DesktopApparatusProfile.Rigs(Workspace.System.Root)) {
                if(MonitorCalibrationProfile.Enabled(rig))foreach(var face in MonitorCalibrationProfile.Faces(rig)) {
                    int display=DesktopApparatusProfile.Integer(face["targetDisplay"],0);counts[display]=(counts.TryGetValue(display,out var n)?n:0)+1;
                } else {int display=ApparatusOutputDisplay(rig);counts[display]=(counts.TryGetValue(display,out var n)?n:0)+(rig["displayOrder"]?.ToString()??"").Length;}
            }
            if(counts.Count==0)return "Display "+(ApparatusDisplayFallback+1)+" · no configured camera faces";
            return string.Join("\n",counts.OrderBy(p=>p.Key).Select(p=>"Display "+(p.Key+1)+" · "+p.Value+" configured camera faces"));
        }
        private List<string> ScenesFor(string schema)
        {
            if(schema=="swarm")schema="kannadi";
            var list=new List<string>(); for(int i=0;i<SceneManager.sceneCountInBuildSettings;i++) { string name=Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)); if(name!="ControlScene" && name!="ReplayScene" && name!="Swarm" && ConfigSchema.ForScene(name)==schema) list.Add(name); }
            if(list.Count==0) list.Add(schema=="swarm"?"Kannadi":schema=="kannadi"?"Kannadi":schema=="optomotor"?"Optomotor":schema=="dynamic-choice"?"Choice_desync":"Choice"); return list;
        }
        private VisualElement OpenModal(string title,string subtitle)
        {
            CloseModal(); modal=new VisualElement(); modal.AddToClassList("modal-shade"); root.Add(modal);
            var dialog=new VisualElement(); dialog.AddToClassList("studio-dialog"); modal.Add(dialog);
            bool trace=Environment.GetCommandLineArgs().Contains("--trace-workbench-keyboard");
            string Identity(VisualElement element)=>element==null?"none":element.GetType().Name+"/"+element.name;
            void Trace(string text)
            {
                if(trace)Debug.Log("[Workbench keyboard] frame="+Time.frameCount+" "+text+" focus="+Identity(root.panel?.focusController.focusedElement as VisualElement));
            }
            void MoveFocus(bool backward)
            {
                var controls=dialog.Query<VisualElement>().ToList().Where(element=>element.focusable&&element.enabledInHierarchy&&element.resolvedStyle.display!=DisplayStyle.None&&
                    (element is Button || element is TextField || element is IntegerField || element is DropdownField || element is Toggle || element is Slider)).ToList();
                if(controls.Count==0)return;
                var focused=root.panel?.focusController.focusedElement as VisualElement;
                int index=controls.FindIndex(element=>element==focused || focused!=null&&element.Contains(focused));
                int next=index<0?(backward?controls.Count-1:0):(index+(backward?-1:1)+controls.Count)%controls.Count;
                controls[next].Focus();Trace("modal move "+(backward?"previous":"next"));
            }
            // Unity 6's InputForUI sends both a Tab KeyDown and a separate
            // Next/Previous navigation event. Give only navigation ownership of
            // the move. Register on the document so a stale background target
            // cannot bypass the modal's focus trap.
            modalTabKey=evt=>{
                Trace("KeyDown "+evt.keyCode+" target="+Identity(evt.target as VisualElement));
                if(evt.keyCode!=KeyCode.Tab)return;
                root.panel?.focusController.IgnoreEvent(evt);evt.StopPropagation();
            };
            modalTabNavigation=evt=>{
                Trace("Navigation "+evt.direction+" target="+Identity(evt.target as VisualElement));
                if(evt.direction!=NavigationMoveEvent.Direction.Next&&evt.direction!=NavigationMoveEvent.Direction.Previous)return;
                root.panel?.focusController.IgnoreEvent(evt);evt.StopPropagation();MoveFocus(evt.direction==NavigationMoveEvent.Direction.Previous);
            };
            root.RegisterCallback(modalTabKey,TrickleDown.TrickleDown);root.RegisterCallback(modalTabNavigation,TrickleDown.TrickleDown);
            if(trace)
            {
                modalFocusInTrace=evt=>Trace("FocusIn target="+Identity(evt.target as VisualElement));
                modalFocusOutTrace=evt=>Trace("FocusOut target="+Identity(evt.target as VisualElement));
                root.RegisterCallback(modalFocusInTrace,TrickleDown.TrickleDown);root.RegisterCallback(modalFocusOutTrace,TrickleDown.TrickleDown);
            }
            var head=Row(); dialog.Add(head); var text=new Label(title); text.AddToClassList("title"); head.Add(text); text.style.flexGrow=1;
            modalTitle=title; modalSubtitle=subtitle;
            var close=Button("Close",CloseModal,"quiet");head.Add(close);dialog.Add(new Label(subtitle));close.schedule.Execute(()=>close.Focus());return dialog;
        }
        private void CloseModal()
        {
            if(root!=null)
            {
                if(modalTabKey!=null)root.UnregisterCallback(modalTabKey,TrickleDown.TrickleDown);
                if(modalTabNavigation!=null)root.UnregisterCallback(modalTabNavigation,TrickleDown.TrickleDown);
                if(modalFocusInTrace!=null)root.UnregisterCallback(modalFocusInTrace,TrickleDown.TrickleDown);
                if(modalFocusOutTrace!=null)root.UnregisterCallback(modalFocusOutTrace,TrickleDown.TrickleDown);
            }
            modalTabKey=null;modalTabNavigation=null;modalFocusInTrace=null;modalFocusOutTrace=null;
            modalTitle=null;modalSubtitle=null;
            modal?.RemoveFromHierarchy();modal=null;ScheduleKeyboardFocus();
            if(topicSetupDirty){topicSetupDirty=false;RefreshTopicViews();}
        }
        private Button EditorPresetButton(ConfigDocument doc)
        {
            string key=ExperimentPresetLibrary.Reference(RuntimePaths.ConfigRoot,doc.Path);
            try { return PresetMembershipButton(key,ExperimentPresetLibrary.Read(RuntimePaths.ConfigRoot).Contains(key),BuildContent); }
            catch(Exception error)
            {
                var unavailable=StudioButton("Presets unavailable","file",()=>ShowExperimentLibrary(null,true),"quiet");
                unavailable.tooltip=error.GetBaseException().Message;return unavailable;
            }
        }

        private Button PresetMembershipButton(string reference,bool saved,Action refresh)
        {
            var button=StudioButton(saved?"Remove from presets":"Add to presets",saved?null:"plus",()=>{
                ExperimentPresetLibrary.SetSaved(RuntimePaths.ConfigRoot,reference,!saved);
                refresh();
            },"quiet");
            button.name=saved?"remove-experiment-preset":"add-experiment-preset";
            button.tooltip=saved?"Remove this reference from your preset list. The file and its sequence blocks are kept."
                :"Save a reference to this experiment in the current profile.";
            return button;
        }

        private void ShowBlockLibrary(int? replace=null) => ShowExperimentLibrary(replace,false);

        private void ShowExperimentLibrary(int? replace,bool savedOnly)
        {
            RequireApplied();
            string root=RuntimePaths.ConfigRoot;
            var saved=ExperimentPresetLibrary.Read(root);
            var presets=ExperimentBlocks.Catalog(root);
            var byReference=presets.ToDictionary(p=>p.Reference,ExperimentPresetLibrary.Comparer);
            // Saved references may point outside the profile or into the on-demand archive.
            foreach(string reference in saved.Where(r=>!byReference.ContainsKey(r)))
            {
                ExperimentPreset item;
                try
                {
                    item=ExperimentBlocks.Read(reference,Path.Combine(root,reference));
                    if(item.Schema=="system" || item.Schema=="sequence")throw new InvalidDataException("This file is no longer an individual experiment.");
                }
                catch(Exception error)
                {
                    item=new ExperimentPreset {Reference=reference,Title=ExperimentBlocks.Title(reference),
                        Category="Unavailable",LoadError=error.GetBaseException().Message};
                }
                byReference.Add(reference,item);presets.Add(item);
            }
            foreach(var preset in presets.Where(p=>p.LoadError==null))
            {
                string full=Path.GetFullPath(ExperimentConfigFiles.Resolve(preset.Reference));
                var edited=Workspace.Documents.FirstOrDefault(d=>ExperimentPresetLibrary.Comparer.Equals(d.Path,full));
                if(edited!=null) preset.Config=(JObject)edited.Root.DeepClone();
            }
            const string myPresets="My presets";
            var dialog=OpenModal(replace.HasValue?"Choose a new config":savedOnly?myPresets:"Add an experiment block","Choose an experiment to use in the sequence.");
            var controls=Row(); dialog.Add(controls);
            var find=new TextField("Search") { name="preset-search" }; find.style.flexGrow=1; controls.Add(find);
            var category=new DropdownField(new List<string>{"All",myPresets,"Flight","Swarm","Walking","Optomotor","Choice","Terrain","Dynamic choice","Custom","Archive"},savedOnly?1:0);
            category.name="preset-category";controls.Add(category);
            var layout=Row("library-layout"); dialog.Add(layout); var visible=new List<ExperimentPreset>(); ExperimentPreset chosen=null;
            var preview=new ScrollView(); preview.AddToClassList("library-preview");
            var scenes=new DropdownField("Environment",ScenesFor("choice"),0); scenes.name="preset-scene";
            var insert=StudioButton(replace.HasValue?"Use this config":"Add block","plus",()=>{ if(chosen!=null) AddPresetBlock(chosen,scenes.value,replace); },"primary"); insert.name="insert-preset"; insert.SetEnabled(false);
            var list=new ListView(visible,82,()=>new VisualElement(),(view,index)=>{
                view.Clear(); var p=visible[index]; view.AddToClassList("preset-card"); var line=Row(); view.Add(line); line.Add(new WorkbenchIcon(p.Schema=="swarm"?"swarm":p.Category=="Flight"?"motion":"file")); line.Add(new Label(p.Title)); line.Add(Pill(p.Category));
                line.Q<Label>().AddToClassList("preset-name");
                var location=new Label(p.Reference); location.AddToClassList("key-hint"); view.Add(location);
            }) { selectionType=SelectionType.Single,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight };
            list.name="preset-list"; list.AddToClassList("preset-list"); layout.Add(list); layout.Add(preview);
            string Key(ExperimentPreset p) => ExperimentPresetLibrary.Reference(root,p.Reference);
            void UpdateList()
            {
                visible.Clear();
                visible.AddRange(presets.Where(p=>(category.value==myPresets?saved.Contains(Key(p)):
                    category.value=="All"||p.Category==category.value)
                    && (p.Reference+" "+p.Title+" "+p.Description).IndexOf(find.value??"",StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderBy(p=>p.Title).ThenBy(p=>p.Reference));
                chosen=null;list.ClearSelection();list.Rebuild();preview.Clear();insert.SetEnabled(false);
                if(category.value==myPresets && saved.Count==0)
                    preview.Add(new Label("Choose Add to presets on an experiment, or browse for its JSON file."));
            }
            void SelectReference(string key)
            {
                int index=visible.FindIndex(p=>ExperimentPresetLibrary.Comparer.Equals(Key(p),key));
                if(index>=0){list.SetSelection(index);list.ScrollToItem(index);}
            }
            bool archivesLoaded=false;
            find.RegisterValueChangedCallback(_=>UpdateList()); category.RegisterValueChangedCallback(_=>{
                if(category.value=="Archive" && !archivesLoaded)
                {
                    foreach(var item in ExperimentBlocks.Catalog(root,true).Where(p=>p.Category=="Archive"))
                    {
                        if(byReference.TryGetValue(item.Reference,out var existing))existing.Category="Archive";
                        else {byReference.Add(item.Reference,item);presets.Add(item);}
                    }
                    archivesLoaded=true;
                }
                UpdateList();
            });
            list.selectionChanged+=values=>{
                chosen=values.OfType<ExperimentPreset>().FirstOrDefault();preview.Clear();insert.SetEnabled(false);if(chosen==null)return;
                string key=Key(chosen);
                preview.Add(new Label(chosen.Title) {name="preset-title"});preview.Add(new Label(chosen.Reference));
                preview.Add(PresetMembershipButton(key,saved.Contains(key),()=>{
                    saved=ExperimentPresetLibrary.Read(root);
                    if(!saved.Contains(key) && chosen.LoadError!=null)
                    {presets.Remove(chosen);byReference.Remove(key);}
                    UpdateList();SelectReference(key);BuildContent();
                }));
                if(chosen.LoadError!=null){preview.Add(new Label(chosen.LoadError));return;}
                preview.Add(Pill(chosen.Schema));preview.Add(new Label(chosen.Description));
                preview.Add(new Label(ExperimentBlocks.Time(chosen.Duration)+" suggested duration"));
                var choices=ScenesFor(chosen.Schema); if(!choices.Contains(chosen.Scene)) choices.Add(chosen.Scene); scenes.choices=choices; scenes.SetValueWithoutNotify(chosen.Scene); preview.Add(scenes);
                if(ExperimentBlocks.Phased(chosen.Config)) foreach(string phase in new[]{"preStimulus","stimulus","postStimulus"}) if(chosen.Config[phase] is JObject obj) preview.Add(Pill(Pretty(phase)+" · "+(ExperimentBlocks.Flag(obj["enabled"],phase=="stimulus")?ExperimentBlocks.Time(ExperimentBlocks.Number(obj["durationSeconds"])):"OFF")));
                insert.SetEnabled(true);
            };
            var custom=Row(); dialog.Add(custom); var source=new TextField("Custom path") { name="custom-preset-path" }; source.style.flexGrow=1; custom.Add(source);
            void LoadCustomBlock(string reference)
            {
                string full=ExperimentConfigFiles.Resolve(reference);
                string key=ExperimentPresetLibrary.Reference(root,full);
                var preset=ExperimentBlocks.Read(Path.IsPathRooted(key)?reference:key,full);
                if(preset.Schema=="system"||preset.Schema=="sequence")throw new ArgumentException("Choose an individual experiment config.");
                if(byReference.TryGetValue(key,out var existing))presets.Remove(existing);
                byReference[key]=preset;presets.Add(preset);
                category.SetValueWithoutNotify("All");find.SetValueWithoutNotify("");UpdateList();SelectReference(key);
            }
            custom.Add(StudioButton("Load custom path","file",()=>LoadCustomBlock(source.value)));
            custom.Add(StudioButton("Browse JSON…","file",()=>BrowseFile("Open experiment block","json",path=>{
                source.SetValueWithoutNotify(path);
                LoadCustomBlock(path);
            }),"quiet"));
            custom.Add(insert);source.tooltip="Experiment JSON in the active Config folder, or an absolute path.";
            UpdateList();
        }
        private bool nativeFilePickerPending;
        private async void BrowseFile(string title,string extension,Action<string> accept)
        {
            if(nativeFilePickerPending||libraryPicker!=null)return;
            var originalModal=modal;
            var originalDocument=selected;
            int originalView=viewGeneration;
            nativeFilePickerPending=true;
            try
            {
                string chosen=await ReplayFolderPicker.ChooseFileAsync(title,RuntimePaths.ConfigRoot,extension);
                if(string.IsNullOrEmpty(chosen)||this==null||!isActiveAndEnabled||
                    modal!=originalModal||selected!=originalDocument||viewGeneration!=originalView)return;
                if(!string.IsNullOrEmpty(extension)&&!string.Equals(Path.GetExtension(chosen),"."+extension,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose a ."+extension+" file.");
                Guard(()=>{RequireApplied();accept(chosen);});
            }
            catch(Exception error)
            {
                if(this!=null&&isActiveAndEnabled)UpdateStatus(error.GetBaseException().Message);
            }
            finally {nativeFilePickerPending=false;}
        }

        private void OpenConfiguration(string role,string path)
        {
            if(role=="sequence"||role=="system")
            {
                Workspace.SelectPrimary(role,path);
                CloseModal();
                Select(role=="sequence"?Workspace.Sequence:Workspace.System);
            }
            else
            {
                var document=Workspace.Open(path,role);
                CloseModal();
                Select(document);
            }
        }

        private void ShowOpenFile()
        {
            RequireApplied();
            var dialog=OpenModal("Open configuration","Choose the configuration type, then select its JSON file.");
            dialog.AddToClassList("small-dialog");
            var role=new DropdownField("Configuration type",new List<string>{"sequence","system","choice","swarm","kannadi","optomotor","dynamic-choice","rugosity"},0);
            dialog.Add(role);
            var folder=new Label(RuntimePaths.ConfigRoot) { tooltip="The file browser starts in this configuration folder." };
            folder.name="open-config-directory"; folder.AddToClassList("studio-subtitle"); dialog.Add(folder);
            dialog.Add(StudioButton("Browse JSON…","file",()=>{
                string type=role.value;
                BrowseFile("Open "+type+" configuration","json",path=>OpenConfiguration(type,path));
            },"primary"));
        }
        private void ShowVariation(int? block)
        {
            RequireApplied(); var doc=block.HasValue?BlockDocument(block.Value):selected; if(doc==null) throw new IOException("Configuration is unavailable.");
            var dialog=OpenModal("Create a variation","The complete JSON is copied. Other blocks keep their original config.");dialog.AddToClassList("small-dialog");
            var destination=new TextField("New path") { value="UserConfigs/"+Path.GetFileNameWithoutExtension(doc.Path)+"-variation.json" }; dialog.Add(destination);
            dialog.Add(StudioButton("Create variation","copy",()=>{
                string target=Path.IsPathRooted(destination.value)?destination.value:Path.Combine(RuntimePaths.ConfigRoot,destination.value);
                if(File.Exists(target)) throw new IOException("Choose a new filename; this one already exists.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))); File.WriteAllText(target,doc.Root.ToString(Formatting.Indented)+"\n");
                if(block.HasValue) { string reference=Path.IsPathRooted(destination.value)?target:destination.value.Replace('\\','/'); var preset=ExperimentBlocks.Read(reference,target); AddPresetBlock(preset,(string)Block(block.Value)["sceneName"],block); EditBlock(block.Value); }
                else { var copy=Workspace.Open(target,doc.SchemaId); if(doc.SchemaId=="system" || doc.SchemaId=="sequence") Workspace.SelectPrimary(doc.SchemaId,target); CloseModal(); Select(copy); }
            },"primary"));
        }
    }
}
