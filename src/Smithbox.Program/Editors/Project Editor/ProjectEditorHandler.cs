using StudioCore.Editors.Common;
using StudioCore.Editors.FileBrowser;
using StudioCore.Editors.GparamEditor;
using StudioCore.Editors.BehaviorEditor;
using StudioCore.Editors.EmevdEditor;
using StudioCore.Editors.EsdEditor;
using StudioCore.Editors.LuaEditor;
using StudioCore.Editors.FxEditor;
using StudioCore.Editors.CutsceneEditor;
using StudioCore.Editors.HavokEditor;
using StudioCore.Editors.MapEditor;
using StudioCore.Editors.MaterialEditor;
using StudioCore.Editors.ModelEditor;
using StudioCore.Editors.ParamEditor;
using StudioCore.Editors.ProjectileEditor;
using StudioCore.Editors.SoundEditor;
using StudioCore.Editors.TextEditor;
using StudioCore.Editors.TextureViewer;
using StudioCore.Editors.TimeActEditor;
using StudioCore.Editors.Viewport;
using StudioCore.Memory;
using StudioCore.Renderer;
using StudioCore.Utilities;

namespace StudioCore.Application;

public class ProjectEditorHandler : IDisposable
{
    public ProjectEntry Project;

    public EditorScreen FocusedEditor;

    // Common Data
    public CommonData CommonData;

    // The connection to the running game, shared by the live tools (Material Reloader, World Reloader)
    private GameLink _gameLink;
    public GameLink GameLink => _gameLink ??= new GameLink(Project);

    // The running game's event flags (ER), shared by the Event Flags tool of the EMEVD, ESD and Param editors
    private EventFlagMonitor _eventFlagMonitor;
    public EventFlagMonitor EventFlagMonitor => _eventFlagMonitor ??= new EventFlagMonitor(Project);

    // Project Data
    public ProjectData ProjectData;
    public TextureData TextureData;

    // File Browser
    public FileBrowserScreen FileBrowser;

    // Map Editor
    public MapData MapData;
    public MapEditorScreen MapEditor;

    // Model Editor
    public ModelData ModelData;
    public ModelEditorScreen ModelEditor;

    // TimeAct Editor
    public TimeActData TimeActData;
    public TimeActEditorScreen TimeActEditor;

    // Param Editor
    public ParamData ParamData;
    public ParamEditorScreen ParamEditor;

    // Text Editor
    public TextData TextData;
    public TextEditorScreen TextEditor;

    // Graphics Param Editor
    public GparamData GparamData;
    public GparamEditorScreen GparamEditor;

    // Material Editor
    public MaterialData MaterialData;
    public MaterialEditorScreen MaterialEditor;

    // Texture Viewer
    public TextureViewerScreen TextureViewer;

    // Map Param Editor

    // Havok Editor
    public HavokData HavokData;
    public HavokEditorScreen HavokEditor;

    /// <summary>
    /// Whether the Behavior Editor is enabled and edits Havok behavior graphs (every Havok game but AC6, whose
    /// behbnds hold .bhv state machines)
    /// </summary>
    public bool UsesHavokBehaviorEditor()
    {
        var type = Project.Descriptor.ProjectType;

        return Project.Descriptor.EnableBehaviorEditor
            && EditorConditions.SupportsBehaviorEditor(type)
            && !EditorConditions.UsesBhvBehaviors(type);
    }

    // FX Editor
    public FxData FxData;
    public FxEditorScreen FxEditor;

    // Cutscene Editor
    public CutsceneData CutsceneData;
    public CutsceneEditorScreen CutsceneEditor;

    // Animation Editor (reads character anibnds when a character is opened, so it has no data set up front)
    public StudioCore.Editors.AnimationEditor.AnimationEditorScreen AnimationEditor;

    // Projectile Editor (reads and edits the Param Editor's params)
    public ProjectileEditorScreen ProjectileEditor;

    // FaceGen Editor (reads and edits the Param Editor's face params)
    public StudioCore.Editors.FaceGenEditor.FaceGenEditorScreen FaceGenEditor;

    // Behavior Editor (AC6 .bhv)
    public BhvData BehaviorData;
    public BehaviorEditorScreen BehaviorEditor;

    // EMEVD Editor (event scripts)
    public EmevdData EmevdData;
    public EmevdEditorScreen EmevdEditor;

    // ESD Editor (EzState machines)
    public EsdData EsdData;
    public EsdEditorScreen EsdEditor;

    // Lua Editor (AI scripts in .luabnd)
    public LuaData LuaData;
    public LuaEditorScreen LuaEditor;

    // Sound Editor (FMOD / Wwise)
    public SoundData SoundData;
    public SoundEditorScreen SoundEditor;

    // The lighting the Model and Time Act Editors' viewports borrow from a map, made when a viewport first asks
    private ViewportEnvironment _viewportEnvironment;

    public ViewportEnvironment ViewportEnvironment => _viewportEnvironment ??= new ViewportEnvironment(Project);

    /// <summary>The viewport environment if one has been made, for clearing its caches without making one</summary>
    public ViewportEnvironment ExistingViewportEnvironment => _viewportEnvironment;

    // Data tasks
    private Task<bool> _commonDataTask;
    private Task<bool> _projectDataTask;
    private Task<bool> _mapDataTask;
    private Task<bool> _modelDataTask;
    private Task<bool> _paramDataTask;
    private Task<bool> _textDataTask;
    private Task<bool> _gparamDataTask;
    private Task<bool> _materialDataTask;
    private Task<bool> _textureDataTask;
    private Task<bool> _havokDataTask;
    private Task<bool> _fxDataTask;
    private Task<bool> _cutsceneDataTask;
    private Task<bool> _behaviorDataTask;
    private Task<bool> _emevdDataTask;
    private Task<bool> _esdDataTask;
    private Task<bool> _luaDataTask;
    private Task<bool> _soundDataTask;
    private Task<bool> _timeActDataTask;

    private static readonly TimeSpan IdleUnloadTimeout = TimeSpan.FromMinutes(5);
    private readonly object _editorLifecycleLock = new();
    private readonly Dictionary<string, DateTime> _editorLastUsed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Task> _loadingEditorTasks = new(StringComparer.Ordinal);
    private ProjectInitType _initType;
    private DateTime _nextIdleCheck = DateTime.UtcNow.AddSeconds(15);

    public ProjectEditorHandler(ProjectEntry project)
    {
        Project = project;
    }

    /// <summary>
    /// Whether the editor host can show this project's editors' windows (each shows "loading" until its editor is
    /// made). The windows themselves are drawn by <see cref="EditorStub"/> from the <see cref="EditorRegistry"/>.
    /// </summary>
    public bool IsHostReady { get; private set; }

    public void InitHost()
    {
        IsHostReady = true;
    }

    public async Task<bool> InitializeData(ProjectInitType initType, bool silent)
    {
        _initType = initType;
        var tasks = new List<Task<bool>>();

        // Project data
        CommonData = new(Project);
        _commonDataTask = LoadTrace.Traced("CommonData", () => CommonData.Setup());
        tasks.Add(_commonDataTask);

        // Project data
        ProjectData = new(Project);
        _projectDataTask = LoadTrace.Traced("ProjectData", () => ProjectData.Setup());
        tasks.Add(_projectDataTask);

        // When lazy-loading is enabled (default), defer loading per-editor data until an editor is clicked
        if (initType is ProjectInitType.ProjectDefined && !CFG.Current.Program.System_Load_All_Editors_On_Startup)
        {
            bool[] baseResults = await Task.WhenAll(tasks);
            if (!silent)
                LogDataResults();
            return baseResults.All(r => r);
        }

        // Texture data 
        TextureData = new(Project);
        _textureDataTask = LoadTrace.Traced("TextureData", () => TextureData.Setup());
        tasks.Add(_textureDataTask);

        // Material data (shared dependency of the map, model and time act viewports, and the Material Editor).
        // Only started when something uses it, and always awaited: InitializeEditors reads MaterialData, which an
        // unawaited task might not have assigned yet.
        var needsMaterialData =
            initType is ProjectInitType.ProjectDefined ||
            (initType is ProjectInitType.MapEditorOnly && Project.Descriptor.EnableMapEditor);

        if (needsMaterialData)
        {
            _materialDataTask = LoadTrace.Traced("MaterialData", () => Task.Run(async () =>
            {
                MaterialData = new(Project);
                return await MaterialData.Setup();
            }));

            tasks.Add(_materialDataTask);
        }

        // Map
        if (Project.Descriptor.EnableMapEditor &&
            initType is ProjectInitType.ProjectDefined or ProjectInitType.MapEditorOnly)
        {
            MapData = new(Project);
            _mapDataTask = LoadTrace.Traced("MapData", () => MapData.Setup());
            tasks.Add(_mapDataTask);
        }

        // Model
        if (Project.Descriptor.EnableModelEditor &&
            initType is ProjectInitType.ProjectDefined)
        {
            ModelData = new(Project);
            _modelDataTask = LoadTrace.Traced("ModelData", () => ModelData.Setup());
            tasks.Add(_modelDataTask);
        }

        // Time Act
        if (Project.Descriptor.EnableTimeActEditor &&
            initType is ProjectInitType.ProjectDefined)
        {
            TimeActData = new(Project);
            _timeActDataTask = LoadTrace.Traced("TimeActData", () => TimeActData.Setup());
            tasks.Add(_timeActDataTask);
        }

        // Param
        if (Project.Descriptor.EnableParamEditor &&
            initType is ProjectInitType.ProjectDefined or ProjectInitType.ParamEditorOnly)
        {
            ParamData = new(Project);
            _paramDataTask = LoadTrace.Traced("ParamData", () => ParamData.Setup());
            tasks.Add(_paramDataTask);
        }

        // Text
        if (Project.Descriptor.EnableTextEditor &&
            initType is ProjectInitType.ProjectDefined or ProjectInitType.TextEditorOnly)
        {
            TextData = new(Project);
            // Auxiliary projects (TextEditorOnly) skip the background load of the other languages
            _textDataTask = LoadTrace.Traced("TextData", () => TextData.Setup(preloadOtherLanguages: initType is ProjectInitType.ProjectDefined));
            tasks.Add(_textDataTask);
        }

        // Gparam
        if (Project.Descriptor.EnableGparamEditor &&
            initType is ProjectInitType.ProjectDefined)
        {
            GparamData = new(Project);
            _gparamDataTask = LoadTrace.Traced("GparamData", () => GparamData.Setup());
            tasks.Add(_gparamDataTask);
        }

        // Havok Data (also for the Behavior Editor, which edits Havok behaviors outside AC6)
        if ((Project.Descriptor.EnableHavokEditor || UsesHavokBehaviorEditor()) &&
            initType is ProjectInitType.ProjectDefined)
        {
            HavokData = new(Project);
            _havokDataTask = LoadTrace.Traced("HavokData", () => HavokData.Setup());
            tasks.Add(_havokDataTask);
        }

        // FX
        if (Project.Descriptor.EnableFxEditor &&
            EditorConditions.SupportsFxEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            FxData = new(Project);
            _fxDataTask = LoadTrace.Traced("FxData", () => FxData.Setup());
            tasks.Add(_fxDataTask);
        }

        // Cutscenes (MQB)
        if (Project.Descriptor.EnableCutsceneEditor &&
            EditorConditions.SupportsCutsceneEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            CutsceneData = new(Project);
            _cutsceneDataTask = LoadTrace.Traced("CutsceneData", () => CutsceneData.Setup());
            tasks.Add(_cutsceneDataTask);
        }

        // Behavior (AC6 .bhv; the other games' Havok behaviors use the Havok Data)
        if (Project.Descriptor.EnableBehaviorEditor &&
            EditorConditions.UsesBhvBehaviors(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            BehaviorData = new(Project);
            _behaviorDataTask = LoadTrace.Traced("BehaviorData", () => BehaviorData.Setup());
            tasks.Add(_behaviorDataTask);
        }

        // EMEVD (event scripts)
        if (Project.Descriptor.EnableEmevdEditor &&
            EditorConditions.SupportsEmevdEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            EmevdData = new(Project);
            _emevdDataTask = LoadTrace.Traced("EmevdData", () => EmevdData.Setup());
            tasks.Add(_emevdDataTask);
        }

        // ESD (EzState machines)
        if (Project.Descriptor.EnableEsdEditor &&
            EditorConditions.SupportsEsdEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            EsdData = new(Project);
            _esdDataTask = LoadTrace.Traced("EsdData", () => EsdData.Setup());
            tasks.Add(_esdDataTask);
        }

        // Lua (AI scripts in .luabnd)
        if (Project.Descriptor.EnableLuaEditor &&
            EditorConditions.SupportsLuaEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            LuaData = new(Project);
            _luaDataTask = LoadTrace.Traced("LuaData", () => LuaData.Setup());
            tasks.Add(_luaDataTask);
        }

        // Sound (FMOD / Wwise)
        if (Project.Descriptor.EnableSoundEditor &&
            EditorConditions.SupportsSoundEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            SoundData = new(Project);
            _soundDataTask = LoadTrace.Traced("SoundData", () => SoundData.Setup());
            tasks.Add(_soundDataTask);
        }

        bool[] results = await Task.WhenAll(tasks);

        if (!silent)
            LogDataResults();

        return results.All(r => r);
    }

    public void LogDataResults()
    {
        LogDataResult(_commonDataTask, "PROJECT_Data_Setup_Common_Data_PASS", "PROJECT_Data_Setup_Common_Data_FAIL");
        LogDataResult(_projectDataTask, "PROJECT_Data_Setup_Project_Data_PASS", "PROJECT_Data_Setup_Project_Data_FAIL");
        LogDataResult(_mapDataTask, "PROJECT_Data_Setup_Map_Data_PASS", "PROJECT_Data_Setup_Map_Data_FAIL");
        LogDataResult(_modelDataTask, "PROJECT_Data_Setup_Model_Data_PASS", "PROJECT_Data_Setup_Model_Data_FAIL");
        LogDataResult(_timeActDataTask, "PROJECT_Data_Setup_TimeAct_Data_PASS", "PROJECT_Data_Setup_TimeAct_Data_FAIL");
        LogDataResult(_materialDataTask, "PROJECT_Data_Setup_Material_Data_PASS", "PROJECT_Data_Setup_Material_Data_FAIL");
        LogDataResult(_paramDataTask, "PROJECT_Data_Setup_Param_Data_PASS", "PROJECT_Data_Setup_Param_Data_FAIL");
        LogDataResult(_textDataTask, "PROJECT_Data_Setup_Text_Data_PASS", "PROJECT_Data_Setup_Text_Data_FAIL");
        LogDataResult(_gparamDataTask, "PROJECT_Data_Setup_Gparam_Data_PASS", "PROJECT_Data_Setup_Gparam_Data_FAIL");
        LogDataResult(_textureDataTask, "PROJECT_Data_Setup_Texture_Data_PASS", "PROJECT_Data_Setup_Texture_Data_FAIL");
        LogDataResult(_havokDataTask, "PROJECT_Data_Setup_Havok_Data_PASS", "PROJECT_Data_Setup_Havok_Data_FAIL");
        LogDataResult(_fxDataTask, "PROJECT_Data_Setup_Fx_Data_PASS", "PROJECT_Data_Setup_Fx_Data_FAIL");
        LogDataResult(_cutsceneDataTask, "PROJECT_Data_Setup_Cutscene_Data_PASS", "PROJECT_Data_Setup_Cutscene_Data_FAIL");
        LogDataResult(_behaviorDataTask, "PROJECT_Data_Setup_Behavior_Data_PASS", "PROJECT_Data_Setup_Behavior_Data_FAIL");
        LogDataResult(_emevdDataTask, "PROJECT_Data_Setup_Emevd_Data_PASS", "PROJECT_Data_Setup_Emevd_Data_FAIL");
        LogDataResult(_esdDataTask, "PROJECT_Data_Setup_Esd_Data_PASS", "PROJECT_Data_Setup_Esd_Data_FAIL");
        LogDataResult(_luaDataTask, "PROJECT_Data_Setup_Lua_Data_PASS", "PROJECT_Data_Setup_Lua_Data_FAIL");
        LogDataResult(_soundDataTask, "PROJECT_Data_Setup_Sound_Data_PASS", "PROJECT_Data_Setup_Sound_Data_FAIL");
    }

    /// <summary>
    /// Logs a data task's outcome, as an error if it failed. Tasks that weren't started are skipped.
    /// </summary>
    private void LogDataResult(Task<bool> task, string passKey, string failKey)
    {
        if (task == null)
            return;

        if (task.IsCompletedSuccessfully && task.Result)
            Smithbox.Log(this, LOC.Get(passKey));
        else
            Smithbox.LogError(this, LOC.Get(failKey));
    }

    public void InitializeEditors(ProjectInitType initType)
    {
        if (initType is ProjectInitType.ProjectDefined && !CFG.Current.Program.System_Load_All_Editors_On_Startup)
            return;

        EditorScreen firstEditor = null;

        if (Project.Descriptor.EnableFileBrowser &&
            initType is ProjectInitType.ProjectDefined)
        {
            FileBrowser = new FileBrowserScreen(Project);
            firstEditor ??= FileBrowser;
        }

        if (MapData != null)
        {
            MapEditor = new MapEditorScreen(Project);
            firstEditor ??= MapEditor;
        }

        if (ModelData != null)
        {
            ModelEditor = new ModelEditorScreen(Project);
            firstEditor ??= ModelEditor;
        }

        if (TimeActData != null)
        {
            TimeActEditor = new TimeActEditorScreen(Project);
            firstEditor ??= TimeActEditor;
        }

        if (ParamData != null)
        {
            ParamEditor = new ParamEditorScreen(Project);
            firstEditor ??= ParamEditor;
        }

        // No data of its own: the Param Editor's params, so it is made with the Param Editor
        if (ParamData != null && ParamEditor != null &&
            Project.Descriptor.EnableProjectileEditor &&
            EditorConditions.SupportsProjectileEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            ProjectileEditor = new ProjectileEditorScreen(Project);
            firstEditor ??= ProjectileEditor;
        }

        // The same: the Param Editor's face params
        if (ParamData != null && ParamEditor != null &&
            Project.Descriptor.EnableFaceGenEditor &&
            EditorConditions.SupportsFaceGenEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            FaceGenEditor = new StudioCore.Editors.FaceGenEditor.FaceGenEditorScreen(Project);
            firstEditor ??= FaceGenEditor;
        }

        if (TextData != null)
        {
            TextEditor = new TextEditorScreen(Project);
            firstEditor ??= TextEditor;
        }

        if (GparamData != null)
        {
            GparamEditor = new GparamEditorScreen(Project);
            firstEditor ??= GparamEditor;
        }

        if (MaterialData != null &&
            Project.Descriptor.EnableMaterialEditor &&
            initType is ProjectInitType.ProjectDefined)
        {
            MaterialEditor = new MaterialEditorScreen(Project);
            firstEditor ??= MaterialEditor;
        }

        if (TextureData != null)
        {
            TextureViewer = new TextureViewerScreen(Project);
            firstEditor ??= TextureViewer;
        }

        if (HavokData != null && Project.Descriptor.EnableHavokEditor)
        {
            HavokEditor = new HavokEditorScreen(Project);
            firstEditor ??= HavokEditor;
        }

        if (FxData != null)
        {
            FxEditor = new FxEditorScreen(Project);
            firstEditor ??= FxEditor;
        }

        if (CutsceneData != null)
        {
            CutsceneEditor = new CutsceneEditorScreen(Project);
            firstEditor ??= CutsceneEditor;
        }

        if (Project.Descriptor.EnableAnimationEditor &&
            EditorConditions.SupportsAnimationEditor(Project.Descriptor.ProjectType) &&
            initType is ProjectInitType.ProjectDefined)
        {
            AnimationEditor = new StudioCore.Editors.AnimationEditor.AnimationEditorScreen(Project);
            firstEditor ??= AnimationEditor;
        }

        if (BehaviorData != null || (HavokData != null && UsesHavokBehaviorEditor()))
        {
            BehaviorEditor = new BehaviorEditorScreen(Project);
            firstEditor ??= BehaviorEditor;
        }

        if (EmevdData != null)
        {
            EmevdEditor = new EmevdEditorScreen(Project);
            firstEditor ??= EmevdEditor;
        }

        if (EsdData != null)
        {
            EsdEditor = new EsdEditorScreen(Project);
            firstEditor ??= EsdEditor;
        }

        if (LuaData != null)
        {
            LuaEditor = new LuaEditorScreen(Project);
            firstEditor ??= LuaEditor;
        }

        if (SoundData != null)
        {
            SoundEditor = new SoundEditorScreen(Project);
            firstEditor ??= SoundEditor;
        }

        FocusedEditor = firstEditor;

        var now = DateTime.UtcNow;
        lock (_editorLifecycleLock)
        {
            foreach (var entry in EditorRegistry.Entries)
            {
                if (entry.Screen(this) != null)
                    _editorLastUsed[entry.Id] = now;
            }
        }
    }

    /// <summary>
    /// Makes an editor the one the editor host shows.
    /// </summary>
    /// <returns>Whether the editor is one of this project's top-level editors.</returns>
    public bool FocusEditorWindow(EditorScreen editor)
    {
        var entry = EditorRegistry.FindByScreen(this, editor);

        if (entry == null)
            return false;

        return Smithbox.Orchestrator.ActivateEditor(entry.Id);
    }

    #region Lazy Loading & Idle Unload

    public void MarkEditorUsed(string id)
    {
        if (string.IsNullOrEmpty(id))
            return;

        lock (_editorLifecycleLock)
            _editorLastUsed[id] = DateTime.UtcNow;
    }

    public void EnsureEditorLoaded(string id)
    {
        _ = EnsureEditorLoadedAsync(id);
    }

    public Task<bool> EnsureEditorLoadedAsync(string id)
    {
        if (string.IsNullOrEmpty(id) || Project.IsAuxiliary)
            return Task.FromResult(false);

        var entry = EditorRegistry.FindById(id);
        if (entry == null || !entry.IsAvailable(Project))
            return Task.FromResult(false);

        if (entry.Screen(this) != null)
        {
            MarkEditorUsed(id);
            return Task.FromResult(true);
        }

        Task loadTask;
        lock (_editorLifecycleLock)
        {
            if (entry.Screen(this) != null)
            {
                _editorLastUsed[id] = DateTime.UtcNow;
                return Task.FromResult(true);
            }

            if (!_loadingEditorTasks.TryGetValue(id, out loadTask))
            {
                loadTask = Task.Run(async () =>
                {
                    try
                    {
                        await LoadEditorAsync(id);
                        MarkEditorUsed(id);
                    }
                    catch (Exception e)
                    {
                        Smithbox.LogError(this, $"Failed to load editor '{id}' on demand", Logger.LogPriority.High, e);
                    }
                    finally
                    {
                        lock (_editorLifecycleLock)
                            _loadingEditorTasks.Remove(id);
                    }
                });
                _loadingEditorTasks[id] = loadTask;
            }
        }

        return AwaitLoadAsync(entry, loadTask);
    }

    private async Task<bool> AwaitLoadAsync(EditorEntry entry, Task loadTask)
    {
        await loadTask;
        return entry.Screen(this) != null;
    }

    public bool TryUnloadEditor(string id, out string reason)
    {
        reason = null;
        var entry = EditorRegistry.FindById(id);
        if (entry == null)
        {
            reason = $"Unknown editor '{id}'.";
            return false;
        }

        var screen = entry.Screen(this);
        if (screen == null)
        {
            reason = "Editor is not loaded.";
            return false;
        }

        lock (_editorLifecycleLock)
        {
            if (_loadingEditorTasks.ContainsKey(id))
            {
                reason = "Editor is currently loading.";
                return false;
            }
        }

        if (screen.GetUnsavedFiles().Count > 0 || screen.IsSavingUnsaved)
        {
            reason = "Editor has unsaved changes.";
            return false;
        }

        if (id == "param" && (ProjectileEditor != null || FaceGenEditor != null))
        {
            reason = "Param Editor is required while Projectile or FaceGen Editor is loaded.";
            return false;
        }

        if (!UnloadEditor(id))
        {
            reason = "Editor could not be unloaded.";
            return false;
        }

        if (FocusedEditor == screen)
            FocusedEditor = null;

        ReleaseUnusedSharedData();
        GC.Collect(2, GCCollectionMode.Optimized, false);
        return true;
    }

    private Task<bool> EnsureDataAsync(ref Task<bool> taskField, Func<Task<bool>> factory)
    {
        lock (_editorLifecycleLock)
        {
            if (taskField != null)
                return taskField;
            taskField = factory();
            return taskField;
        }
    }

    private Task<bool> EnsureTextureDataAsync() =>
        EnsureDataAsync(ref _textureDataTask, () =>
        {
            TextureData ??= new(Project);
            return TextureData.Setup();
        });

    private Task<bool> EnsureMaterialDataAsync() =>
        EnsureDataAsync(ref _materialDataTask, async () =>
        {
            await EnsureTextureDataAsync();
            MaterialData ??= new(Project);
            return await MaterialData.Setup();
        });

    private Task<bool> EnsureParamDataAsync() =>
        EnsureDataAsync(ref _paramDataTask, () =>
        {
            ParamData ??= new(Project);
            return ParamData.Setup();
        });

    private Task<bool> EnsureHavokDataAsync() =>
        EnsureDataAsync(ref _havokDataTask, () =>
        {
            HavokData ??= new(Project);
            return HavokData.Setup();
        });

    private async Task LoadEditorAsync(string id)
    {
        switch (id)
        {
            case "file":
                FileBrowser ??= new FileBrowserScreen(Project);
                break;

            case "map":
                await Task.WhenAll(
                    EnsureMaterialDataAsync(),
                    EnsureTextureDataAsync(),
                    EnsureDataAsync(ref _mapDataTask, () => { MapData ??= new(Project); return MapData.Setup(); }));
                MapEditor ??= new MapEditorScreen(Project);
                break;

            case "model":
                await Task.WhenAll(
                    EnsureMaterialDataAsync(),
                    EnsureTextureDataAsync(),
                    EnsureDataAsync(ref _modelDataTask, () => { ModelData ??= new(Project); return ModelData.Setup(); }));
                ModelEditor ??= new ModelEditorScreen(Project);
                break;

            case "tae":
                await Task.WhenAll(
                    EnsureMaterialDataAsync(),
                    EnsureTextureDataAsync(),
                    EnsureDataAsync(ref _timeActDataTask, () => { TimeActData ??= new(Project); return TimeActData.Setup(); }));
                TimeActEditor ??= new TimeActEditorScreen(Project);
                break;

            case "param":
                await Task.WhenAll(EnsureTextureDataAsync(), EnsureParamDataAsync());
                ParamEditor ??= new ParamEditorScreen(Project);
                break;

            case "projectile":
                await Task.WhenAll(EnsureMaterialDataAsync(), EnsureTextureDataAsync(), EnsureParamDataAsync());
                ParamEditor ??= new ParamEditorScreen(Project);
                ProjectileEditor ??= new ProjectileEditorScreen(Project);
                break;

            case "facegen":
                await Task.WhenAll(EnsureMaterialDataAsync(), EnsureTextureDataAsync(), EnsureParamDataAsync());
                ParamEditor ??= new ParamEditorScreen(Project);
                FaceGenEditor ??= new StudioCore.Editors.FaceGenEditor.FaceGenEditorScreen(Project);
                break;

            case "text":
                await EnsureDataAsync(ref _textDataTask, () => { TextData ??= new(Project); return TextData.Setup(preloadOtherLanguages: true); });
                TextEditor ??= new TextEditorScreen(Project);
                break;

            case "gparam":
                await EnsureDataAsync(ref _gparamDataTask, () => { GparamData ??= new(Project); return GparamData.Setup(); });
                GparamEditor ??= new GparamEditorScreen(Project);
                break;

            case "material":
                await EnsureMaterialDataAsync();
                MaterialEditor ??= new MaterialEditorScreen(Project);
                break;

            case "texture":
                await EnsureTextureDataAsync();
                TextureViewer ??= new TextureViewerScreen(Project);
                break;

            case "hkx":
                await EnsureHavokDataAsync();
                HavokEditor ??= new HavokEditorScreen(Project);
                break;

            case "fx":
                await Task.WhenAll(
                    EnsureTextureDataAsync(),
                    EnsureDataAsync(ref _fxDataTask, () => { FxData ??= new(Project); return FxData.Setup(); }));
                FxEditor ??= new FxEditorScreen(Project);
                break;

            case "cutscene":
                await Task.WhenAll(
                    EnsureMaterialDataAsync(),
                    EnsureTextureDataAsync(),
                    EnsureDataAsync(ref _cutsceneDataTask, () => { CutsceneData ??= new(Project); return CutsceneData.Setup(); }));
                CutsceneEditor ??= new CutsceneEditorScreen(Project);
                break;

            case "animation":
                await Task.WhenAll(EnsureMaterialDataAsync(), EnsureTextureDataAsync());
                AnimationEditor ??= new StudioCore.Editors.AnimationEditor.AnimationEditorScreen(Project);
                break;

            case "behavior":
                if (EditorConditions.UsesBhvBehaviors(Project.Descriptor.ProjectType))
                    await EnsureDataAsync(ref _behaviorDataTask, () => { BehaviorData ??= new(Project); return BehaviorData.Setup(); });
                else
                    await EnsureHavokDataAsync();
                BehaviorEditor ??= new BehaviorEditorScreen(Project);
                break;

            case "emevd":
                await EnsureDataAsync(ref _emevdDataTask, () => { EmevdData ??= new(Project); return EmevdData.Setup(); });
                EmevdEditor ??= new EmevdEditorScreen(Project);
                break;

            case "esd":
                await EnsureDataAsync(ref _esdDataTask, () => { EsdData ??= new(Project); return EsdData.Setup(); });
                EsdEditor ??= new EsdEditorScreen(Project);
                break;

            case "lua":
                await EnsureDataAsync(ref _luaDataTask, () => { LuaData ??= new(Project); return LuaData.Setup(); });
                LuaEditor ??= new LuaEditorScreen(Project);
                break;

            case "sound":
                await EnsureDataAsync(ref _soundDataTask, () => { SoundData ??= new(Project); return SoundData.Setup(); });
                SoundEditor ??= new SoundEditorScreen(Project);
                break;
        }
    }

    public void UpdateIdleUnload()
    {
        if (_initType != ProjectInitType.ProjectDefined || Project.IsAuxiliary)
            return;

        var now = DateTime.UtcNow;
        if (now < _nextIdleCheck)
            return;
        _nextIdleCheck = now.AddSeconds(15);

        bool unloadedAny = false;
        var activeId = Smithbox.Orchestrator?.ActiveEditorId;

        foreach (var entry in EditorRegistry.Entries)
        {
            var screen = entry.Screen(this);
            if (screen == null)
                continue;

            // Keep the currently active editor alive
            if (entry.Id == activeId)
            {
                MarkEditorUsed(entry.Id);
                continue;
            }

            lock (_editorLifecycleLock)
            {
                if (_loadingEditorTasks.ContainsKey(entry.Id))
                    continue;
            }

            // Never discard unsaved user edits
            if (screen.GetUnsavedFiles().Count > 0 || screen.IsSavingUnsaved)
                continue;

            // Keep ParamEditor alive while ProjectileEditor or FaceGenEditor is still loaded
            if (entry.Id == "param" && (ProjectileEditor != null || FaceGenEditor != null))
                continue;

            DateTime lastUsed;
            lock (_editorLifecycleLock)
            {
                if (!_editorLastUsed.TryGetValue(entry.Id, out lastUsed))
                {
                    _editorLastUsed[entry.Id] = now;
                    continue;
                }
            }

            if (now - lastUsed < IdleUnloadTimeout)
                continue;

            if (UnloadEditor(entry.Id))
            {
                if (FocusedEditor == screen)
                    FocusedEditor = null;
                unloadedAny = true;
            }
        }

        if (unloadedAny)
        {
            ReleaseUnusedSharedData();
            GC.Collect(2, GCCollectionMode.Optimized, false);
        }
    }

    private bool UnloadEditor(string id)
    {
        switch (id)
        {
            case "file":
                FileBrowser = null;
                return true;

            case "map":
                MapEditor?.ViewHandler?.DisposeViews();
                MapEditor = null;
                MapData?.Dispose();
                MapData = null;
                _mapDataTask = null;
                return true;

            case "model":
                ModelEditor?.ViewHandler?.DisposeViews();
                ModelEditor = null;
                ModelData?.Dispose();
                ModelData = null;
                _modelDataTask = null;
                return true;

            case "tae":
                TimeActEditor?.ViewHandler?.DisposeViews();
                TimeActEditor = null;
                TimeActData?.Dispose();
                TimeActData = null;
                _timeActDataTask = null;
                return true;

            case "param":
                ParamEditor = null;
                ParamData?.Dispose();
                ParamData = null;
                _paramDataTask = null;
                return true;

            case "projectile":
                ProjectileEditor?.Dispose();
                ProjectileEditor = null;
                return true;

            case "facegen":
                FaceGenEditor?.Dispose();
                FaceGenEditor = null;
                return true;

            case "text":
                TextEditor = null;
                TextData?.Dispose();
                TextData = null;
                _textDataTask = null;
                return true;

            case "gparam":
                GparamEditor?.ViewHandler?.DisposeViews();
                GparamEditor = null;
                GparamData?.Dispose();
                GparamData = null;
                _gparamDataTask = null;
                return true;

            case "material":
                MaterialEditor = null;
                return true;

            case "texture":
                TextureViewer = null;
                return true;

            case "hkx":
                HavokEditor = null;
                if (BehaviorEditor == null || UsesHavokBehaviorEditor() == false)
                {
                    HavokData?.Dispose();
                    HavokData = null;
                    _havokDataTask = null;
                }
                return true;

            case "fx":
                FxEditor?.Dispose();
                FxEditor = null;
                FxData?.Dispose();
                FxData = null;
                _fxDataTask = null;
                return true;

            case "cutscene":
                CutsceneEditor?.Dispose();
                CutsceneEditor = null;
                CutsceneData?.Dispose();
                CutsceneData = null;
                _cutsceneDataTask = null;
                return true;

            case "animation":
                AnimationEditor?.Dispose();
                AnimationEditor = null;
                return true;

            case "behavior":
                BehaviorEditor?.Dispose();
                BehaviorEditor = null;
                BehaviorData?.Dispose();
                BehaviorData = null;
                _behaviorDataTask = null;
                if (HavokEditor == null)
                {
                    HavokData?.Dispose();
                    HavokData = null;
                    _havokDataTask = null;
                }
                return true;

            case "emevd":
                EmevdEditor = null;
                EmevdData?.Dispose();
                EmevdData = null;
                _emevdDataTask = null;
                return true;

            case "esd":
                EsdEditor = null;
                EsdData?.Dispose();
                EsdData = null;
                _esdDataTask = null;
                return true;

            case "lua":
                LuaEditor?.Viewer?.Dispose();
                LuaEditor = null;
                LuaData?.Dispose();
                LuaData = null;
                _luaDataTask = null;
                return true;

            case "sound":
                SoundEditor?.Dispose();
                SoundEditor = null;
                SoundData?.Dispose();
                SoundData = null;
                _soundDataTask = null;
                return true;

            default:
                return false;
        }
    }

    private void ReleaseUnusedSharedData()
    {
        bool needsMaterial =
            MapEditor != null || ModelEditor != null || TimeActEditor != null ||
            MaterialEditor != null || CutsceneEditor != null || AnimationEditor != null ||
            ProjectileEditor != null || FaceGenEditor != null;

        if (!needsMaterial && MaterialData != null)
        {
            MaterialData.Dispose();
            MaterialData = null;
            _materialDataTask = null;
        }

        bool needsTexture =
            needsMaterial || TextureViewer != null || ParamEditor != null || FxEditor != null;

        if (!needsTexture && TextureData != null)
        {
            TextureData.Dispose();
            TextureData = null;
            _textureDataTask = null;
        }
    }

    #endregion

    #region Dispose

    public void Dispose()
    {
        // The editors' viewports first: their render pipelines' queues are registered with the global renderer, so
        // they would keep running (and their GPU targets stay allocated) after the project is gone
        MapEditor?.ViewHandler?.DisposeViews();
        ModelEditor?.ViewHandler?.DisposeViews();
        TimeActEditor?.ViewHandler?.DisposeViews();
        GparamEditor?.ViewHandler?.DisposeViews();
        LuaEditor?.Viewer?.Dispose();
        BehaviorEditor?.Dispose();

        ModelPreviewCache.Release(Project);

        _eventFlagMonitor = null;
        _gameLink?.Detach();
        _gameLink = null;

        CommonData?.Dispose();
        ProjectData?.Dispose();

        MapData?.Dispose();
        ModelData?.Dispose();
        TimeActData?.Dispose();
        ParamData?.Dispose();
        TextData?.Dispose();
        GparamData?.Dispose();
        MaterialData?.Dispose();
        TextureData?.Dispose();
        HavokData?.Dispose();
        FxData?.Dispose();
        CutsceneData?.Dispose();
        BehaviorData?.Dispose();
        EmevdData?.Dispose();
        EsdData?.Dispose();
        LuaData?.Dispose();

        // The Sound Editor's player holds an SDL audio device and maybe a decoder process
        SoundEditor?.Dispose();
        SoundData?.Dispose();

        // The FX Editor's debug shapes hold GPU buffers, and its viewport a render pipeline
        FxEditor?.Dispose();

        // The Cutscene Editor's actors hold meshes and animators, its lines GPU buffers, its viewport a render pipeline
        CutsceneEditor?.Dispose();

        // The Animation Editor's character mesh, animators and viewport
        AnimationEditor?.Dispose();

        // The Projectile Editor's lines and effects hold GPU buffers, its viewport a render pipeline
        ProjectileEditor?.Dispose();

        // The FaceGen Editor's character mesh, and its viewport's render pipeline
        FaceGenEditor?.Dispose();

        _viewportEnvironment?.Dispose();
        _viewportEnvironment = null;
        GC.SuppressFinalize(this);
    }
    #endregion
}
