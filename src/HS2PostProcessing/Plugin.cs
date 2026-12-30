using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HS2PostProcessing.Core;
using HS2PostProcessing.Modules;
using HS2PostProcessing.UI;
using KKAPI;
using KKAPI.Studio;
using KKAPI.Studio.SaveLoad;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace HS2PostProcessing
{
    /// <summary>
    /// The composition root: builds the stack, the modules, the presets and the window, and runs them.
    ///
    /// The look lives in modules (one per feature, see Core/Module.cs) and travels in presets and
    /// Studio scenes. BepInEx config only holds preferences of the install: hotkeys, the window, the
    /// presets folder and which preset loads by default.
    ///
    /// The plugin takes Graphics' GUID: it replaces Graphics, and a scene's data is filed under the
    /// GUID that saved it, so Graphics' scenes reach this plugin (see SceneData). Its config is
    /// Graphics' too (ore.graphics.cfg, the plugin's own Config, which is what F1 lists): what
    /// Graphics had keeps the section and name it had there, so an install carries on with its keys,
    /// folders and filters, and what is new is added beside them.
    /// </summary>
    [BepInPlugin(GUID, PluginName, Version)]
    [BepInDependency(KoikatuAPI.GUID, "1.43")]
    // Loaded first when installed, so the screenshot engine can hook them.
    [BepInDependency("com.bepis.bepinex.screenshotmanager", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.joan6694.illusionplugins.videoexport", BepInDependency.DependencyFlags.SoftDependency)]
    // One source for both games (Graphics' AIGraphics and HS2Graphics): the AI symbol marks the few
    // places where AI-Shoujo differs. Its Studio has the same name as Honey Select 2's.
    [BepInProcess("StudioNEOV2")]
#if AI
    [BepInProcess("AI-Syoujyo")]
#else
    [BepInProcess("HoneySelect2")]
#endif
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "ore.graphics";
        public const string PluginName = "Graphics";
        public const string Version = "3.0.3";
        // Where 3.0.0 kept its config, and the name before that (see FormerConfig).
        private static readonly string[] FormerConfigNames = { "HS2PostProcessing.cfg", "itsnt.hs2postprocessing.cfg" };

        internal static Plugin Instance { get; private set; }
        internal static new ManualLogSource Logger { get; private set; }

        internal RenderContext Context { get; private set; }
        internal IReadOnlyList<Module> Modules => _modules;
        internal PresetStore Presets { get; private set; }
        internal ConfigFile Settings { get; private set; }
        internal FormerConfig Former { get; private set; }
        internal WindowSettings Window { get; private set; }

        internal ConfigEntry<string> DefaultPreset { get; private set; }
        internal ConfigEntry<string> DefaultMainGame { get; private set; }
        internal ConfigEntry<string> DefaultMaker { get; private set; }
        internal ConfigEntry<string> DefaultTitle { get; private set; }
        internal ConfigEntry<string> DefaultVr { get; private set; }
        internal ConfigEntry<string> PresetFolder { get; private set; }
        internal ConfigEntry<string> LensDirtFolder { get; private set; }
        internal ConfigEntry<string> CubemapFolder { get; private set; }
        internal ConfigEntry<string> CookieFolder { get; private set; }
        internal ConfigEntry<bool> SyncLightSelection { get; private set; }
        internal ConfigEntry<bool> AutoExpandLightSelection { get; private set; }
        internal Dictionary<string, ConfigEntry<bool>> PresetFilters { get; } = new Dictionary<string, ConfigEntry<bool>>();
        private ConfigEntry<KeyboardShortcut> _windowKey;
        private ConfigEntry<KeyboardShortcut> _bypassKey;
        private ConfigEntry<KeyboardShortcut> _dofKey;
        private UI.StudioToolbar _toolbar;
        private bool _windowShown;

        private Module[] _modules;
        private EnvironmentLighting _ambient;
        private Modules.DepthOfField _dof;
        private MainWindow _window;
        private float _saveConfigAt;
        private bool _dofShown;
        private bool _dofSyncPush;

        private void Awake()
        {
            Instance = this;
            Logger = base.Logger;

            Settings = Config;
            Former = new FormerConfig(FormerConfigNames.Select(n => Path.Combine(Paths.ConfigPath, n)).ToArray());
            // A dragged slider in the window would otherwise rewrite the .cfg every frame.
            Settings.SaveOnConfigSet = false;
            Settings.SettingChanged += (s, e) => _saveConfigAt = Time.unscaledTime + 1f;

            // Graphics' sections and names for what it had (its key was a KeyCode, which reads as a
            // shortcut of that one key); the last two names of each Carry are where 3.0.0 kept it.
            _windowKey = Former.Carry(Settings.Bind("Keybind", "Keyboard Shortcut", new KeyboardShortcut(KeyCode.F5),
                "Show or hide the window."), "Keys", "Open Window");
            _bypassKey = Former.Carry(Settings.Bind("Keybind", "Compare With Game", new KeyboardShortcut(KeyCode.F7, KeyCode.LeftControl),
                "Switch to the game's own post-processing and back, for A/B comparison."), "Keys", "Compare With Game");
            _dofKey = Former.Carry(Settings.Bind("Keybind", "DoF Toggle Shortcut", new KeyboardShortcut(KeyCode.D, KeyCode.LeftShift),
                "Switch depth of field off and on."), "Keys", "Toggle Depth of Field");
            PresetFolder = Former.Carry(Settings.Bind("Folders Config", "Preset Location", Path.Combine(Paths.GameRootPath, "presets"),
                "Where presets are stored."), "Presets", "Folder");
            MoveOldPresets();
            LensDirtFolder = Former.Carry(Settings.Bind("Folders Config", "Lens dirt texture path", Path.Combine(Paths.GameRootPath, "lensdirts"),
                "Where lens dirt textures (.png) are stored."), "Folders", "Lens Dirt");
            DefaultPreset = Former.Carry(Settings.Bind("Presets", "Default", "",
                "Loaded at startup and for every scene that has no look of its own. Empty uses Resources/defaults/<MODE>.default beside the plugin DLL, then built-in defaults."), "Presets", "Default");
            DefaultMainGame = Former.Carry(Settings.Bind("Presets", "Default Main Game", "",
                "Loaded when a scene loads outside Studio and VR is off. Empty means Default above."), "Presets", "Default Main Game");
            DefaultMaker = Former.Carry(Settings.Bind("Presets", "Default Maker", "",
                "Loaded when the Maker (character editor) loads. Empty means Default above."), "Presets", "Default Maker");
            DefaultTitle = Former.Carry(Settings.Bind("Presets", "Default Title", "",
                "Loaded for the NightPool lobby. Empty means Default above."), "Presets", "Default Title");
            DefaultVr = Former.Carry(Settings.Bind("Presets", "Default VR", "",
                "Loaded when VR is active outside Studio. Empty means Default above."), "Presets", "Default VR");
            SyncLightSelection = Former.Carry(Settings.Bind("Studio", "Sync Light Selection with Studio", true,
                "Selecting a light in Studio selects it in the window's light list, and clicking one in the list selects it in Studio."), "Studio", "Sync Light Selection");
            AutoExpandLightSelection = Former.Carry(Settings.Bind("Studio", "Auto-Expand Light Selection in Inspector", true,
                "A light selected in Studio brings the window to its list and opens the folder it sits in."), "Studio", "Auto-Expand Light Selection");
            foreach (var f in Core.GraphicsPresets.Filters)
                PresetFilters[f.Key] = Former.Carry(Settings.Bind("Preset Filters", f.Key, f.Default,
                    "Loading a preset: tick to load this, untick to keep the current value. Applies to Graphics presets and this plugin's own."), "Preset Filters", f.Key);

            Rendering.PostProcessResources resources = ResourceLoader.Load();
            if (resources == null)
            {
                Logger.LogError("PPv2 resources failed to load - the plugin stays inactive.");
                enabled = false;
                return;
            }

            // Before any scene, so our shaders' keywords are registered while there is room (see Bundles).
            Bundles.PreloadShaders();

            Context = new RenderContext(resources);
            Context.CameraChanged += MarkAllDirty;

            // Skin in the game's own mirrors (MirrorReflection, NiceMirror, MonPlane) is scattered too.
            Effects.Skin.SSSMirrorHooks.Install(new HarmonyLib.Harmony(GUID));
            gameObject.AddComponent<Effects.Skin.SmartphoneSSSScanner>();
            Core.LuxWaterFix.Install(new HarmonyLib.Harmony(GUID));

            // Every feature, in the order the window lists them within a tab or sub-tab.
            Window = new WindowSettings();
            CubemapFolder = Former.Carry(Settings.Bind("Folders Config", "Cubemap path", Path.Combine(Paths.GameRootPath, "cubemaps"),
                "Where the skyboxes (.cube, with a .png preview beside each) are looked for, subfolders included."), "Folders", "Cubemaps");
            CookieFolder = Former.Carry(Settings.Bind("Folders Config", "Cookie Texture Path", Path.Combine(Paths.GameRootPath, "Cookie"),
                "Light cookies: pictures in its \"Spot Light\" folder, cube strips in \"Point Light\"."), "Folders", "Cookies");
            var bloom = new Modules.Bloom(() => LensDirtFolder.Value);
            var cameraRendering = new CameraRendering();
            var ambient = _ambient = new EnvironmentLighting();
            var screenshot = new Modules.Screenshot();
            // lite feature set + hssss + volumetric lights 1
            _modules = new Module[]
            {
                new Lights(LightType.Directional),
                new Lights(LightType.Point, () => Path.Combine(CookieFolder.Value, "Point Light")),
                new Lights(LightType.Spot, () => Path.Combine(CookieFolder.Value, "Spot Light")),
                new VolumetricLights(),
                new Sky(() => CubemapFolder.Value, () => cameraRendering.GameBackground, ambient, cameraRendering),
                ambient,
                new EnvironmentReflections(),
                new GlobalFog(),
#if !AI
                // Graphics never started the decal system in AI-Shoujo; neither does this.
                new DeferredDecals(),
#endif
                new Underwater(),
                new Modules.ShadowQuality(),
                new Modules.AmbientOcclusion(),
                new Modules.AmplifyOcclusion(),
                new GroundTruthOcclusion(),
                new Segi(),
                new ReflectionProbes(),
                new ScreenSpaceReflections(),
                new Modules.ColorGrading(),
                new ShowClipping(),
                new Modules.AutoExposure(),
                bloom,
                _dof = new Modules.DepthOfField(),
                new Modules.Vignette(),
                new Modules.ChromaticAberration(),
                new Modules.Grain(),
                new Modules.MotionBlur(),
                new SunShafts(),
                new AntiAliasing(),
                new SkinScattering(),
                new Modules.SkinSettings(),
                cameraRendering,
                new RenderQuality(),
                screenshot,
                Window,
            };
            // Aura 2 only when its plugin is installed, after the other volumetrics.
            var withAura = new System.Collections.Generic.List<Module>(_modules);
            withAura.InsertRange(withAura.FindIndex(m => m is VolumetricLights) + 1, AuraSupport.Modules());
            _modules = withAura.ToArray();
            BindConfigModules();
            TimelineIntegration.Initialize(_modules);
            HanmenSkin.Install();
            DeferredReflections.Install();
            // A map writes its lightmaps back when its objects start, after it has reported itself
            // loaded, so the setting would not survive a map change without following that write.
            Core.LightmapHooks.Install(new HarmonyLib.Harmony(GUID));

            var capture = gameObject.AddComponent<Capture.CaptureEngine>();
            capture.Init(this, screenshot);
            Capture.ScreencapHooks.Install(new HarmonyLib.Harmony(GUID), capture, () => screenshot.Enabled.Value);
            Capture.ThumbnailHooks.Install(new HarmonyLib.Harmony(GUID), this, screenshot);

            Presets = new PresetStore(() => PresetFolder.Value);
            LoadDefaultForGameMode();
            SceneManager.sceneLoaded += OnSceneLoaded;

            _window = gameObject.AddComponent<MainWindow>();
            _window.Init(this, Settings);

            // Every entry is bound by now, so the former config has given all it had.
            if (Former.Any)
            {
                Settings.Save();
                Former.SetAside();
                Logger.LogMessage("Settings moved into " + Path.GetFileName(Settings.ConfigFilePath) + ", Graphics' config.");
            }

            if (StudioAPI.InsideStudio)
            {
                StudioSaveLoadApi.RegisterExtraBehaviour<SceneData>(GUID);
                // The map, and with it the scene's own ambient, sky and fog, arrives long after the
                // scene does; the look goes on again when it is up (see MapLoadHook). The same Harmony
                // instance carries the two patches Studio itself needs (see StudioPanelHook).
                var studioHooks = new HarmonyLib.Harmony(GUID);
                MapLoadHook.Install(studioHooks);
                StudioPanelHook.Install(studioHooks);
                _dofShown = DepthOfFieldOn;
                _toolbar = new UI.StudioToolbar(this, _windowKey.Value.ToString(), _dofKey.Value.ToString(),
                    false, on => _window.Visible = on, _dofShown,
                    on => { if (_dofSyncPush == false) SetDepthOfField(on); },
                    () => _dof != null && _dof.FocusOnObject, ShowDofMenu);
            }
        }

        /// <summary>
        /// The presets used to live in a folder of this plugin's own, beside Graphics' rather than in
        /// it. An install still set to that folder is moved to Graphics', files and all; a folder the
        /// user chose is left alone.
        /// </summary>
        private void MoveOldPresets()
        {
            string old = Path.Combine(Paths.GameRootPath, "UserData/HS2PostProcessing/presets");
            string now = (string)PresetFolder.DefaultValue;
            try
            {
                if (SameFolder(PresetFolder.Value, old) == false || SameFolder(old, now))
                    return;
                PresetFolder.Value = now;
                if (Directory.Exists(old) == false)
                    return;
                string root = Path.GetFullPath(old).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                int moved = 0;
                foreach (string file in Directory.GetFiles(old, "*" + PresetStore.Extension, SearchOption.AllDirectories))
                {
                    string relative = Path.GetFullPath(file).Substring(root.Length);
                    string target = Path.Combine(now, relative);
                    // A name both folders have is kept twice rather than one of them lost.
                    for (int n = 2; File.Exists(target); ++n)
                        target = Path.Combine(now, relative.Substring(0, relative.Length - PresetStore.Extension.Length) + " (" + n + ")" + PresetStore.Extension);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Move(file, target);
                    ++moved;
                }
                if (moved > 0)
                    Logger.LogMessage("Moved " + moved + " preset(s) to " + now + ", where Graphics keeps its own.");
            }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
            {
                Logger.LogWarning("Could not move the presets from " + old + ": " + e.Message);
            }
        }

        private static bool SameFolder(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The params of the install's own modules live in config: read now, and each follows the other after.</summary>
        private void BindConfigModules()
        {
            // 3.0.0 kept them under the module's name and the param's label.
            foreach (Module m in _modules.Where(m => m.InConfig))
                foreach (Param p in m.AllParams())
                    ParamConfig.Bind(Settings, m.ConfigSection, m.ConfigKey(p), p, Former.Text(m.Name, p.Label));
        }

        /// <summary>
        /// The end-of-frame pass. Engine globals the game and other plugins write after Update are only
        /// ours to keep if we are the last writer (see RenderQuality.LateUpdate for the one that made a
        /// first load differ from a reload while every value the look holds was identical).
        /// </summary>
        private void LateUpdate()
        {
            TimelineIntegration.Flush(Context);
            foreach (Module m in _modules)
            {
                try
                {
                    m.LateUpdate(Context);
                }
                catch (System.Exception e)
                {
                    Report(m.Id, e);
                }
            }
        }

        private void Update()
        {
            TimelineIntegration.Tick();
            if (_saveConfigAt > 0f && Time.unscaledTime >= _saveConfigAt)
            {
                _saveConfigAt = 0f;
                Settings.Save();
            }

            if (_bypassKey.Value.IsDown())
                Context.Bypassed = !Context.Bypassed;
            else if (_windowKey.Value.IsDown())
                _window.Visible = !_window.Visible;
            if (_dofKey.Value.IsDown())
            {
                SetDepthOfField(DepthOfFieldOn == false);
                SyncDofButton();
            }
            // The window also closes from its own button; the toolbar button follows it.
            if (_window.Visible != _windowShown)
            {
                _windowShown = _window.Visible;
                _toolbar?.ShowWindow(_windowShown);
#if AI
                PauseMainGame(_windowShown);
#endif
            }
            // The DoF button shows whether the effect is on: the module's own switch and the
            // temporary hide together. It follows both, whichever side changed them.
            SyncDofButton();

            try
            {
                Context.Update();
            }
            catch (System.Exception e)
            {
                Report("camera", e);
            }

            // One normal Apply per changed module in Update; Timeline batches its queued edits in
            // LateUpdate after interpolation. Then the per-frame work
            // of the few modules that follow something live. One module failing stops neither the
            // others nor itself next time. Written out rather than through Guard: a lambda here is an
            // allocation per module per frame, for as long as the game runs.
            foreach (Module m in _modules)
            {
                try
                {
                    if (m.Dirty)
                    {
                        m.Dirty = false;
                        m.Apply(Context);
                    }
                }
                catch (System.Exception e)
                {
                    Report(m.Id, e);
                }
                try
                {
                    m.Update(Context);
                }
                catch (System.Exception e)
                {
                    Report(m.Id, e);
                }
            }
        }

#if AI
        private bool _paused;
        private float _timeScaleBefore = 1f;

        /// <summary>
        /// AI-Shoujo's world goes on around the player while a window is open, so Graphics stopped time
        /// in the main game for as long as its window showed; so does this.
        /// </summary>
        private void PauseMainGame(bool pause)
        {
            if (pause)
            {
                if (_paused || KoikatuAPI.GetCurrentGameMode() != GameMode.MainGame)
                    return;
                _paused = true;
                _timeScaleBefore = Time.timeScale;
                Time.timeScale = 0f;
            }
            else if (_paused)
            {
                _paused = false;
                Time.timeScale = _timeScaleBefore;
            }
        }
#endif

        private readonly HashSet<string> _reported = new HashSet<string>();

        /// <summary>Runs one step, logging each different failure once instead of every frame.</summary>
        private void Guard(string who, System.Action step)
        {
            try
            {
                step();
            }
            catch (System.Exception e)
            {
                Report(who, e);
            }
        }

        /// <summary>
        /// Logs a failure the first time it is seen. A step that fails keeps failing every frame, so
        /// one line in the log is a fault that is still happening - not one that happened once.
        /// </summary>
        private void Report(string who, System.Exception e)
        {
            if (_reported.Add(who + "|" + e.GetType().Name + "|" + e.Message))
                Logger.LogError(who + " fails, and will each time it runs: " + e);
        }

        /// <summary>
        /// Switches depth of field itself: the toolbar button, the hotkey and the window's switch
        /// are one state, so the button drives the module's Enabled (its setter flags the module
        /// dirty, and the window's switch follows on its next draw).
        /// </summary>
        private void SetDepthOfField(bool on)
        {
            if (_dof == null)
                return;
            Context.DepthOfFieldOff = false;
            _dof.Enabled.Value = on;
            _dof.Dirty = true;   // clearing the temporary hide has to apply too
        }

        /// <summary>Whether depth of field is on now: the module's switch on and not temporarily hidden.</summary>
        private bool DepthOfFieldOn => _dof != null && _dof.Enabled.Value && Context.DepthOfFieldOff == false;

        /// <summary>
        /// Pushes the effect's state to the toolbar button. The push is not a click: the toggle
        /// would call SetDepthOfField back, so it is told apart by _dofSyncPush.
        /// </summary>
        private void SyncDofButton()
        {
            if (_toolbar == null)
                return;
            bool on = DepthOfFieldOn;
            if (on == _dofShown)
                return;
            _dofShown = on;
            _dofSyncPush = true;
            _toolbar.ShowDof(on);
            _dofSyncPush = false;
        }

        /// <summary>A scene load leaves a temporary hide behind; the scene's own switch is what loads.</summary>
        internal void ResetTemporaryDepthOfField()
        {
            if (Context.DepthOfFieldOff && _dof != null)
            {
                Context.DepthOfFieldOff = false;
                _dof.Dirty = true;
            }
            SyncDofButton();
        }

        /// <summary>
        /// The right-click menu of the DoF toolbar button: open the window on the module's page, focus
        /// on the selected object, then the scene's characters - one puts the "DOF Target" on its face
        /// (Group: Head, Part: Face). The list is read once, as the menu opens.
        /// </summary>
        private void ShowDofMenu()
        {
            if (_dof == null)
                return;
            // A right click with the menu already up closes it again.
            if (_window.ContextMenuOpen)
            {
                _window.CloseContextMenu();
                return;
            }
            List<KeyValuePair<string, Action>> characters = _dof.CharacterFocusActions();
            var names = new List<string> { "Open Depth of Field", "Focus on selected object" };
            foreach (KeyValuePair<string, Action> c in characters)
                names.Add(UI.Kit.Escape(c.Key));
            _window.ShowContextMenu(UnityEngine.Input.mousePosition, _dof.Name, names.ToArray(),
                i =>
                {
                    if (i == 0)
                        _window.ShowPage(_dof);
                    else if (i == 1)
                        _dof.FocusOnSelectedObject();
                    else
                        characters[i - 2].Value();
                },
                2, "FOCUS ON CHARACTER", "No characters");
        }

        /// <summary>
        /// Studio has reported a finished map load. A scene's look is read after its map is up (the
        /// scene callback comes last), so nothing has to be put back for a scene load. A map changed by
        /// hand is different: it writes its own sky, ambient and fog over a look that is already there,
        /// so every module applies its values again - the values it holds, edits included, not a text
        /// read a second time.
        /// </summary>
        internal void OnMapLoaded()
        {
            // A map changed by hand brings no look with it, so the temporary "Disable Baked Lighting"
            // goes back off here and the new map keeps its baked lighting. A map that comes with a
            // scene does bring a look, and that look says whether this scene's map keeps its baked
            // lighting: it is held over the map load instead (see HoldSceneBakedLighting).
            if (_ambient != null && Time.unscaledTime >= _sceneBakedUntil)
                _ambient.BakedLightingOffForNewMap();
            MarkAllDirty();
            RefreshBakedLighting();
            // The map's objects are up now, including its reflection probe, which is OnAwake: it has
            // rendered once, before the environment was settled, and will not render again on its own.
            // Do it now, when the look is in force (see Sky.Update, which does the same for the probes
            // it can see).
            DynamicGI.UpdateEnvironment();
            HS2PostProcessing.Modules.ReflectionProbes.RenderAll();
        }

        internal void ReapplyAll() => MarkAllDirty();

        internal void RefreshBakedLighting()
        {
            if (_ambient != null)
                _ambient.RefreshBakedLighting();
        }

        /// <summary>
        /// The game has just written its lightmap assignments onto one object tree - a map's
        /// LightmapPrefab, at the moment its objects start. Taken off again at once while the setting is
        /// on, which is what makes it hold on the map it was switched on for (Core/LightmapHooks.cs).
        /// </summary>
        internal void ClearBakedLighting(GameObject root)
        {
            if (_ambient != null)
                _ambient.ClearBakedLighting(root);
        }

        private float _sceneBakedUntil;

        /// <summary>
        /// A Studio scene has just read its own look, and that look carries this scene's answer to
        /// "Disable Baked Lighting". Held for a moment so a map that arrives late is judged by the
        /// scene's value rather than by the rule for a map changed by hand: a scene's map can finish
        /// loading after the scene callback did, and the scene reads its look again as it settles
        /// (see SceneData). Called from there after every look read.
        /// </summary>
        internal void HoldSceneBakedLighting()
        {
            _sceneBakedUntil = Time.unscaledTime + 10f;
        }

        private void MarkAllDirty()
        {
            foreach (Module m in _modules)
                m.Dirty = true;
        }

        internal string WritePreset()
        {
            return Preset.Write(_modules);
        }

        internal void ReadPreset(string text)
        {
            Preset.Read(text, _modules);
        }

        internal void LoadLook(string name)
        {
            // Manual preset changes keep scene objects in place, without serializing and pushing
            // every light/probe back through the scene just to preserve their existing values.
            string current = Preset.Write(_modules, includeObjects: false);
            string look = GraphicsPresets.ApplyFilters(Presets.Load(name), current);
            Preset.Read(look, _modules, includeObjects: false);
        }

        /// <summary>Only the objects' sections of a text (lights brought in by an imported scene), under rewritten keys.</summary>
        internal void ReadObjects(string text, System.Func<string, string> rekey)
        {
            Preset.ReadObjects(text, _modules, rekey);
        }

        internal static readonly (string Key, string Label)[] DefaultModes =
        {
            ("MAIN_GAME", "Main Game"),
            ("TITLE", "Title"),
            ("MAKER", "Maker"),
            ("VR_GAME", "VR"),
            ("STUDIO", "Studio"),
        };

        internal string DefaultsFolder => Path.Combine(Path.GetDirectoryName(Info.Location), "Resources", "defaults");

        internal string DefaultFilePath(string defaultType) => Path.Combine(DefaultsFolder, defaultType + ".default");

        /// <summary>The configured preset, then Graphics' default file for this mode, then factory/built-in defaults.</summary>
        internal void LoadDefaultPreset()
        {
            LoadDefaultPreset(DefaultPreset.Value, CurrentDefaultType());
        }

        private void LoadDefaultPreset(string name, string defaultType)
        {
            if (string.IsNullOrEmpty(name) == false && Presets.Exists(name))
            {
                try
                {
                    ReadPreset(Presets.Load(name));
                    return;
                }
                catch (IOException e)
                {
                    Logger.LogWarning("Could not read the default preset '" + name + "': " + e.Message);
                }
            }
            // Graphics stores defaults beside its DLL, independently of the user's preset folder.
            // Load the whole look, without the filters used for manually selected presets.
            string path = DefaultFilePath(defaultType);
            if (File.Exists(path))
            {
                try
                {
                    ReadPreset(PresetStore.LoadFile(path));
                    Logger.LogInfo("Loaded Graphics default: " + path);
                    return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Logger.LogWarning("Could not read the Graphics default '" + path + "': " + e.Message);
                }
            }
            byte[] factory = ReadFactoryDefault(defaultType);
            if (factory != null)
            {
                try
                {
                    ReadPreset(PresetStore.LoadBytes(factory, defaultType + ".factory"));
                    Logger.LogInfo("Loaded factory default: " + defaultType);
                    return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Logger.LogWarning("Could not read the factory default '" + defaultType + "': " + e.Message);
                }
            }
            // As a look that says nothing: the modules' own values go back to their defaults, the lights
            // and probes of the scene keep theirs (a plain Reset wrote the defaults onto whichever was
            // selected), and what a module saved of the last scene is forgotten rather than put back.
            foreach (Module m in _modules.Where(m => m.InConfig == false))
                m.ResetLook();
        }

        /// <summary>Loads the saved .default for the given mode, falling back to its factory default.</summary>
        internal void LoadModeDefault(string defaultType)
        {
            string path = DefaultFilePath(defaultType);
            if (File.Exists(path))
            {
                ReadPreset(PresetStore.LoadFile(path));
                Logger.LogInfo("Loaded default: " + defaultType);
                return;
            }
            RestoreModeDefault(defaultType);
        }

        /// <summary>Saves the current look (without scene lights/probes) as the .default file for the given mode.</summary>
        internal void SaveModeDefault(string defaultType)
        {
            string path = DefaultFilePath(defaultType);
            Directory.CreateDirectory(DefaultsFolder);
            File.WriteAllText(path, Preset.Write(_modules, includeObjects: false), new System.Text.UTF8Encoding(false));
            ClearModeDefaultConfig(defaultType);
            Logger.LogInfo("Saved new default: " + defaultType);
        }

        /// <summary>Restores the given mode's .default file to the embedded factory default and loads it.</summary>
        internal void RestoreModeDefault(string defaultType)
        {
            string path = DefaultFilePath(defaultType);
            byte[] factory = ReadFactoryDefault(defaultType);
            if (factory != null)
            {
                ReadPreset(PresetStore.LoadBytes(factory, defaultType + ".factory"));
                Directory.CreateDirectory(DefaultsFolder);
                File.WriteAllBytes(path, factory);
            }
            else
            {
                if (File.Exists(path))
                    File.Delete(path);
                foreach (Module m in _modules.Where(m => m.InConfig == false))
                    m.ResetLook();
            }
            ClearModeDefaultConfig(defaultType);
            Logger.LogMessage("Restored " + defaultType + " to factory defaults.");
        }

        private void ClearModeDefaultConfig(string defaultType)
        {
            ConfigEntry<string> entry = defaultType == "VR_GAME" ? DefaultVr
                : defaultType == "MAKER" ? DefaultMaker
                : defaultType == "TITLE" ? DefaultTitle
                : defaultType == "STUDIO" ? DefaultPreset
                : DefaultMainGame;
            if (string.IsNullOrEmpty(entry.Value) == false)
                entry.Value = "";
        }

        private static byte[] ReadFactoryDefault(string defaultType)
        {
            using (Stream stream = System.Reflection.Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("HS2PostProcessing.Defaults." + defaultType + ".factory"))
            {
                if (stream == null)
                    return null;
                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0)
                        break;
                    read += n;
                }
                return bytes;
            }
        }

        /// <summary>
        /// The default for the game mode the current scene belongs to, outside Studio. VR, the Maker and
        /// the NightPool lobby each have their own, as Graphics did, so moving between them does not carry
        /// one look into the next. An empty mode falls back to the configured default, then Graphics'
        /// per-mode .default file. Studio uses STUDIO.default when a scene has no saved look (SceneData).
        /// </summary>
        internal void LoadDefaultForGameMode()
        {
            string type = CurrentDefaultType();
            string name = type == "VR_GAME" ? DefaultVr.Value
                : type == "MAKER" ? DefaultMaker.Value
                : type == "TITLE" ? DefaultTitle.Value
                : type == "STUDIO" ? DefaultPreset.Value
                : DefaultMainGame.Value;

            if (string.IsNullOrEmpty(name))
                name = DefaultPreset.Value;
            LoadDefaultPreset(name, type);
        }

        internal static string CurrentDefaultType()
        {
            if (StudioAPI.InsideStudio)
                return "STUDIO";
            if (XRSettings.enabled)
                return "VR_GAME";
            if (KoikatuAPI.GetCurrentGameMode() == GameMode.Maker)
                return "MAKER";
            return SceneManager.GetActiveScene().name.Equals("NightPool", StringComparison.OrdinalIgnoreCase)
                ? "TITLE" : "MAIN_GAME";
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (StudioAPI.InsideStudio)
                return;   // a Studio scene carries its own look
            ResetTemporaryDepthOfField();
            StartCoroutine(ApplyModeDefault(scene));
        }

        /// <summary>Loads the per-mode default once the scene and its camera are up, as Graphics waited.</summary>
        private IEnumerator ApplyModeDefault(Scene scene)
        {
            yield return new WaitUntil(() => scene.isLoaded && Context != null && Context.Camera != null);
            if (StudioAPI.InsideStudio)
                yield break;   // entered Studio while the scene was still coming up
            LoadDefaultForGameMode();

            // The map's own lights: load the saved preset, or remember the map's own the first time,
            // exactly as Graphics did (load, then save -original once if there was nothing to load).
            if (MapLightPreset.Load(false) == false && MapLightPreset.Exists(true) == false)
                MapLightPreset.Save(true);
            // No auto-off here, unlike a Studio map change: outside Studio every scene load has just
            // read a look - the per-mode default - and that look carries this setting's value.
            RefreshBakedLighting();
        }


        // Edits made in the last second before quitting have not been written yet.
        private void OnApplicationQuit()
        {
            if (_saveConfigAt > 0f)
                Settings.Save();
        }
    }
}
