using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>Scene-owned setup UI. No Update, panel, file polling or form binding during experiments.</summary>
    public sealed partial class ConfigWorkbench : MonoBehaviour
    {
        public static ConfigWorkbench Instance { get; private set; }
        public static bool IsOpen => Instance!=null && Instance.isActiveAndEnabled;
        public static bool ForceSetup => Environment.GetCommandLineArgs().Contains("-configure")
#if UNITY_EDITOR
            || UnityEditor.SessionState.GetBool("ConfigWorkbench.Preview",false)
#endif
            ;
        public ConfigWorkspace Workspace { get; private set; }
        public UIDocument Document { get; private set; }
        private PanelSettings panel;
        private ConfigDocument selected;
        private readonly List<string> path=new List<string>();
        private VisualElement root,side,body,inspector;
        private Label status,summary,breadcrumb;
        private ListView fields;
        private TextField search,raw;
        private Toggle omitted,inapplicable;
        private Button save,start,undo,redo;
        private VisualElement footerRunTarget;
        private Label footerRunTargetLabel,footerRunTargetTitle;
        private ExperimentStage currentStage=ExperimentStage.Steps;
        private string presetGalleryCategory="9 Modalities",presetGallerySearch="";
        private bool jsonMode,rawPending,metadataMode,homeMode=true,experimentIndexMode;

        internal WorkbenchArea CurrentArea =>
            replayLibraryMode ? WorkbenchArea.Recordings :
            homeMode ? WorkbenchArea.Run :
            selected == Workspace?.System ? WorkbenchArea.RigSetup :
            WorkbenchArea.Experiment;
        internal ExperimentStage CurrentStage => currentStage;
        internal int ActiveStepIndex => ProtocolSelectionModel.Clamp(activeBlock, BuilderSteps.Count);
        internal Button SaveButton => save;
        internal Button StartButton => start;
        internal Button UndoButton => undo;
        internal Button RedoButton => redo;

        internal void OpenRun() => ShowSessionHome();
        internal void OpenExperimentPresets()
        {
            RequireApplied(); CloseModal(); LeaveRecordingLibrary();
            selected = Workspace.Sequence; path.Clear();
            homeMode = false; experimentIndexMode = true; currentStage = ExperimentStage.Presets;
            metadataMode = jsonMode = advancedMode = false; filter = "";
            BuildNavigation(); BuildContent();
        }
        internal void OpenSequenceSteps() => Select(Workspace.Sequence);
        internal void OpenStepDetails(int stepIndex) => EditBlock(ProtocolSelectionModel.Clamp(stepIndex, BuilderSteps.Count));
        internal void OpenRecordings() => ShowRecordingLibrary();
        internal void OpenRigSetup() => Select(Workspace.System);
        internal void LoadExperimentPreset(ExperimentStarterEntry entry, bool advanceToSteps = true)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            RequireApplied(); CloseModal(); LeaveRecordingLibrary();
            Workspace.SelectPrimary("sequence", entry.SequencePath);
            activeBlock = 0; selected = Workspace.Sequence; path.Clear();
            homeMode = false;
            experimentIndexMode = !advanceToSteps;
            currentStage = advanceToSteps ? ExperimentStage.Steps : ExperimentStage.Presets;
            metadataMode = jsonMode = advancedMode = false; filter = "";
            BuildNavigation(); BuildContent();
            UpdateStatus($"Loaded '{entry.Title}'. Review sequence steps or start when ready.");
        }
        private bool preparing;
        private string preparationStatus;
        private int preparationVersion;
        public bool IsPreparing => preparing;
#if UNITY_EDITOR
        // Native UI tests exercise Start without launching a camera or native app.
        private Func<SystemConfig,bool,System.Threading.Tasks.Task<CompanionCatalog.Prepared>> prepareCompanionForValidation = null;
        private Action<CompanionCatalog.Prepared> launchCompanionForValidation = null;
        private Action startExperimentForValidation = null;
#endif
        private Label pageLocation,frameRate,statusBadge;
        private string filter="";
        private readonly List<string> rows=new List<string>();
        private AnimalData metadata;
        private string savedMetadataFingerprint;
        private readonly List<UnityEngine.UI.GraphicRaycaster> legacyRaycasters=new List<UnityEngine.UI.GraphicRaycaster>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Instance=null; SceneManager.sceneLoaded-=Loaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() { SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded; }
        private static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="ControlScene" || Instance!=null) return;
            // Validation suites may intentionally exercise the legacy control form.
            if(Environment.GetCommandLineArgs().Contains("-no-configuration-ui")) return;
            foreach(var logger in FindObjectsByType<UIDataLogger>(FindObjectsSortMode.None))
                if(logger.gameObject.scene==scene) logger.enabled=false;
            new GameObject("Experiment configuration workbench").AddComponent<ConfigWorkbench>();
        }
        private void Start()
        {
            if(MainController.Instance==null || MainController.Instance.SequenceRunning) { Destroy(gameObject); return; }
            Instance=this;
            try
            {
                Workspace=new ConfigWorkspace(MainController.Instance.SystemConfigurationFileName,MainController.Instance.SequenceConfigurationFileName,ConfigSchema.Load());
                selected=Workspace.Sequence;
                panel=ScriptableObject.CreateInstance<PanelSettings>(); panel.name="Setup only";
                panel.scaleMode=PanelScaleMode.ConstantPixelSize; panel.scale=DesktopDisplay.UiScale; panel.targetDisplay=0; panel.sortingOrder=500;
                panel.themeStyleSheet=Resources.Load<ThemeStyleSheet>("ConfigurationUI/runtime");
                Document=gameObject.AddComponent<UIDocument>(); Document.panelSettings=panel;
                root=Document.rootVisualElement; root.AddToClassList("workbench"); WorkbenchTypography.Apply(root);
                root.styleSheets.Add(Resources.Load<StyleSheet>("ConfigurationUI/workbench"));
                root.RegisterCallback<GeometryChangedEvent>(evt=>{
                    ApplyResponsiveLayout(evt.newRect.width);
                });
                InstallEditPointerTracking();
                DesktopDisplay.PresentationChanged+=ResetWindowInput;
                BuildShell(); BuildNavigation(); BuildContent(); AddRecordingSavingScreen();
                // Cover the previous form and stop its raycasts; metadata is generated for the actual rig list.
                foreach(var raycaster in FindObjectsByType<UnityEngine.UI.GraphicRaycaster>(FindObjectsSortMode.None))
                    if(raycaster.gameObject.scene==gameObject.scene && raycaster.enabled) { legacyRaycasters.Add(raycaster); raycaster.enabled=false; }
                root.schedule.Execute(PollFiles).Every(1000);
            }
            catch(Exception error)
            {
                Debug.LogError("Experiment setup could not open: "+error.Message);
                if(root!=null) { root.Clear(); root.Add(new Label("Setup failed: "+error.Message)); }
            }
        }
        private void RebuildPreservingView(bool navigation=false)
        {
            var state=WorkbenchViewState.Capture(root);
            if(navigation)BuildNavigation();
            BuildContent();
            int version=viewGeneration;
            state.Restore(root,()=>version==viewGeneration);
        }
        private Button Button(string label,Action action,string css=null)
        { var button=new Button(()=>Guard(()=>{ FlushNumbers(); action(); })) { text=label }; if(css!=null) button.AddToClassList(css); return button; }
        private void Guard(Action action)
        {
            try { action(); }
            catch(Exception error)
            {
                string message=error.GetBaseException().Message;
                if(PreExperimentOpen)UpdatePreExperimentPanel(message);
                else if(status!=null){status.text=message;status.AddToClassList("error");}
            }
        }
        private VisualElement Row(string css="row") { var row=new VisualElement(); row.AddToClassList("row"); if(css!="row") row.AddToClassList(css); return row; }
        private void BuildShell()
        {
            var header=Row("header");
            var navigation=IconButton("navigation","Collapse navigation",()=>{
                navigationCollapsed=!navigationCollapsed;root.EnableInClassList("navigation-collapsed",navigationCollapsed);
                root.Q<Button>("toggle-navigation").tooltip=navigationCollapsed?"Expand navigation":"Collapse navigation";
            });navigation.name="toggle-navigation";navigation.AddToClassList("navigation-toggle");header.Add(navigation);
            root.EnableInClassList("navigation-collapsed",navigationCollapsed);
            var identity=new VisualElement(); identity.AddToClassList("identity"); header.Add(identity);
            var brand=new Label("MATREX"){name="about-matrex",focusable=true,tooltip="About MATREX VR, design credits and open-source notices"}; brand.AddToClassList("brand"); brand.AddToClassList("clickable"); identity.Add(brand);
            brand.RegisterCallback<ClickEvent>(_=>Guard(ShowAbout));brand.RegisterCallback<NavigationSubmitEvent>(evt=>{Guard(ShowAbout);evt.StopPropagation();});
            var descriptor=new Label("VR STUDIO"); descriptor.AddToClassList("brand-detail"); identity.Add(descriptor);
            pageLocation=new Label(); pageLocation.AddToClassList("page-location"); header.Add(pageLocation);
            statusBadge=new Label("●  SETUP"){name="header-status-badge",focusable=true}; statusBadge.AddToClassList("badge"); statusBadge.AddToClassList("clickable");
            statusBadge.tooltip="Setup is open. The experiment starts when you choose Start experiment.";
            statusBadge.RegisterCallback<ClickEvent>(_=>Guard(JumpToValidationIssue));
            header.Add(statusBadge);
            frameRate=new Label("— FPS"){name="setup-frame-rate"}; frameRate.AddToClassList("frame-rate");frameRate.AddToClassList("clickable");frameRate.focusable=true;
            frameRate.RegisterCallback<ClickEvent>(_=>Guard(OpenFrameRateSetting));frameRate.RegisterCallback<NavigationSubmitEvent>(evt=>{Guard(OpenFrameRateSetting);evt.StopPropagation();});header.Add(frameRate);
            root.Add(header);AddRecordingFinalizationBanner();
            var main=Row("main"); root.Add(main);
            side=new ScrollView { horizontalScrollerVisibility=ScrollerVisibility.Hidden }; side.name="setup-navigation"; side.AddToClassList("sidebar"); main.Add(side);
            body=new VisualElement(); body.AddToClassList("body"); main.Add(body);
            inspector=new ScrollView { horizontalScrollerVisibility=ScrollerVisibility.Hidden }; inspector.AddToClassList("inspector"); main.Add(inspector);
            var footer=Row("footer"); root.Add(footer);
            status=new Label(); status.AddToClassList("status"); footer.Add(status);
            footerRunTarget=new VisualElement{name="footer-run-target"};footerRunTarget.AddToClassList("footer-run-target");
            footerRunTargetLabel=new Label("NEXT RUN");footerRunTargetLabel.AddToClassList("footer-run-target-label");footerRunTarget.Add(footerRunTargetLabel);
            footerRunTargetTitle=new Label();footerRunTargetTitle.AddToClassList("footer-run-target-title");footerRunTarget.Add(footerRunTargetTitle);
            footer.Add(footerRunTarget);
            undo=StudioButton("Undo","undo",()=>{ RequireApplied(); selected.Undo(); RebuildPreservingView(); }); undo.name="undo-changes"; footer.Add(undo);
            redo=StudioButton("Redo","redo",()=>{ RequireApplied(); selected.Redo(); RebuildPreservingView(); }); redo.name="redo-changes"; footer.Add(redo);
            save=StudioButton("Save changes","save",()=>{ RequireApplied(); Workspace.SaveAll(); SaveMetadata(); MainController.Instance?.ApplyIdleFrameTiming((JObject)Workspace.System.Root);UpdateStatus("Setup and session details saved."); }); save.name="save-changes";footer.Add(save);
            start=StudioButton("Start experiment","play",RunPrimaryAction,"primary"); start.name="start-experiment"; footer.Add(start);
            save.tooltip="Save the system, sequence, edited experiment files and subject metadata. Omitted values and unknown JSON fields are preserved.";
            start.tooltip="Validate and save this setup, archive the run's configuration files, then start the experiment.";
            undo.tooltip="Undo the last change in the current configuration file."; redo.tooltip="Redo the last undone change in the current configuration file.";
            InstallHoverHelp();
            InstallKeyboardNavigation();InstallDraftTracking();
            root.schedule.Execute(UpdateFrameRate).Every(500); UpdateFrameRate();
            root.schedule.Execute(()=>{
                if(!Application.isEditor&&panel!=null&&Mathf.Abs(panel.scale-DesktopDisplay.UiScale)>.01f)
                    panel.scale=DesktopDisplay.UiScale;
            }).Every(1000);
        }
        private void BuildNavigation() { Workspace.RefreshReferences(); BuildStudioNavigation(); }
        private void Select(ConfigDocument doc)
        {
            RequireApplied(); LeaveRecordingLibrary();
            if(selected!=doc) { activePhase="stimulus"; settingsTab="Essentials"; }
            selected=doc; path.Clear();
            homeMode=false; experimentIndexMode=false; metadataMode=false; jsonMode=false; advancedMode=false; filter="";
            if(doc==Workspace.Sequence) currentStage=ExperimentStage.Steps;
            else if(doc!=null && doc!=Workspace.System)
            {
                currentStage=ExperimentStage.StepDetails;
                SyncActiveBlockToDocument(doc);
            }
            BuildNavigation(); BuildContent();
        }
        private void SyncActiveBlockToDocument(ConfigDocument doc)
        {
            if(doc==null)return;
            if(activeBlock>=0 && activeBlock<BuilderSteps.Count && BlockDocument(activeBlock)?.Path==doc.Path)return;
            for(int i=0;i<BuilderSteps.Count;i++)
                if(BlockDocument(i)?.Path==doc.Path){activeBlock=i;return;}
        }
        private void RequireApplied() { FlushEditorDrafts();FlushNumbers(); if(rawPending) throw new InvalidOperationException("Apply the JSON draft or discard it before saving, navigating or starting."); }
        private JToken Current => ConfigDocument.At(selected.Root,path);
        private JObject Context => new JObject { ["flight"]=(Workspace.System.Root["configs"] as JArray??new JArray()).OfType<JObject>().Any(r=>TrackerBackend.TryParse(r["closedLoopMode"]?.ToString()??"FicTrac",out var mode) && TrackerBackend.IsFlight(mode)) };
        private JObject CurrentSchema
        {
            get
            {
                JObject schema=Workspace.Schemas.Get(selected.SchemaId); JToken token=selected.Root;
                foreach(string key in path)
                {
                    if(key=="parameters" && selected.SchemaId=="sequence" && token is JObject step)
                    {
                        schema=ConfigSchema.Child(schema,key);
                        string id=ConfigSchema.ForScene((string)step["sceneName"]);
                        if(id=="swarm" || id=="kannadi")
                        {
                            schema=(JObject)schema.DeepClone();
                            var properties=(JObject)schema["properties"];
                            foreach(var property in ((JObject)Workspace.Schemas.Get(id)["properties"]).Properties())
                                if(!new[]{"preStimulus","stimulus","postStimulus","autopilotEnabled","autopilotSpeed","headingReference"}.Contains(property.Name)) properties[property.Name]=property.Value.DeepClone();
                        }
                    }
                    else schema=ConfigSchema.Child(schema,key,token is JArray);
                    token=token is JArray a?a[int.Parse(key)]:token?[key];
                }
                return schema;
            }
        }
        private bool navigationCollapsed;
        private int viewGeneration;
        private void BuildContent()
        {
            ScheduleKeyboardFocus();
            viewGeneration++;
            numberFlushes.Clear(); blockList=null;
            enableUpdates.Clear();
            body.Clear(); inspector.Clear(); rawPending=false;
            HideHoverHelp();
            body.EnableInClassList("session-body",homeMode || experimentIndexMode || replayLibraryMode);
            side.style.display=DisplayStyle.Flex;
            inspector.style.display=homeMode || experimentIndexMode || replayLibraryMode || selected!=Workspace.Sequence || root.resolvedStyle.width<1440?DisplayStyle.None:DisplayStyle.Flex;
            pageLocation.text=replayLibraryMode?"Recordings":homeMode?"Run":experimentIndexMode?"Experiment · ① Presets":selected==Workspace.System?"Rig Setup":selected==Workspace.Sequence?"Experiment · ② Sequence Steps":"Experiment · ③ Step Details · "+ExperimentBlocks.CleanTitle(selected.Path,selected.Root as JObject);
            save.style.display=replayLibraryMode?DisplayStyle.None:DisplayStyle.Flex;
            undo.style.display=redo.style.display=homeMode||replayLibraryMode?DisplayStyle.None:DisplayStyle.Flex;
            RefreshStartCaption();
            if(replayLibraryMode) { BuildRecordingLibrary(); return; }
            if(homeMode) { BuildSessionHome(); return; }
            if(experimentIndexMode) { BuildExperimentConfigs(); return; }
            if(metadataMode) { BuildMetadata(); return; }
            if(Current==null) path.Clear();
            if(!jsonMode && !advancedMode && path.Count==0) { BuildStudio(); return; }
            var title=new Label(selected.SchemaId=="system"?"System & VR rigs":selected.SchemaId=="sequence"?"Experiment sequence":Path.GetFileNameWithoutExtension(selected.Path)); title.AddToClassList("title"); body.Add(title);
            var location=new Label(selected.Path); location.AddToClassList("location"); body.Add(location);
            var toolbar=Row(); body.Add(toolbar);
            var backToStudio=StudioButton("Back to Studio","back",()=>{ RequireApplied(); jsonMode=false; advancedMode=false; path.Clear(); BuildContent(); });
            backToStudio.tooltip="Return to the structured visual editor for this configuration."; toolbar.Add(backToStudio);
            if(!jsonMode)
            {
                var openJson=StudioButton("JSON","code",()=>{ RequireApplied(); jsonMode=true; BuildContent(); },"quiet");
                openJson.tooltip="Inspect or edit the underlying JSON text directly."; toolbar.Add(openJson);
            }
            else toolbar.Add(Pill("Lossless JSON Editor","accent"));
            var reloadDisk=StudioButton("Reload disk","refresh",()=>{ RequireApplied(); selected.Reload(true); path.Clear(); BuildContent(); BuildNavigation(); },"quiet");
            reloadDisk.tooltip="Reload the saved file from disk as an undoable edit."; toolbar.Add(reloadDisk);
            if(jsonMode)
            {
                if(selected.LoadError!=null)body.Add(WarningStrip("Invalid JSON: "+selected.LoadError+". Defaults remain visible in the form. Repair this draft before saving or running."));
                raw=new TextField { name="raw-json-editor",multiline=true,verticalScrollerVisibility=ScrollerVisibility.Auto,value=selected.LoadError!=null?selected.SourceText:selected.Root.ToString(Formatting.Indented) }; raw.AddToClassList("raw-json"); body.Add(raw);
                raw.RegisterValueChangedCallback(e=>{ rawPending=true; status.text="JSON draft — apply to synchronize the form."; save.SetEnabled(false); start.SetEnabled(false); });
                var actions=Row("json-actions");
                var apply=Button("Apply JSON",()=>{ selected.ApplyJson(raw.value); rawPending=false; Workspace.RefreshReferences(); BuildNavigation(); UpdateStatus(); }); apply.name="apply-raw-json";actions.Add(apply);
                var discard=Button("Discard draft",()=>BuildContent());discard.name="discard-raw-json";actions.Add(discard);body.Add(actions);
            }
            else
            {
                breadcrumb=new Label("$"+(path.Count==0?"":" / "+string.Join(" / ",path))); breadcrumb.AddToClassList("breadcrumb"); body.Add(breadcrumb);
                var tools=Row("parameter-tools"); body.Add(tools);
                tools.Add(Button("↑ Parent",()=>{ if(path.Count>0) { path.RemoveAt(path.Count-1); BuildContent(); } }));
                search=new TextField("Find") { value=filter, tooltip="Find a parameter or its current value." }; search.AddToClassList("search"); tools.Add(search);
                search.RegisterValueChangedCallback(e=>{ filter=e.newValue; RefreshRows(); });
                omitted=StateSwitch(false,_=>RefreshRows(),"show-omitted-parameters"); omitted.text="Omitted fields"; tools.Add(omitted);
                inapplicable=StateSwitch(false,_=>RefreshRows(),"show-all-parameter-modes"); inapplicable.text="All modes"; tools.Add(inapplicable);
                fields=new ListView(rows,64,()=>new VisualElement(),BindRow) { selectionType=SelectionType.None,virtualizationMethod=CollectionVirtualizationMethod.FixedHeight };
                fields.AddToClassList("fields"); body.Add(fields); RefreshRows();
                var add=Row("parameter-tools"); body.Add(add);
                if(Current is JArray)
                    add.Add(Button("+ Add item",()=>Change(node=>{
                        var array=(JArray)node; var value=ConfigSchema.NewValue(ConfigSchema.Child(CurrentSchema,"",true));
                        if(value is JObject obj && obj["vrId"]!=null) { int id=1; while(array.OfType<JObject>().Any(o=>(string)o["vrId"]=="VR"+id)) id++; obj["vrId"]="VR"+id; }
                        array.Add(value);
                    })));
                else
                {
                    var key=new TextField { value="newSetting" }; add.Add(key);
                    var type=new DropdownField(new List<string>{"string","number","boolean","object","array","null"},0); add.Add(type);
                    add.Add(Button("+ Add property",()=>Change(node=>{
                        var obj=(JObject)node; if(obj.Property(key.value)!=null || string.IsNullOrWhiteSpace(key.value)) throw new ArgumentException("Use a unique nonempty JSON key.");
                        obj[key.value]=type.value=="null"?JValue.CreateNull():ConfigSchema.NewValue(new JObject { ["type"]=type.value });
                    })));
                }
                // Disable the content of an inherited disabled block, but leave its own enable switch available.
                for(int i=0;i<path.Count;i++)
                {
                    var parent=ConfigDocument.At(selected.Root,path.Take(i).ToArray());
                    if(parent is JObject obj && obj["enabled"]?.Type==JTokenType.Boolean && !(bool)obj["enabled"]) { fields.SetEnabled(false); add.SetEnabled(false); break; }
                }
            }
            inspector.Add(new Label("CONFIGURATION CHECK")); summary=new Label(); inspector.Add(summary);
            inspector.Add(new Label("Lossless JSON editing"));
            inspector.Add(new Label("Existing keys and numeric precision are retained. Missing, null, false and zero remain distinct. Omitted fields are added only when you choose them."));
            inspector.Add(new Label("Run behavior"));
            inspector.Add(new Label("Start saves and validates the referenced files, snapshots a fresh session, then removes this setup panel. Python analysis remains optional."));
            if(selected.SchemaId=="system") inspector.Add(new Label("The configured VR entries determine the active animals. Extra rigs are created from the scene template, with separate stimulus layers; validation checks this build’s available capacity."));
            inspector.Add(new Label("Flight / walking"));
            inspector.Add(new Label("Rekkefly supplies wing-angle flight input; HejjéTrac supplies ball tracking. Existing Kinefly/FicTrac settings remain compatible. Scene units: terrain metres, walking centimetres."));
            UpdateStatus();
        }
        private void RefreshRows()
        {
            rows.Clear(); var current=Current; var schema=CurrentSchema;
            if(current is JObject obj)
            {
                var keys=obj.Properties().Select(p=>p.Name).ToList();
                if(omitted.value) keys.AddRange((schema["properties"] as JObject??new JObject()).Properties().Select(p=>p.Name).Where(k=>obj[k]==null));
                rows.AddRange(keys.Where(k=>(inapplicable.value || ConfigSchema.Visible(obj,schema,k,Context)) && (filter.Length==0 || (k+" "+obj[k]?.ToString(Formatting.None)).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)));
            }
            else if(current is JArray array) rows.AddRange(Enumerable.Range(0,array.Count).Select(i=>i.ToString()).Where(k=>filter.Length==0 || (k+" "+array[int.Parse(k)].ToString(Formatting.None)).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0));
            fields.Rebuild();
        }
        private void Change(Action<JToken> action)
        { int count=Workspace.Documents.Count; selected.Edit(_=>action(Current)); RefreshRows(); UpdateStatus(); if(Workspace.Documents.Count!=count) BuildNavigation(); }
        private static string Human(string key) => Regex.Replace(key,@"([a-z0-9])([A-Z])","$1 $2");
        private void BindRow(VisualElement row,int index)
        {
            row.Clear(); row.AddToClassList("field-row");
            string key=rows[index]; bool array=Current is JArray;
            JToken value=array?Current[int.Parse(key)]:Current[key]; JObject schema=ConfigSchema.Child(CurrentSchema,key,array);
            var caption=new VisualElement(); caption.AddToClassList("caption"); row.Add(caption);
            var title=new Label(array?ItemLabel(value,int.Parse(key)):Pretty(key)); title.AddToClassList("field-title"); caption.Add(title);
            var hint=new Label(array?"Item "+(int.Parse(key)+1):key+(schema["x-ui"]?["unit"]!=null?" · "+schema["x-ui"]["unit"]:"")); hint.AddToClassList("key-hint"); caption.Add(hint);
            row.tooltip=ConfigParameterHelp.Description(key,path.Concat(new[]{key}).ToArray(),schema);
            var edit=Row("field-controls"); row.Add(edit);
            var control=Row("field-value"); edit.Add(control);
            var actions=Row("field-actions"); edit.Add(actions);
            BindViewState(edit,()=>edit.SetEnabled(array || ConfigSchema.Enabled(Current,CurrentSchema,key,Context)));
            Action<JToken> replace=v=>{
                bool structural=value==null || value is JContainer || v is JContainer || value.Type==JTokenType.Null || v.Type==JTokenType.Null;
                void Write(JToken node)
                {
                    if(array)((JArray)node)[int.Parse(key)]=v;
                    else
                    {
                        if(!JToken.DeepEquals(node[key],v))ForestFloorTreatment.PrepareFieldEdit((JObject)node,key);
                        node[key]=v;
                    }
                }
                if(structural)Change(Write);
                else StudioEdit(selected,_=>Write(Current),false);
            };
            if(TryChoiceCatalogControl(path.Concat(new[]{key}).ToArray(),value,replace,out var catalogControl))control.Add(catalogControl);
            else if(value==null) control.Add(Button("+ Override default",()=>replace(ConfigSchema.NewValue(schema)),"quiet"));
            else if(value is JContainer && !(value is JValue))
            {
                // JRaw is a scalar JValue; object/array forms are opened lazily.
                control.Add(Button(value is JArray a?a.Count+" items  →":"Configure  →",()=>{ path.Add(key); BuildContent(); }));
            }
            else if(value.Type==JTokenType.Null)
            { var unsetNote=new Label("Using default"); unsetNote.AddToClassList("muted-note"); control.Add(unsetNote); control.Add(Button("Customize",()=>replace(ConfigSchema.NewValue(schema)),"quiet")); }
            else if(BooleanControl(value,schema))
            {
                var toggle=StateSwitch(ExperimentBlocks.Flag(value),on=>replace(BooleanValue(on,value,schema))); control.Add(toggle);
            }
            else if(schema["enum"] is JArray options)
            {
                var choice=EnumControl(options,value,replace);
                choice.AddToClassList("property-choice"); control.Add(choice);
            }
            else if(LosslessJson.Kind(value)=="number" || LosslessJson.Kind(value)=="integer")
                control.Add(NumberControl(value,schema,key,replace,false));
            else
            {
                var text=new TextField { value=value.ToString(),isDelayed=true };
                text.AddToClassList(IsPathSetting(key)?"property-path":"property-text"); control.Add(text);
                BindDelayedText(text,entered=>replace(new JValue(entered)));
            }
            if(value!=null)
            {
                if(ConfigSchema.Types(schema).Contains("null") && value.Type!=JTokenType.Null)
                {
                    var clear=Button("↺",()=>replace(JValue.CreateNull()),"mini");
                    clear.tooltip="Clear explicit value"; actions.Add(clear);
                }
                if(array)
                {
                    int position=int.Parse(key);
                    actions.Add(IconButton("copy","Duplicate item",()=>Change(node=>((JArray)node).Insert(position+1,node[position].DeepClone()))));
                    var up=IconButton("up","Move item up",()=>Move(position,-1)); up.SetEnabled(position>0); actions.Add(up);
                    var down=IconButton("down","Move item down",()=>Move(position,1)); down.SetEnabled(position<((JArray)Current).Count-1); actions.Add(down);
                }
                actions.Add(IconButton("trash","Remove value",()=>Change(node=>{ if(array) ((JArray)node).RemoveAt(int.Parse(key)); else {ForestFloorTreatment.PrepareFieldEdit((JObject)node,key);((JObject)node).Property(key).Remove();} })));
            }
        }
        private void Move(int position,int offset)
        { Change(node=>{ var array=(JArray)node; int target=position+offset; if(target<0 || target>=array.Count) return; var value=array[position]; array.RemoveAt(position); array.Insert(target,value); }); }
        private string ItemLabel(JToken value,int index)
        {
            if(value is JObject obj)
            {
                if(path.LastOrDefault()=="agentGroups")
                    return (obj["appearance"]?.ToString()??"Stock")+(obj["count"]!=null?" · "+obj["count"]:"");
                return (string)(obj["vrId"]??obj["sceneName"]??obj["name"]??obj["type"])??"Item "+(index+1);
            }
            return "Item "+(index+1);
        }
        private void UpdateStatus(string message=null)
        {
            if(PreExperimentOpen)
            {
                if(message!=null)UpdatePreExperimentPanel(message);
                return;
            }
            UpdateFrameRate();RefreshNavigationLabels();
            if(replayLibraryMode){RefreshLibraryFooter(message);return;}
            if(preparing)
            {
                status.text=preparationStatus;status.RemoveFromClassList("error");status.RemoveFromClassList("warning");
                UpdateHeaderBadge(null,null);
                start.SetEnabled(false);save.SetEnabled(false);undo.SetEnabled(false);redo.SetEnabled(false);return;
            }
            List<string> errors=PrimaryActionErrors();
            var warnings=new List<string>();
            if(errors.Count==0&&!ApparatusDraft) foreach(var step in BuilderSteps.OfType<JObject>())
            {
                var parameters=step["parameters"] as JObject;string file=(string)parameters?["configFile"];
                if(file==null) continue;
                var doc=Workspace.Documents.FirstOrDefault(d=>d.Path==Path.GetFullPath(ExperimentConfigFiles.Resolve(file)));
                if(doc?.Root is JObject payload) warnings.AddRange(ExperimentBlocks.TimingWarnings(payload,ExperimentBlocks.Number(step["duration"])));
            }
            UpdateHeaderBadge(errors,warnings);
            if(summary!=null) summary.text=errors.Count==0?(ApparatusDraft?"Review apparatus configuration\n\nChoose Use configuration to save this setup and return to the experiment workspace. This does not start an experiment.\n\n":"✓  Configuration ready\n\n")+Workspace.Documents.Count+" files loaded\n"+(Workspace.System.Root["configs"] as JArray)?.Count+" VR entries\n"+(Workspace.Sequence.Root["sequences"] as JArray)?.Count+" sequence steps":string.Join("\n\n",errors.Take(12));
            status.text=message??(errors.Count>0?string.Join(" · ",errors.Take(2)):ApparatusDraft?"Review hardware settings, then choose Use configuration to save and continue.":warnings.Count>0?warnings[0]:HasUnsavedChanges?"Unsaved changes · saved on Start":"Ready");
            status.EnableInClassList("error",errors.Count>0);
            status.EnableInClassList("warning",errors.Count==0 && warnings.Count>0);
            RefreshFooterRunTarget(errors.Count);
            start.SetEnabled(errors.Count==0 && !rawPending && !preparing && MainController.Instance?.SequenceStopping!=true); save.SetEnabled(!rawPending && HasUnsavedChanges); undo.SetEnabled(selected.CanUndo && !rawPending); redo.SetEnabled(selected.CanRedo && !rawPending);
        }
        private void UpdateHeaderBadge(List<string> errors,List<string> warnings)
        {
            if(statusBadge==null)return;
            statusBadge.RemoveFromClassList("badge-warn");statusBadge.RemoveFromClassList("badge-error");
            if(preparing)
            {
                statusBadge.text="●  PREPARING";statusBadge.AddToClassList("badge-warn");
                statusBadge.tooltip=preparationStatus??"Preparing experiment session…";return;
            }
            if(replayLibraryMode)
            {
                statusBadge.text="●  REPLAY LIBRARY";
                statusBadge.tooltip="Inspect recorded sessions, dataset documentation, and launch same-build replay.";return;
            }
            if(errors!=null && errors.Count>0)
            {
                statusBadge.text="⚠  "+errors.Count+(errors.Count==1?" ISSUE":" ISSUES");statusBadge.AddToClassList("badge-error");
                statusBadge.tooltip=string.Join("\n",errors.Take(6))+"\n\nClick to open the affected configuration.";return;
            }
            if(CurrentDemo)
            {
                statusBadge.text="●  DEMO MODE";
                statusBadge.tooltip="Hardware-free desktop demo active (keyboard/simulated input). Open Hardware & Rigs to configure physical panels and trackers.";return;
            }
            if(warnings!=null && warnings.Count>0)
            {
                statusBadge.text="●  CHECK TIMING";statusBadge.AddToClassList("badge-warn");
                statusBadge.tooltip=string.Join("\n",warnings.Take(4));return;
            }
            statusBadge.text=HasUnsavedChanges?"●  DRAFT · READY":"●  READY";
            statusBadge.tooltip=HasUnsavedChanges?"Configuration is valid with unsaved edits. Changes are saved automatically when starting.":"All hardware, sequence and stimulus checks passed.";
        }
        private void JumpToValidationIssue()
        {
            var errors=PrimaryActionErrors();
            if(errors.Count==0){ShowSessionHome();return;}
            if(ApparatusDraft || errors.Any(e=>e.IndexOf("system",StringComparison.OrdinalIgnoreCase)>=0 || e.IndexOf("display",StringComparison.OrdinalIgnoreCase)>=0 || e.IndexOf("VR",StringComparison.Ordinal)>=0))
                Select(Workspace.System);
            else Select(Workspace.Sequence);
        }
        private void PollFiles()
        {
            if(MainController.Instance==null || MainController.Instance.SequenceRunning) { Destroy(gameObject); return; }
            if(PreExperimentOpen)return;
            bool changed=false;
            Guard(()=>{
                foreach(var doc in Workspace.Documents.ToArray())
                    if(!(rawPending && doc==selected)) changed|=doc.CheckExternalChange();
                if(changed) { if(!rawPending) BuildContent(); BuildNavigation(); UpdateStatus("External JSON changes loaded."); }
                else if(Workspace.Documents.Any(d=>d.Conflict)) UpdateStatus("External edit conflict — copy your draft, then reload disk.");
            });
        }
        private void BuildMetadata()
        {
            var title=new Label("Session metadata"); title.AddToClassList("title"); body.Add(title);
            EnsureMetadata();
            var scroll=new ScrollView(); scroll.AddToClassList("metadata"); body.Add(scroll);
            var experimenter=new TextField("Experimenter") { value=metadata.ExperimenterName }; experimenter.AddToClassList("metadata-scalar"); scroll.Add(experimenter); experimenter.RegisterValueChangedCallback(e=>{metadata.ExperimenterName=e.newValue;UpdateStatus();});
            var comments=new TextField("Comments") { multiline=true,value=metadata.Comments }; scroll.Add(comments); comments.RegisterValueChangedCallback(e=>{metadata.Comments=e.newValue;UpdateStatus();});
            foreach(var rig in (Workspace.System.Root["configs"] as JArray??new JArray()).OfType<JObject>())
            {
                string id=(string)rig["vrId"]; var fly=metadata.Animals.FirstOrDefault(f=>f.VR==id);
                if(fly==null) { fly=new AnimalMetadata { VR=id,Sex="Unspecified" }; metadata.Animals.Add(fly); }
                scroll.Add(new Label(id));
                var f=fly;
                foreach(string key in new[]{"AnimalID","AgeDays","StarvedSinceHours"})
                {
                    var property=typeof(AnimalMetadata).GetProperty(key); var field=new TextField(Human(key)) { value=(string)property.GetValue(f) };
                    field.AddToClassList("metadata-scalar");
                    if(key!="AnimalID")field.AddToClassList("metadata-quantity");
                    scroll.Add(field); field.RegisterValueChangedCallback(e=>{property.SetValue(f,e.newValue);UpdateStatus();});
                }
                var sex=new DropdownField("Sex",new List<string>{"Unspecified","Female","Male"},0) { value=string.IsNullOrEmpty(f.Sex)?"Unspecified":f.Sex }; sex.AddToClassList("metadata-scalar"); scroll.Add(sex); sex.RegisterValueChangedCallback(e=>{f.Sex=e.newValue;UpdateStatus();});
            }
            scroll.Add(Button("Save metadata",()=>{ SaveMetadata(); UpdateStatus("Session metadata saved."); }));
            UpdateStatus();
        }
        private string SaveMetadata()
        {
            EnsureMetadata();
            var ids=new HashSet<string>((Workspace.System.Root["configs"] as JArray??new JArray()).Select(v=>(string)v["vrId"]));
            var data=new AnimalData { ExperimentName=metadata.ExperimentName,ExperimenterName=metadata.ExperimenterName,Comments=metadata.Comments,Extensions=metadata.Extensions,Animals=metadata.Animals.Where(f=>ids.Contains(f.VR)).ToList(),UsedAnimalIDs=metadata.UsedAnimalIDs??new List<string>() };
            foreach(var fly in data.Animals) if(!string.IsNullOrWhiteSpace(fly.AnimalID) && !data.UsedAnimalIDs.Contains(fly.AnimalID)) data.UsedAnimalIDs.Add(fly.AnimalID);
            string json=JsonConvert.SerializeObject(data,Formatting.Indented);
            MainController.Instance?.SetAnimalMetadata(data);
            string backup=Path.Combine(RuntimePaths.RunDataRoot,"Backup"); Directory.CreateDirectory(backup);
            File.WriteAllText(Path.Combine(backup,"AnimalMetadata.json"),json);
            File.WriteAllText(Path.Combine(backup,"FlyMetaData.json"),json);
            // Setup edits belong to the draft backup. A completed run's metadata
            // is written only once, into the fresh folder prepared by Start.
            savedMetadataFingerprint=MetadataFingerprint();
            return json;
        }
        private string MetadataFingerprint() => metadata==null?null:JsonConvert.SerializeObject(metadata,Formatting.None);
        private bool HasUnsavedChanges => Workspace?.Documents.Any(d=>d.Dirty)==true || HasPendingEditorDrafts || (metadata!=null && savedMetadataFingerprint!=null && MetadataFingerprint()!=savedMetadataFingerprint);
        private void EnsureMetadata()
        {
            bool firstLoad=metadata==null;
            if(metadata==null)
            {
                string backup=Path.Combine(RuntimePaths.RunDataRoot,"Backup/AnimalMetadata.json");
                if(!File.Exists(backup)) backup=Path.Combine(RuntimePaths.RunDataRoot,"Backup/FlyMetaData.json");
                metadata=File.Exists(backup)?JsonConvert.DeserializeObject<AnimalData>(File.ReadAllText(backup)):new AnimalData();
                metadata=metadata??new AnimalData(); metadata.Animals=metadata.Animals??new List<AnimalMetadata>();
            }
            foreach(var rig in (Workspace.System.Root["configs"] as JArray??new JArray()).OfType<JObject>())
            {
                string id=(string)rig["vrId"];
                if(!metadata.Animals.Any(f=>f.VR==id)) metadata.Animals.Add(new AnimalMetadata { VR=id,Sex="Unspecified" });
                var fly=metadata.Animals.First(f=>f.VR==id); if(string.IsNullOrEmpty(fly.Sex)) fly.Sex="Unspecified";
                if(rig["speciesName"]!=null) fly.SpeciesName=(string)rig["speciesName"];
            }
            if(firstLoad)savedMetadataFingerprint=MetadataFingerprint();
        }
        public void StartExperiment() => StartExperiment(true);
        private void StartExperiment(bool allowPreExperiment)
        {
            if(preparing||PreExperimentOpen)return;
            RequireApplied();
            var errors=ValidateSetupForStart(Workspace);
            if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));
            PrepareRunMetadata();Workspace.SaveAll();SaveMetadata();
            if(allowPreExperiment&&UsePreExperimentScene)
            {
                if(!CurrentDemo&&(DesktopQuickStart.IsQuickStart(Workspace)||DesktopApparatusProfile.ShouldPrepareCompanions(Workspace.System.Root)))
                    BeginTrackerPreparation(true,null,OpenPreExperiment);
                else
                {
                    companionWarnings.Clear();
                    OpenPreExperiment();
                }
                return;
            }
            if(!CurrentDemo&&(DesktopQuickStart.IsQuickStart(Workspace)||DesktopApparatusProfile.ShouldPrepareCompanions(Workspace.System.Root)))
            {
                BeginCompanionPreparation(true);return;
            }
            StartAfterPreviousRecording();
        }
        public List<string> ValidateSetupForStart(ConfigWorkspace workspace)
        {
            var errors=workspace.Validate();bool configured=DesktopApparatusProfile.IsConfigured(workspace.System.Root);
            if(!configured&&!DesktopQuickStart.IsQuickStart(workspace))errors.Add("Finish Configure before using this apparatus, or return to Start to explore the demo.");
            if(configured){errors.AddRange(DesktopApparatusProfile.Validate(workspace.System.Root,ApparatusDisplayFallback));errors.AddRange(ConnectedOutputErrorsFor(workspace));}
            return errors;
        }
        private IEnumerable<string> ConnectedOutputErrors() => ConnectedOutputErrorsFor(Workspace);
        private IEnumerable<string> ConnectedOutputErrorsFor(ConfigWorkspace workspace)
        {
            foreach(var rig in DesktopApparatusProfile.Rigs(workspace.System.Root))
            {
                if(MonitorCalibrationProfile.Enabled(rig)) {
                    foreach(var face in MonitorCalibrationProfile.Faces(rig)) {
                        int output=DesktopApparatusProfile.Integer(face["targetDisplay"],-1);
                        if(output<0||output>=Display.displays.Length)yield return (string)rig["vrId"]+" "+face["face"]+": monitor output "+(output+1)+" is not connected.";
                        else if(Display.displays[output].systemWidth!=DesktopApparatusProfile.Integer(face["width"],0)||Display.displays[output].systemHeight!=DesktopApparatusProfile.Integer(face["height"],0))yield return (string)rig["vrId"]+" "+face["face"]+": output dimensions differ from saved monitor calibration.";
                    }
                    continue;
                }
                int display=DesktopApparatusProfile.OutputDisplay(workspace.System.Root,rig,ApparatusDisplayFallback);
                string id=(string)rig["vrId"];
                if(display<0||display>=Display.displays.Length)
                {yield return id+": output display "+(display+1)+" is not connected. Connect it or change its display in Configure.";continue;}
                if(DesktopApparatusProfile.Flag(rig["desktopPreview"]))continue;
                int width=display==0?Screen.width:Display.displays[display].systemWidth;
                int height=display==0?Screen.height:Display.displays[display].systemHeight;
                int faces=ViewportSetter.NormalizeDisplayOrder((string)rig["displayOrder"]).Length;
                bool horizontal=rig["horizontal"]==null||DesktopApparatusProfile.Flag(rig["horizontal"]);
                long right=((long)DesktopApparatusProfile.Integer(rig["startCol"],0)+(horizontal?faces:1))*DesktopApparatusProfile.Integer(rig["ledPanelWidth"],128);
                long bottom=((long)DesktopApparatusProfile.Integer(rig["startRow"],0)+(horizontal?1:faces))*DesktopApparatusProfile.Integer(rig["ledPanelHeight"],128);
                if(right>width||bottom>height)
                    yield return id+": LED layout needs "+right+" × "+bottom+" pixels on display "+(display+1)+", which currently provides "+width+" × "+height+". Adjust the panel map in Configure.";
            }
        }
        private void OpenQuickTracker() => OpenTracker();
        private void OpenTracker(string rigId=null)
        {
            if(preparing)return;RequireApplied();
            if(CurrentDemo)throw new InvalidOperationException("Configure a live apparatus to initialize a tracker. The demo uses keyboard and simulated movement.");
            var errors=ConfigSchema.Validate(Workspace.System.Root,Workspace.Schemas.Get("system"));
            if(errors.Count>0)throw new InvalidOperationException(string.Join("; ",errors));
            Workspace.System.Save();MainController.Instance?.ConfigureTrackingWhileIdle(Workspace.System.Path);
            BeginTrackerPreparation(false,rigId);
        }
        private readonly List<string> companionWarnings=new List<string>();
        private void CompanionWarning(string message)
        {
            if(!companionWarnings.Contains(message))companionWarnings.Add(message);
            preparationStatus="VR ready · tracker unavailable";UpdateStatus(preparationStatus);
        }
        private void BeginCompanionPreparation(bool startAfter) => BeginTrackerPreparation(startAfter,null);
        private void BeginTrackerPreparation(bool startAfter,string rigId,Action onPrepared=null)
        {
            companionWarnings.Clear();
            preparing=true;preparationStatus="Preparing the native tracker…";
            body.SetEnabled(false);side.SetEnabled(false);RefreshPreparingCaption();UpdateStatus();
            StartCoroutine(PrepareQuickStartRun(++preparationVersion,startAfter,rigId,onPrepared));
        }
        private void RefreshPreparingCaption()
        {var caption=start?.Q<Label>();if(caption!=null)caption.text="Preparing…";}
        private IEnumerator PrepareQuickStartRun(int version,bool startAfter,string rigId,Action onPrepared)
        {
            var operation=PrepareQuickStartRunCore(version,startAfter,rigId,onPrepared);
            try
            {
                while(true)
                {
                    bool more=false;object current=null;Exception failure=null;
                    try { more=operation.MoveNext();if(more)current=operation.Current; }
                    catch(Exception error) { failure=error; }
                    if(failure!=null)
                    {
                        if(!startAfter||onPrepared!=null||DesktopQuickStart.IsQuickStart(Workspace))PreparationFailed(failure);
                        else{CompanionWarning(failure.GetBaseException().Message);PrepareRunMetadata();StartAfterPreviousRecording();}
                        yield break;
                    }
                    if(!more)yield break;
                    yield return current;
                }
            }
            finally
            {
                (operation as IDisposable)?.Dispose();
                if(version==preparationVersion&&preparing)
                {
                    preparing=false;
                    if(isActiveAndEnabled&&Document!=null&&Document.enabled)
                    {body.SetEnabled(true);side.SetEnabled(true);RefreshStartCaption();UpdateStatus();}
                }
            }
        }
        private IEnumerator PrepareQuickStartRunCore(int version,bool startAfter,string rigId,Action onPrepared)
        {
            // Paint the first progress frame before checking the installed tracker.
            yield return null;
            if(!isActiveAndEnabled||version!=preparationVersion)yield break;
            bool demo=CurrentDemo;
            bool abortOnFailure=!startAfter||DesktopQuickStart.IsQuickStart(Workspace);
            var rigs=DesktopApparatusProfile.Rigs(Workspace.System.Root)
                .Where(r=>rigId!=null?(string)r["vrId"]==rigId:DesktopApparatusProfile.LocalNativeTracker(r))
                .Select(LosslessJson.ToRuntime<SystemConfig>).ToList();
            if(!startAfter&&rigs.Count==0)
            {PreparationFailed(new InvalidOperationException("No local tracker is configured. Select a local Rekkefly or HejjéTrac input in Configure."));yield break;}
            double trackerDeadline=Time.realtimeSinceStartupAsDouble+2.5;
            foreach(var rig in rigs)
            {
                preparationStatus="Preparing "+TrackerBackend.DisplayName(rig.closedLoopMode)+" for "+rig.vrId+"…";UpdateStatus();
                System.Threading.Tasks.Task<CompanionCatalog.Prepared> task;
                try{
#if UNITY_EDITOR
                    task=prepareCompanionForValidation!=null?prepareCompanionForValidation(rig,demo):TrackerProcessManager.PrepareInstalledAsync(rig,demo);
#else
                    task=TrackerProcessManager.PrepareInstalledAsync(rig,demo);
#endif
                }
                catch(Exception error){if(abortOnFailure){PreparationFailed(error);yield break;}CompanionWarning(rig.vrId+": "+error.GetBaseException().Message);continue;}
                while(!task.IsCompleted && (!startAfter || Time.realtimeSinceStartupAsDouble<trackerDeadline))
                {
                    if(!isActiveAndEnabled||version!=preparationVersion)yield break;
                    yield return null;
                }
                if(!isActiveAndEnabled||version!=preparationVersion)yield break;
                if(!task.IsCompleted){task.ContinueWith(completed=>{var observed=completed.Exception;},System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);CompanionWarning(rig.vrId+": tracker preparation is still pending; the VR starts without waiting.");continue;}
                if(task.IsFaulted||task.IsCanceled){var error=task.Exception?.GetBaseException()??new OperationCanceledException("Tracker preparation was cancelled.");if(abortOnFailure){PreparationFailed(error);yield break;}CompanionWarning(rig.vrId+": "+error.Message);continue;}
                try{
                    var prepared=task.GetAwaiter().GetResult();
                    if(!string.IsNullOrWhiteSpace(prepared.recordingWarning))CompanionWarning(rig.vrId+": "+prepared.recordingWarning);
#if UNITY_EDITOR
                    if(launchCompanionForValidation!=null)launchCompanionForValidation(prepared);else
#endif
                    TrackerProcessManager.Instance.LaunchPrepared(prepared);
                    if(!startAfter
#if UNITY_EDITOR
                        && launchCompanionForValidation==null
#endif
                    )TrackerProcessManager.Instance.Show(rig.vrId);
                }
                catch(Exception error){if(abortOnFailure){PreparationFailed(error);yield break;}CompanionWarning(rig.vrId+": "+error.GetBaseException().Message);}
            }
            if(!startAfter)
            {
                preparing=false;body.SetEnabled(true);side.SetEnabled(true);RefreshStartCaption();
                UpdateStatus("Tracker opened independently. Check its input, then start when ready.");yield break;
            }
            try
            {
                PrepareRunMetadata();
                preparationStatus="Opening your experiment…";UpdateStatus();
            }
            catch(Exception error){PreparationFailed(error);yield break;}
            yield return null;
            if(!isActiveAndEnabled||version!=preparationVersion)yield break;
            if(onPrepared!=null)onPrepared();else StartAfterPreviousRecording();
        }
        private void PrepareRunMetadata()
        {
            EnsureMetadata();bool demo=CurrentDemo;
            string title=DesktopQuickStart.IsQuickStart(Workspace)?(CurrentWorld=="forest"?"Forest":"Night sky"):
                ExperimentBlocks.Title(BlockReference(BuilderSteps.OfType<JObject>().FirstOrDefault())??"Experiment");
            bool automatic=metadata.ExperimentName=="Demo · Forest"||metadata.ExperimentName=="Demo · Night sky";
            if(string.IsNullOrWhiteSpace(metadata.ExperimentName)||automatic)metadata.ExperimentName=(demo?"Demo · ":"")+title;
            const string comment="Demonstration input (keyboard and simulated movement).";
            if(demo&&string.IsNullOrWhiteSpace(metadata.Comments))metadata.Comments=comment;
            else if(!demo&&metadata.Comments==comment)metadata.Comments="";
        }
        private void PreparationFailed(Exception error)
        {
            preparing=false;body.SetEnabled(true);side.SetEnabled(true);RefreshStartCaption();
            UpdateStatus(error.GetBaseException().Message);status.AddToClassList("error");
        }
        private string acknowledgedFinalizationErrorDirectory;
        private void StartAfterPreviousRecording()
        {
#if UNITY_EDITOR
            if(startExperimentForValidation!=null){StartExperimentCore();return;}
#endif
            // The new coroutine owns preparation from here. Advancing the token
            // prevents the companion wrapper's finally from re-enabling Start.
            preparing=true;preparationVersion++;body.SetEnabled(false);side.SetEnabled(false);RefreshStartCaption();
            StartCoroutine(FinishPreviousRecordingAndStart(preparationVersion));
        }
        private System.Collections.IEnumerator FinishPreviousRecordingAndStart(int version)
        {
            preparationStatus="Finishing previous recording…";UpdateStatus();
            System.Threading.Tasks.Task<JObject> task;
            var logger=MasterDataLogger.Instance;
            try
            {
                if(logger==null)throw new InvalidOperationException("The recording service is unavailable. Return to Start and try again.");
                task=logger.FinalizeSessionAsync("session-rotation");
            }
            catch(Exception error){PreparationFailed(error);yield break;}
            while(!task.IsCompleted)
            {
                if(!isActiveAndEnabled || version!=preparationVersion)yield break;
                yield return null;
            }
            if(!isActiveAndEnabled || version!=preparationVersion)yield break;
            if(task.IsFaulted || task.IsCanceled)
            {
                PreparationFailed(task.Exception?.GetBaseException()??new InvalidOperationException("Recording finalization was cancelled."));yield break;
            }
            if(!string.IsNullOrEmpty(logger.FinalizationError) && acknowledgedFinalizationErrorDirectory!=logger.directoryPath)
            {
                preparing=false;body.SetEnabled(true);side.SetEnabled(true);RefreshStartCaption();
                UpdateStatus("The previous recording needs attention; its original folder is preserved.");
                string failedDirectory=logger.directoryPath;
                var dialog=OpenModal("Previous recording needs attention",logger.FinalizationError);
                dialog.Add(new Label("Its original folder is preserved: "+failedDirectory));
                dialog.Add(StudioButton("Keep reviewing","back",()=>CloseModal(),"quiet"));
                dialog.Add(StudioButton("Start a new recording","play",()=>{acknowledgedFinalizationErrorDirectory=failedDirectory;CloseModal();StartAfterPreviousRecording();},"primary"));
                yield break;
            }
            try{StartExperimentCore();}
            catch(Exception error){PreparationFailed(error);}
        }
        private void StartExperimentCore()
        {
#if UNITY_EDITOR
            if(startExperimentForValidation!=null){startExperimentForValidation();return;}
#endif
            var main=MainController.Instance;
            string metadataDraft=SaveMetadata();
            string metadataJson=SessionTopics.Snapshot(JsonConvert.DeserializeObject<AnimalData>(metadataDraft),DateTimeOffset.UtcNow);
            main.SetAnimalMetadata(JsonConvert.DeserializeObject<AnimalData>(metadataJson));
            main.PrepareConfiguredRun(Workspace.System.Path,Workspace.Sequence.Path);
            foreach(string warning in companionWarnings)main.AddRecordingWarning(warning);
            companionWarnings.Clear();
            File.WriteAllText(Path.Combine(MasterDataLogger.Instance.directoryPath,"AnimalMetadata.json"),metadataJson);
            File.WriteAllText(Path.Combine(MasterDataLogger.Instance.directoryPath,"FlyMetaData.json"),metadataJson);
            if(PreExperimentOpen)
            {
                main.StartSequence();
                if(main.SequencePreparing)StartCoroutine(WaitForSequencePreparation(main));
                else if(main.SequenceRunning)Destroy(gameObject);
                else FinishPreExperimentStart(main);
                return;
            }
            Document.enabled=false;root.Clear();enabled=false;
            main.StartSequence();
            if(main.SequencePreparing)
            {
                RestoreSetupAfterStart();preparing=true;preparationStatus=(main.PreparationStatus??"Preparing experiment…")+" Escape cancels preparation.";
                body.SetEnabled(false);side.SetEnabled(false);UpdateStatus();
                StartCoroutine(WaitForSequencePreparation(main));return;
            }
            if(!main.SequenceRunning)
            {
                RestoreSetupAfterStart();return;
            }
            Destroy(gameObject);
        }
        private void RestoreSetupAfterStart()
        {
            preparing=false;enabled=true;Document.enabled=true;root=Document.rootVisualElement;root.AddToClassList("workbench");
            WorkbenchTypography.Apply(root);root.styleSheets.Add(Resources.Load<StyleSheet>("ConfigurationUI/workbench"));BuildShell();BuildNavigation();BuildContent();AddRecordingSavingScreen();
        }
        private IEnumerator WaitForSequencePreparation(MainController main)
        {
            while(main!=null&&main.SequencePreparing)
            {
                string current=(main.PreparationStatus??"Preparing experiment…")+" Escape cancels preparation.";
                if(preparationStatus!=current){preparationStatus=current;RefreshPreparingCaption();UpdateStatus();}
                yield return null;
            }
            if(main!=null&&main.SequenceRunning){Destroy(gameObject);yield break;}
            if(PreExperimentOpen){FinishPreExperimentStart(main);yield break;}
            preparing=false;body.SetEnabled(true);side.SetEnabled(true);RefreshStartCaption();
            UpdateRecordingFinalizationBanner();
            UpdateStatus(main?.SequenceError??"Experiment preparation cancelled.");
        }
        private void OnDisable()
        {if(preparing){preparing=false;preparationVersion++;}}
        private void OnDestroy()
        {
            OperatorOverlayLayout.Release(PreExperimentOverlay);
            LeaveRecordingLibrary();
            DesktopDisplay.PresentationChanged-=ResetWindowInput;
            keyboardFocusFallback?.Pause();
            pendingPointerRebuild?.Pause();
            pendingBlockRefresh?.Pause();
            foreach(var raycaster in legacyRaycasters) if(raycaster!=null) raycaster.enabled=true;
            if(panel!=null) Destroy(panel);
            if(Instance==this) Instance=null;
        }
        private void OnApplicationFocus(bool focused)
        {
            if(!focused)ResetWindowInput();
        }
        private void ResetWindowInput()
        {
            editPointerHeld=false;
            int pointerId=PointerId.mousePointerId;
            if(root?.panel?.GetCapturingElement(pointerId) is VisualElement capture)capture.ReleasePointer(pointerId);
            if(panel!=null)panel.scale=DesktopDisplay.UiScale;
        }
    }
}
