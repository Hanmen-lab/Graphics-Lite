using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HS2PostProcessing.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HS2PostProcessing.UI
{
    /// <summary>
    /// The plugin's window, as design/redesign/index.html draws it.
    ///
    /// A rail of tabs on the left, each with its icon, and Presets and Settings at its foot. The
    /// selected tab's sub-tabs are a column beside the window or a list under their tab in the rail
    /// (a setting, see BuildSubTabs and RailSubTabs), and the page is one
    /// card per module: a switch in front of its name, one row per param, the advanced ones under
    /// "More settings". A param can instead ask for a card of its own, which follows the module's.
    /// The page is generated from the modules' params, so nothing here knows about
    /// any particular effect and a new module needs no window code.
    ///
    /// Sharp at any resolution: the canvas scales by a factor rather than stretching a fixed-size
    /// texture, so text is rasterised at its final pixel size, and the canvas is pixel perfect so
    /// edges land on whole pixels.
    /// </summary>
    internal class MainWindow : MonoBehaviour
    {
        private const float RailWidth = 136f;
        // Width reads the Window module's config, so the window's width is a setting as its height is.
        private float Width => _plugin.Window.ColorControls.Value == HS2PostProcessing.Modules.WindowSettings.ColorControlStyle.Classic
            ? _plugin.Window.ClassicWidth.Value : _plugin.Window.Width.Value;
        private const float HeadHeight = 32f;
        private const float LabelWidth = 104f;
        private const float RowHeight = 24f;
        private const float MinHeight = 360f;
        private const float KnobInset = 6f;
        private const string PresetsTab = "Presets";
        private const string AboutTab = "About";
        private const string UpgradeTab = "Upgrade";
        private const string RepoUrl = "https://github.com/Hanmen-lab/Graphics-Lite";
        private const string FullPatreonUrl = "https://www.patreon.com/hanmen/posts/graphics-plugin-131828068";
        private const string FullGumroadUrl = "https://hanmen.gumroad.com/l/gfxdev";
        private const string FullAfdianUrl = "https://afdian.com/p/33d7befc8df611efbf5952540025c377";
        private const string EnginePatreonUrl = "https://www.patreon.com/hanmen/posts/honey-select-2-6-177409721?source=storefront";
        private const string EngineGumroadUrl = "https://hanmen.gumroad.com/l/ahquah";
        private const string EngineAfdianUrl = "https://afdian.com/item/2fa79fb0f16211f1886452540083324c";

        // The stylesheet's colours, in the reference palette Pal themes from.
        private const uint Chrome = 0x1F2126, PageBg = 0x24272C, CardBg = 0x2A2D33, CardOff = 0x26292E, CardEdge = 0x2F3238;
        private const uint Hover = 0x30333A, Sunk = 0x17191D, SunkEdge = 0x2C2F35, Rule = 0x34373E;
        private const uint TextC = 0xE4E7EC, Dim = 0x9A9DA2, Faint = 0x6B6E74, Selected = 0x464950;

        private Plugin _plugin;
        private ConfigEntry<Vector2> _position;
        private ConfigEntry<Vector2> _contextPos;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _stage, _win, _railList, _side, _sideClip, _viewport, _page, _tip, _popups;
        private CanvasGroup _fade;
        private Text _tipText, _title, _presetName;
        private CanvasGroup _tipFade;
        private Clickable _presetPill;
        private InputField _searchField;
        private ScrollRect _scroll;
        private float _sideWidth;
        private ConfigEntry<string> _layoutEntry;
        private readonly SubTabLayout _layout = new SubTabLayout();

        private string _tab;
        private readonly Dictionary<Tab, string> _sub = new Dictionary<Tab, string>();
        private string _search;
        private string _lastPreset;
        private string _presetFilter;
        private readonly List<Action> _chrome = new List<Action>();     // head, rail and chips: rebuilt with the page
        private List<Action> _refreshers = new List<Action>();          // the page on show: its own, kept with it

        /// <summary>
        /// A page of cards as it was built. Building one makes several hundred objects, which is a
        /// stutter in the game every time a tab is opened; so a page is kept when another is shown and
        /// shown again as it is, its refreshers bringing its values up to date. Anything that asks
        /// for the page to be rebuilt throws every kept page away (see Update), so a kept page is
        /// never older than the last such change.
        /// </summary>
        private sealed class PageView
        {
            public string Key;      // null for the search and the presets, which are built every time
            public RectTransform Root;
            public readonly List<Action> Refreshers = new List<Action>();
            public readonly HashSet<Module> Modules = new HashSet<Module>();
        }

        private readonly Dictionary<string, PageView> _pages = new Dictionary<string, PageView>();
        private readonly HashSet<Module> _invalidModules = new HashSet<Module>();
        private readonly Dictionary<string, float> _pageScrollY = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _pageScrollNorm = new Dictionary<string, float>();
        private PageView _view;
        private readonly Dictionary<string, bool> _folded = new Dictionary<string, bool>();
        private readonly HashSet<string> _openAdvanced = new HashSet<string>();
        private int _gradingCurveTab;
        private bool _dirty, _relayout, _rebuildPage, _rebuildAll;
        private string _requestedTab;
        private float _nextPoll;
        // The canvas is up for a popup menu alone, the window itself closed (see ShowContextMenu).
        private bool _menuAlone;
        // A toolbar button's menu is on screen (see ShowContextMenu).
        private bool _contextOpen;

        /// <summary>Whether the window is open. Closing, it stays up for the moment its fade takes (see StepMotion).</summary>
        public bool Visible
        {
            get { return _shown; }
            set
            {
                if (_canvas == null)
                    Build();
                _shown = value;
                if (value)
                {
                    _menuAlone = false;
                    _stage.gameObject.SetActive(true);
                    _canvas.gameObject.SetActive(true);
                    _dirty = _relayout = true;
                }
                else
                {
                    Tooltip.Hide();
                    ClosePopup();
                }
                if (Animated == false)
                    StepMotion();
            }
        }

        /// <summary>Opens the window on a module's page: its tab and sub-tab, any search filter cleared.</summary>
        public void ShowPage(Module module)
        {
            Visible = true;
            _sub[module.Tab] = _layout.SubOf(module);
            _search = null;
            _requestedTab = Tabs.Name(module.Tab);
            _dirty = true;
        }

        /// <summary>
        /// A little window in the main window's own body - the toolbar buttons' right-click menus:
        /// the same head with a title and a close button, a column of items under it. The head drags
        /// it, and its place is kept between sessions. With the window closed its canvas comes up
        /// for the menu alone and goes down with it.
        /// </summary>
        public void ShowContextMenu(Vector2 screen, string title, string[] names, Action<int> pick, int sectionAfter = -1, string sectionTitle = null, string emptyText = null, float width = 200f)
        {
            if (_canvas == null)
                Build();
            ClosePopup();
            _canvas.gameObject.SetActive(true);
            if (_shown == false)
                _stage.gameObject.SetActive(false);
            _fade.alpha = 1f;
            _fade.blocksRaycasts = true;

            Image win = Kit.Box("ContextWindow", _popups, Surface(PageBg), 8f);
            win.raycastTarget = true;
            RectTransform rect = win.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, 0f);
            Kit.Col(win.gameObject, 0f, new RectOffset(0, 0, 0, 4));
            ContentSizeFitter fit = win.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Kit.Ring("Border", rect, Pal.C(0x0D0E10), 8f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            // The head the window has: title, the close button on the right, and it drags by it.
            RectTransform head = Kit.Node("Head", rect);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = HeadHeight;
            Image headBg = Kit.Box("Bg", head, Surface(Chrome));
            headBg.rectTransform.Fill();
            headBg.raycastTarget = true;
            Kit.Box("Border", head, Pal.C(0x111215)).rectTransform.Css(0f, float.NaN, 0f, 0f, float.NaN, 1f);
            RectTransform row = Kit.Node("Row", head).Fill(12f, 0f, 6f, 1f);
            Kit.Row(row.gameObject, 6f);
            Kit.Text("Title", row, title, 12, Pal.C(TextC), TextAnchor.MiddleLeft, true);
            new Spacer(row);
            IconButton(row, "close", "Close", ClosePopup);

            DragHandler drag = headBg.gameObject.AddComponent<DragHandler>();
            Vector2 start = Vector2.zero, mouse = Vector2.zero;
            drag.onBeginDrag = e =>
            {
                start = rect.anchoredPosition;
                mouse = e.position / _canvas.scaleFactor;
            };
            drag.onDrag = e =>
            {
                float scale = _canvas.scaleFactor;
                Vector2 at = start + e.position / scale - mouse;
                Vector2 area = _popups.rect.size;
                at.x = Mathf.Clamp(at.x, 40f - width, area.x - 40f);
                at.y = Mathf.Clamp(at.y, -(area.y - HeadHeight), 0f);
                rect.anchoredPosition = new Vector2(Mathf.Round(at.x * scale), Mathf.Round(at.y * scale)) / scale;
            };
            drag.onEndDrag = e => _contextPos.Value = new Vector2(rect.anchoredPosition.x, -rect.anchoredPosition.y);

            RectTransform items = Kit.Node("Items", rect);
            Kit.Col(items.gameObject, 1f, new RectOffset(4, 4, 4, 0));
            int sections = sectionAfter >= 0 && sectionAfter <= names.Length ? sectionAfter : -1;
            for (int i = 0; i < (sections < 0 ? names.Length : sections); ++i)
                ContextItem(items, names[i], i, pick);

            if (sections >= 0)
            {
                Kit.Size(Kit.Box("Separator", items, Pal.C(0x1A1C20)).gameObject, -1f, 1f);
                if (string.IsNullOrEmpty(sectionTitle) == false)
                {
                    RectTransform section = Kit.Node("Section", items);
                    Kit.Size(section.gameObject, -1f, 20f);
                    Kit.Text("Text", section, sectionTitle, 10, Pal.C(Dim), TextAnchor.MiddleLeft, true).rectTransform.Fill(8f, 0f, 0f, 0f);
                }
                if (names.Length == sections && string.IsNullOrEmpty(emptyText) == false)
                {
                    // The section has nothing: a dim note in place of its items.
                    RectTransform empty = Kit.Node("Empty", items);
                    Kit.Size(empty.gameObject, -1f, 22f);
                    Kit.Text("Text", empty, emptyText, 11, Pal.C(Faint), TextAnchor.MiddleLeft).rectTransform.Fill(8f, 0f, 0f, 0f);
                }
                else if (names.Length > sections)
                {
                    // Only the section's rows scroll, so the actions and the title stay put.
                    RectTransform list = items;
                    if (names.Length - sections > 14)
                    {
                        ScrollRect scroll;
                        list = ScrollArea(items, 14 * 23f, out scroll);
                        Kit.Col(list.gameObject, 1f);
                    }
                    for (int i = sections; i < names.Length; ++i)
                        ContextItem(list, names[i], i, pick);
                }
            }

            // Its place: where it was dragged to before, or the cursor until then.
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Vector2 pos;
            if (_contextPos.Value.x >= 0f)
                pos = new Vector2(_contextPos.Value.x, -_contextPos.Value.y);
            else
            {
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_popups, screen, null, out local);
                pos = new Vector2(local.x - _popups.rect.xMin, local.y - _popups.rect.yMax);
            }
            pos.x = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, _popups.rect.width - width));
            pos.y = Mathf.Clamp(pos.y, -Mathf.Max(0f, _popups.rect.height - rect.rect.height), 0f);
            rect.anchoredPosition = pos;
            _menuAlone = _shown == false;
            _contextOpen = true;
        }

        /// <summary>A toolbar button's menu is on screen.</summary>
        public bool ContextMenuOpen => _contextOpen;

        /// <summary>Closes the toolbar buttons' menu, if it is open.</summary>
        public void CloseContextMenu()
        {
            ClosePopup();
        }

        /// <summary>One row of a context menu: closes the menu and runs the pick.</summary>
        private void ContextItem(RectTransform parent, string name, int index, Action<int> pick)
        {
            Clickable item = Pill(parent, "Item", 22f, 8f, 6f, Color.clear, Pal.C(Hover), 4f);
            Text t = Kit.Text("Text", item.transform, name, 11, Pal.C(0xD5D8DD), TextAnchor.MiddleLeft);
            item.Tint(Pal.C(0xD5D8DD), Pal.C(TextC), t);
            item.onClick = () =>
            {
                ClosePopup();
                pick(index);
            };
        }

        public void Init(Plugin plugin, ConfigFile config)
        {
            _plugin = plugin;
            // The window's own notes, not for F1.
            var hidden = new ConfigurationManagerAttributes { Browsable = false };
            _position = plugin.Former.Carry(config.Bind("UI", "Position", new Vector2(40f, 120f), new ConfigDescription(
                "Top left corner of the window, in interface pixels from the top left of the screen.", null, hidden)), "Window", "Position");
            _layoutEntry = plugin.Former.Carry(config.Bind("UI", "Sub-tab Layout", "", new ConfigDescription(
                "The sub-tabs added in the window and the cards moved onto them. The window writes this.", null, hidden)), "Window", "Sub-tab Layout");
            _layout.Read(_layoutEntry.Value);
            _contextPos = config.Bind("UI", "Menu Position", new Vector2(-1f, -1f), new ConfigDescription(
                "Top left corner of the toolbar buttons' menu, in interface pixels from the top left of the screen. -1 opens it at the cursor.", null, hidden));

            foreach (Module m in plugin.Modules)
            {
                foreach (Param p in m.AllParams())
                    p.Changed += () => _dirty = true;
                // A switch folds or opens its card, and a value can show or hide rows.
                if (m.Enabled != null)
                    m.Enabled.Changed += () => _invalidModules.Add(m);
            }
            Modules.Lights.StudioPicked += lights =>
            {
                if (plugin.AutoExpandLightSelection.Value == false)
                    return;
                string tab = Tabs.Name(lights.Tab), sub = _layout.SubOf(lights);
                if (_tab != tab || SubOf(lights.Tab) != sub || _search != null)
                {
                    _sub[lights.Tab] = sub;
                    _search = null;
                    _requestedTab = tab;
                }
                _dirty = true;
            };
            plugin.Window.UiScale.Changed += () => _relayout = true;
            plugin.Window.Width.Changed += () => _relayout = true;
            plugin.Window.ClassicWidth.Changed += () => _relayout = true;
            plugin.Window.ColorControls.Changed += () => { _rebuildPage = true; _relayout = true; };
            plugin.Window.Height.Changed += () => _relayout = true;
            plugin.Window.PixelPerfect.Changed += () =>
            {
                if (_canvas != null)
                    _canvas.pixelPerfect = plugin.Window.PixelPerfect.Value;
            };
            Lang.Current = plugin.Window.Language.Value;
            plugin.Window.Language.Changed += () =>
            {
                Lang.Current = plugin.Window.Language.Value;
                _rebuildAll = true;
            };
            plugin.Window.Accent.Changed += () => _rebuildAll = true;
            plugin.Window.Background.Changed += () => _rebuildAll = true;
            plugin.Window.Text.Changed += () => _rebuildAll = true;
            plugin.Window.Opacity.Changed += () => _rebuildAll = true;
            plugin.Window.SubTabs.Changed += () => _rebuildPage = true;
            plugin.Window.ShowTimelineButtons.Changed += () => _rebuildPage = true;
            ApplyTheme();

            _lastPreset = string.IsNullOrEmpty(plugin.DefaultPreset.Value) ? null : plugin.DefaultPreset.Value;
            _tab = TabsInUse().Select(Tabs.Name).FirstOrDefault() ?? PresetsTab;
        }

        private IEnumerable<Tab> TabsInUse()
        {
            return _plugin.Modules.Select(m => m.Tab).Distinct().OrderBy(t => t);
        }

        /// <summary>A tab's sub-tabs: its own that have a card on them, then the ones the user added.</summary>
        private IEnumerable<string> SubsInUse(Tab tab)
        {
            return Tabs.Subs(tab).Where(s => _plugin.Modules.Any(m => m.Tab == tab && _layout.SubOf(m) == s)).Concat(_layout.Added(tab));
        }

        private string SubOf(Tab tab)
        {
            string sub;
            List<string> subs = SubsInUse(tab).ToList();
            if (_sub.TryGetValue(tab, out sub) && subs.Contains(sub))
                return sub;
            return subs.FirstOrDefault();
        }

        private void ApplyTheme()
        {
            Pal.Set(_plugin.Window.Background.Value, _plugin.Window.Accent.Value, _plugin.Window.Text.Value, Pal.Hex(0xE8483C));
            // A panel lies on the window's own background, so each is this much and the two together
            // are the opacity asked for.
            _panelAlpha = 1f - Mathf.Sqrt(1f - Mathf.Clamp(_plugin.Window.Opacity.Value, 0.3f, 1f));
        }

        private static float _panelAlpha = 1f;

        /// <summary>
        /// A panel's colour - the window's background, its head and rail, a card - at the opacity
        /// set in Settings. Text, controls, popups and the tooltip stay solid.
        /// </summary>
        private static Color Surface(uint rgb)
        {
            return Pal.C(rgb, _panelAlpha);
        }

        private static string IconOf(Tab tab)
        {
            switch (tab)
            {
                case Tab.Environment: return "tab-environment";
                case Tab.Lights: return "tab-lights";
                case Tab.GlobalIllumination: return "tab-gi";
                case Tab.Reflections: return "tab-reflections";
                case Tab.AntiAliasing: return "tab-aa";
                case Tab.Settings: return "tab-settings";
                default: return "tab-post";
            }
        }

        #region Frame
        private void Build()
        {
            EnsureEventSystem();
            _chrome.Clear();

            var root = new GameObject("HS2PostProcessing UI");
            DontDestroyOnLoad(root);
            root.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 1002;    // just above Timeline's canvas (1001)
            _canvas.pixelPerfect = _plugin.Window.PixelPerfect.Value;
            _scaler = root.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            root.AddComponent<GraphicRaycaster>();
            _fade = root.AddComponent<CanvasGroup>();
            ApplyScale();

            // What opens and closes with the window, so that it can move as one (see ApplyOpenness).
            _stage = Kit.Node("Stage", _canvas.transform).Fill();

            // The sub-tabs stand beside the window, and the window masks its children, so they are
            // not the window's. They come before it: tucked away, they slide under its edge - and
            // are cut off there, or they would show through a window that is not solid.
            _sideClip = Kit.Node("SubTabsClip", _stage);
            _sideClip.anchorMin = _sideClip.anchorMax = new Vector2(0f, 1f);
            _sideClip.pivot = new Vector2(0f, 1f);
            _sideClip.gameObject.AddComponent<RectMask2D>();
            _side = Kit.Node("SubTabs", _sideClip);
            _side.anchorMin = _side.anchorMax = new Vector2(0f, 1f);
            _side.pivot = new Vector2(0f, 1f);

            Image win = Kit.Box("Window", _stage, Surface(PageBg), 8f);
            win.raycastTarget = true;
            _win = win.rectTransform;
            _win.anchorMin = _win.anchorMax = new Vector2(0f, 1f);
            _win.pivot = new Vector2(0f, 1f);
            _win.anchoredPosition = new Vector2(_position.Value.x, -_position.Value.y);
            _win.sizeDelta = new Vector2(Width, MinHeight);
            win.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            BuildHead();
            BuildRailArea();
            BuildMainArea();
            Kit.Ring("Border", _win, Pal.C(0x0D0E10), 8f);
            BuildResizeGrip();

            _popups = Kit.Node("Popups", _canvas.transform).Fill();
            BuildTooltip();

            ShowTab(_tab);
            ApplyOpenness();
        }

        /// <summary>The window's bottom edge: drag it to change the height.</summary>
        private void BuildResizeGrip()
        {
            Image grip = Kit.Box("Grip", _win, Color.clear);
            grip.raycastTarget = true;
            grip.rectTransform.Css(RailWidth, float.NaN, 0f, 0f, float.NaN, 7f);
            RectTransform markNode = Kit.Node("Mark", grip.transform);
            markNode.anchorMin = markNode.anchorMax = new Vector2(0.5f, 0f);
            markNode.pivot = new Vector2(0.5f, 0f);
            markNode.sizeDelta = new Vector2(36f, 3f);
            markNode.anchoredPosition = new Vector2(0f, 2f);
            Image mark = markNode.gameObject.AddComponent<StableImage>();
            mark.sprite = Kit.Rounded(1.5f);
            mark.type = Image.Type.Sliced;
            mark.color = Color.clear;
            mark.raycastTarget = false;
            grip.gameObject.AddComponent<HoverHandler>().onHover = on => mark.color = on ? Pal.C(Rule) : Color.clear;

            DragHandler drag = grip.gameObject.AddComponent<DragHandler>();
            float startHeight = 0f, startY = 0f;
            drag.onBeginDrag = e =>
            {
                startHeight = _win.sizeDelta.y;
                startY = e.position.y / _canvas.scaleFactor;
            };
            drag.onDrag = e =>
            {
                float h = startHeight + (startY - e.position.y / _canvas.scaleFactor);
                float room = Screen.height / _scaler.scaleFactor - 40f;
                _win.sizeDelta = new Vector2(Width, Mathf.Clamp(h, MinHeight, Mathf.Max(MinHeight, room)));
            };
            drag.onEndDrag = e => _plugin.Window.Height.Value = Mathf.Round(_win.sizeDelta.y);
            grip.gameObject.AddComponent<Clickable>().tooltip = "Drag to change the window's height.";
        }

        private void Rebuild()
        {
            Vector2 pos = _win != null ? _win.anchoredPosition : Vector2.zero;
            if (_canvas != null)
                Destroy(_canvas.gameObject);
            _canvas = null;
            ApplyTheme();
            Build();
            _win.anchoredPosition = pos;
            _openness = _shown ? 1f : 0f;
            _canvas.gameObject.SetActive(_shown);
            ApplyOpenness();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            var es = new GameObject("EventSystem");
            DontDestroyOnLoad(es);
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        /// <summary>The title, the preset in use (click for the list), search and close.</summary>
        private void BuildHead()
        {
            Image head = Kit.Box("Head", _win, Surface(Chrome));
            head.raycastTarget = true;
            head.rectTransform.Css(0f, 0f, 0f, float.NaN, float.NaN, HeadHeight);
            Kit.Box("Border", head.transform, Pal.C(0x111215)).rectTransform.Css(0f, float.NaN, 0f, 0f, float.NaN, 1f);

            RectTransform row = Kit.Node("Row", head.transform).Fill(12f, 0f, 6f, 1f);
            Kit.Row(row.gameObject, 6f);
            _title = Kit.Text("Title", row, Plugin.PluginName, 12, Pal.C(TextC), TextAnchor.MiddleLeft, true);
            RectTransform gap = Kit.Node("Gap", row);
            Kit.Size(gap.gameObject, 4f, 1f);

            _presetShown = "?";     // a head built again (a theme change) shows the name again
            _presetPill = Pill(row, "Preset", 22f, 8f, 6f, Pal.C(Sunk), Pal.C(Hover), 4f);
            IconView presetIcon = Kit.Icon("Icon", _presetPill.transform, "tab-presets", Pal.C(Dim), 0.8f);
            _presetName = Kit.Text("Name", _presetPill.transform, "", 11, Pal.C(TextC));
            _presetPill.Tint(Pal.C(Dim), Pal.C(TextC), presetIcon);
            _presetPill.tooltip = "The preset in use. Click to load another.";
            _presetPill.onClick = () => OpenPresetMenu((RectTransform)_presetPill.transform);

            // The search field takes the title's place while searching.
            _searchField = Field(row, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, null, "Find a setting");
            _searchField.onValueChanged.AddListener(s =>
            {
                if (_search == null)
                    return;
                _search = s;
                _rebuildPage = true;
            });
            Spacer spacer = new Spacer(row);

            IconButton(row, "search", "Find a setting by name", () =>
            {
                _search = _search == null ? "" : null;
                _searchField.text = "";
                _rebuildPage = true;
                if (_search != null)
                    _searchField.ActivateInputField();
            });
            IconButton(row, "close", "Close (F5 opens it again)", () => Visible = false);

            _headChrome = () =>
            {
                bool searching = _search != null;
                _title.gameObject.SetActive(searching == false);
                gap.gameObject.SetActive(searching == false);
                _presetPill.gameObject.SetActive(searching == false);
                _searchField.gameObject.SetActive(searching);
                spacer.node.gameObject.SetActive(searching == false);
                SetPresetName();
            };

            DragHandler drag = head.gameObject.AddComponent<DragHandler>();
            Vector2 start = Vector2.zero, mouse = Vector2.zero;
            drag.onBeginDrag = e =>
            {
                start = _win.anchoredPosition;
                mouse = e.position / _canvas.scaleFactor;
            };
            drag.onDrag = e =>
            {
                // Align the window to physical screen pixels at fractional UI scales too.
                Vector2 at = Clamp(start + e.position / _canvas.scaleFactor - mouse);
                float scale = _canvas.scaleFactor;
                _win.anchoredPosition = new Vector2(Mathf.Round(at.x * scale), Mathf.Round(at.y * scale)) / scale;
            };
            drag.onEndDrag = e => _position.Value = new Vector2(_win.anchoredPosition.x, -_win.anchoredPosition.y);
        }

        /// <summary>The preset the head last showed, so its name is measured and cut once, not on every refresh.</summary>
        private string _presetShown = "?";   // not a name a preset file can have, so the first refresh draws

        private void SetPresetName()
        {
            if (_presetShown == _lastPreset)
                return;
            _presetShown = _lastPreset;
            const float room = 150f;
            string name = _lastPreset ?? Lang.T("No preset");
            // Unity's Text has no ellipsis, so a long name is cut by hand.
            if (Kit.TextWidth(name, 11) > room)
            {
                while (name.Length > 1 && Kit.TextWidth(name + "…", 11) > room)
                    name = name.Substring(0, name.Length - 1);
                name += "…";
            }
            _presetName.text = Kit.Escape(name);
            _presetName.color = _lastPreset != null ? Pal.C(TextC) : Pal.C(Dim);
        }

        /// <summary>A flexible gap that can be hidden.</summary>
        private sealed class Spacer
        {
            public readonly RectTransform node;

            public Spacer(Transform parent)
            {
                node = Kit.Node("Spacer", parent);
                Kit.Flex(node.gameObject);
            }
        }

        private void BuildRailArea()
        {
            Image rail = Kit.Box("Rail", _win, Surface(Chrome));
            rail.rectTransform.Css(0f, HeadHeight, float.NaN, 0f, RailWidth);
            Kit.Box("Edge", rail.transform, Pal.C(0x1A1C20)).rectTransform.Css(float.NaN, 0f, 0f, 0f, 1f);

            _railList = Kit.Node("List", rail.transform).Fill(6f, 8f, 7f, 8f);
            Kit.Col(_railList.gameObject, 1f);
        }

        /// <summary>The rail: the tabs, then Presets, Settings and About at the foot.</summary>
        private void BuildRail()
        {
            Clear(_railList);

            foreach (Tab tab in TabsInUse().Where(t => t != Tab.Settings))
            {
                Tab t = tab;
                RailItem(Tabs.Name(t), Tabs.Short(t), IconOf(t), () => _plugin.Modules.Any(m => m.Tab == t && IsActive(m)));
                RailSubTabs(t);
            }

            RectTransform push = Kit.Node("Push", _railList);
            push.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            RectTransform sep = Kit.Node("Sep", _railList);
            Kit.Size(sep.gameObject, -1f, 13f);
            Kit.Box("Line", sep, Pal.C(Rule)).rectTransform.Css(4f, 6f, 4f, float.NaN, float.NaN, 1f);

            RailItem(PresetsTab, PresetsTab, "tab-presets", null);
            if (TabsInUse().Contains(Tab.Settings))
            {
                RailItem(Tabs.Name(Tab.Settings), Tabs.Short(Tab.Settings), IconOf(Tab.Settings), null);
                RailSubTabs(Tab.Settings);
            }
            RailItem(AboutTab, AboutTab, "tab-about", null);
            RailItem(UpgradeTab, UpgradeTab, "tab-upgrade", () => true, HighlightColor(), alwaysDot: true);
        }

        private bool SubTabsInRail => _plugin.Window.SubTabs.Value == Modules.WindowSettings.SubTabStyle.Rail;

        /// <summary>
        /// The sub-tabs as Graphics had them: listed under the open tab in the rail, one to a row,
        /// with the button that adds one after the last. Shown when Settings puts them there rather
        /// than beside the window.
        /// </summary>
        private void RailSubTabs(Tab t)
        {
            if (SubTabsInRail == false || _search != null || _tab != Tabs.Name(t))
                return;
            List<string> subs = SubsInUse(t).ToList();
            if (subs.Count == 0)
                return;
            string current = SubOf(t);
            foreach (string sub in subs)
            {
                RectTransform rect = SubTabButton(_railList, t, sub, sub == current, Color.clear, RailSubHeight, false);
                rect.GetComponent<HorizontalLayoutGroup>().padding.left = RailSubIndent;
            }
            Clickable add = Pill(_railList, "AddSub", RailSubHeight - 2f, 0f, 0f, Color.clear, Pal.C(CardBg), 5f);
            add.GetComponent<HorizontalLayoutGroup>().padding.left = RailSubIndent;
            IconView plus = Kit.Icon("Icon", add.transform, "plus", Pal.C(Faint));
            add.Tint(Pal.C(Faint), Pal.C(TextC), plus);
            add.tooltip = "Add a sub-tab of your own.\nCards are moved onto it with a right click on their title.";
            add.onClick = () => OpenAddSubTab((RectTransform)add.transform, t);
        }

        private const float RailSubHeight = 24f;
        private const int RailSubIndent = 32;

        private void RailItem(string name, string label, string icon, Func<bool> active, Color? dotColor = null, bool alwaysDot = false)
        {
            bool on = _tab == name && _search == null;
            Clickable item = Pill(_railList, "Tab", 28f, 8f, 8f, on ? Pal.C(Hover) : Color.clear, on ? Pal.C(Hover) : Pal.C(CardBg), 5f);
            item.GetComponent<HorizontalLayoutGroup>().padding.right = 7;
            IconView view = Kit.Icon("Icon", item.transform, icon, on ? Pal.accent : Pal.C(Dim));
            Text text = Kit.Text("Text", item.transform, label, 11, on ? Pal.C(TextC) : Pal.C(Dim), TextAnchor.MiddleLeft, on);
            if (on)
                item.Tint(Pal.C(TextC), Pal.C(TextC), text);
            else
                item.Tint(Pal.C(Dim), Pal.C(TextC), text, view);
            item.onClick = () =>
            {
                _search = null;
                ShowTab(name);
            };
            if (active != null && (on == false || alwaysDot))
            {
                RectTransform badge = Kit.Node("Dot", view.transform);
                badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
                badge.sizeDelta = new Vector2(6f, 6f);
                badge.anchoredPosition = new Vector2(0f, -1f);
                DotView(badge, active, dotColor ?? Pal.accent);
            }
        }

        private static bool IsActive(Module m)
        {
            return m.Enabled != null && m.Enabled.Value;
        }

        /// <summary>An accent dot, shown while something its tab or chip holds is on.</summary>
        private void DotView(RectTransform node, Func<bool> on, Color color)
        {
            PaintArea dot = node.gameObject.AddComponent<PaintArea>();
            dot.raycastTarget = false;
            bool shown = false;
            dot.draw = p =>
            {
                if (shown)
                    p.Circle(p.width * 0.5f, p.height * 0.5f, 2.5f, color);
            };
            _chrome.Add(() =>
            {
                bool now = on();
                if (now == shown)
                    return;
                shown = now;
                dot.Redraw();
            });
        }

        /// <summary>A round dot of the given diameter; a rounded Image this small comes out square.</summary>
        private static PaintArea Circle(Transform parent, float size, Color color)
        {
            RectTransform node = Kit.Node("Dot", parent);
            node.sizeDelta = new Vector2(size, size);
            PaintArea dot = node.gameObject.AddComponent<PaintArea>();
            dot.raycastTarget = false;
            dot.draw = p => p.Circle(p.width * 0.5f, p.height * 0.5f, size * 0.5f, color);
            return dot;
        }

        private void BuildMainArea()
        {
            RectTransform main = Kit.Node("Main", _win).Css(RailWidth, HeadHeight, 0f, 0f);

            _viewport = Kit.Node("Viewport", main).Fill();
            _viewport.gameObject.AddComponent<Image>().color = Color.clear;
            _viewport.gameObject.AddComponent<RectMask2D>();

            // The window was built again: the pages it kept went with the old one.
            _pages.Clear();
            _view = null;
            _page = null;

            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 24f;
            _scroll.onValueChanged.AddListener(v =>
            {
                if (_pageShown != null && _page != null)
                {
                    _pageScrollNorm[_pageShown] = v.y;
                    _pageScrollY[_pageShown] = _page.anchoredPosition.y;
                }
            });
            AttachScrollbar(main, _scroll, top: 6f, bottom: 10f, right: 2f);
        }

        private RectTransform NewPage()
        {
            RectTransform page = Kit.Node("Page", _viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = new Vector2(1f, 1f);
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = Vector2.zero;
            Kit.Col(page.gameObject, 8f, new RectOffset(10, 10, 8, 14));
            page.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return page;
        }

        /// <summary>Puts a page on show: one kept under the key, or a new one for the caller to fill. Returns whether it has to be filled.</summary>
        private bool OpenPage(string key)
        {
            PageView view;
            bool kept = key != null && _pages.TryGetValue(key, out view) && view.Root != null;
            if (kept == false)
            {
                view = new PageView { Key = key, Root = NewPage() };
                if (key != null)
                    _pages[key] = view;
            }
            else
                view = _pages[key];
            if (_view != null && _view != view && _view.Root != null)
            {
                _view.Root.gameObject.SetActive(false);
                if (_view.Key == null)
                    Destroy(_view.Root.gameObject);
            }
            _view = view;
            _page = view.Root;
            _refreshers = view.Refreshers;
            _page.gameObject.SetActive(true);
            _scroll.content = _page;
            return kept == false;
        }

        /// <summary>Throws away every page kept, the one on show too: the next one shown is built.</summary>
        private void DropPages()
        {
            foreach (PageView view in _pages.Values)
            {
                if (view.Root == null)
                    continue;
                view.Root.gameObject.SetActive(false);
                Destroy(view.Root.gameObject);
            }
            _pages.Clear();
            if (_view != null && _view.Key != null)
                _view = null;
        }

        /// <summary>
        /// The open tab's sub-tabs: a column of buttons beside the window, level with the top of the
        /// page. As a row of chips over the page they wrapped onto a second line, moved about with
        /// the window's width and took their height from every page; beside the window each keeps
        /// its place and is a row to aim at. Settings can list them in the rail instead, under
        /// their tab, where Graphics had them (see RailSubTabs); then there is no column.
        ///
        /// Under the last of them are two small buttons: one adds a sub-tab of the user's own (cards
        /// are moved onto it with a right click on their title), the other tucks the column away -
        /// it slides under the window's edge with a third left showing, the buttons stacked, and a
        /// click brings it out again (see StepSubTabs).
        /// </summary>
        private void BuildSubTabs(Tab? tab)
        {
            Clear(_side);
            _sideItems.Clear();
            _sideFoot = null;
            List<string> subs = tab.HasValue && _search == null && SubTabsInRail == false ? SubsInUse(tab.Value).ToList() : new List<string>();
            _side.gameObject.SetActive(subs.Count > 0);
            if (subs.Count == 0)
            {
                _sideWidth = 0f;
                return;
            }

            Tab t = tab.Value;
            string current = SubOf(t);
            // One width for all of them, the widest name's: padding, and room for the dot of a
            // sub-tab that has something switched on.
            float width = 0f;
            foreach (string sub in subs)
                width = Mathf.Max(width, Mathf.Ceil(Kit.TextWidth(Lang.T(sub), 11, true)));
            width = Mathf.Max(width + 20f + 12f, 2f * SideFootButton + SideGap);
            _sideWidth = width;

            RectTransform selected = null;
            foreach (string sub in subs)
            {
                bool on = sub == current;
                RectTransform rect = SubTabButton(_side, t, sub, on, Surface(PageBg), SideItemHeight, true);
                rect.At(0f, 0f, width, SideItemHeight);
                _sideItems.Add(rect);
                if (on)
                    selected = rect;
            }
            // The open sub-tab is drawn last, so that it is the one on top of the stack when tucked.
            if (selected != null)
                selected.SetAsLastSibling();

            _sideFoot = Kit.Node("Foot", _side);
            _sideFoot.At(0f, 0f, width, SideFootButton);
            _sideFoot.gameObject.AddComponent<CanvasGroup>();
            Clickable add = SideFootIcon(_sideFoot, 0f, "plus", "Add a sub-tab of your own.\nCards are moved onto it with a right click on their title.");
            add.onClick = () => OpenAddSubTab((RectTransform)add.transform, t);
            bool tucked = _plugin.Window.TuckSubTabs.Value;
            Clickable tuck = SideFootIcon(_sideFoot, SideFootButton + SideGap, tucked ? "eyeoff" : "eye",
                tucked ? "The sub-tabs are tucked under the window's edge. Click to keep them out."
                       : "Tuck the sub-tabs under the window's edge; a click on them brings them out.");
            tuck.onClick = () =>
            {
                _plugin.Window.TuckSubTabs.Value = !_plugin.Window.TuckSubTabs.Value;
                _sideOut = false;
                _rebuildPage = true;
            };

            StepSubTabs(0f);
        }

        /// <summary>One sub-tab's button, for the column beside the window or the list in the rail; the caller places it.</summary>
        private RectTransform SubTabButton(Transform parent, Tab t, string s, bool on, Color idle, float height, bool ring)
        {
            bool added = _layout.IsAdded(t, s);
            bool active = _plugin.Modules.Any(m => m.Tab == t && _layout.SubOf(m) == s && IsActive(m));
            Clickable button = Pill(parent, "Sub", height, 10f, 6f, on ? Pal.accent : idle, on ? Pal.accent : Pal.C(Hover), 6f);
            var rect = (RectTransform)button.transform;
            if (on == false && ring)
                Kit.Ring("Ring", button.transform, Pal.C(0x0D0E10), 6f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Text text = Kit.Text("Text", button.transform, Kit.Escape(s), 11, on ? Pal.onAccent : Pal.C(Dim), TextAnchor.MiddleLeft, on);
            Kit.Flex(text.gameObject, height);
            button.Tint(on ? Pal.onAccent : Pal.C(Dim), on ? Pal.onAccent : Pal.C(TextC), text);
            button.onClick = () =>
            {
                // Tucked away, the first click only brings the column out.
                if (SubTabsInRail == false && SubTabsOut == false)
                {
                    BringSubTabsOut();
                    return;
                }
                _sub[t] = s;
                _sideOut = false;
                ShowTab(_tab);
            };
            if (added)
            {
                button.tooltip = "A sub-tab of your own. Right click to remove it.";
                button.onRightClick = e => OpenMenu(rect, new[] { "Remove \"" + s + "\"" }, -1, i =>
                {
                    _layout.Remove(t, s, _plugin.Modules);
                    SaveLayout();
                    _rebuildPage = true;
                }, 150f);
            }

            if (active)
                Kit.Size(Circle(button.transform, 5f, on ? Pal.onAccent : Pal.accent).gameObject, 5f, 5f);
            return rect;
        }

        private const float SideGap = 4f, SideItemHeight = 26f, SideItemGap = 3f, SideStackStep = 7f, SideFootButton = 20f;

        private readonly List<RectTransform> _sideItems = new List<RectTransform>();
        private RectTransform _sideFoot;
        /// <summary>How far out the column is, 0 tucked under the window to 1 beside it.</summary>
        private float _sideOpen = 1f;
        /// <summary>What the column was last placed by (see StepSubTabs).</summary>
        private Vector4 _sidePlaced;
        /// <summary>Tucked away, whether a click has brought the column out for now.</summary>
        private bool _sideOut;
        private float _sideLeftAt;

        /// <summary>Whether the sub-tabs are beside the window right now, rather than tucked under its edge.</summary>
        private bool SubTabsOut => _plugin.Window.TuckSubTabs.Value == false || _sideOut;

        private void BringSubTabsOut()
        {
            _sideOut = true;
            _sideLeftAt = Time.unscaledTime;
        }

        private Clickable SideFootIcon(RectTransform foot, float x, string icon, string tip)
        {
            Clickable button = Pill(foot, "Foot", SideFootButton, 0f, 0f, Pal.C(PageBg), Pal.C(Hover), 5f);
            ((RectTransform)button.transform).At(x, 0f, SideFootButton, SideFootButton);
            button.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Kit.Ring("Ring", button.transform, Pal.C(0x0D0E10), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            IconView view = Kit.Icon("Icon", button.transform, icon, Pal.C(Dim));
            button.Tint(Pal.C(Dim), Pal.C(TextC), view);
            button.tooltip = tip;
            return button;
        }

        /// <summary>A name for a new sub-tab of the tab; Enter adds it and opens it.</summary>
        private void OpenAddSubTab(RectTransform anchor, Tab tab)
        {
            RectTransform panel = OpenPopup(anchor, 170f);
            ((VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>()).padding = new RectOffset(6, 6, 6, 6);
            InputField name = null;
            name = Field(panel, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, text =>
            {
                ClosePopup();
                if (_layout.Add(tab, text) == false)
                    return;
                SaveLayout();
                _sub[tab] = _layout.Added(tab).Last();
                _rebuildPage = true;
            }, "Name of the sub-tab");
            PlacePopup();
            name.ActivateInputField();
        }

        /// <summary>The sub-tabs of a card's tab, to move the card onto one of them.</summary>
        private void OpenMoveMenu(RectTransform anchor, Module module)
        {
            string[] subs = SubsInUse(module.Tab).ToArray();
            // The module's own sub-tab is offered even when every card has been moved off it.
            if (module.Sub != null && subs.Contains(module.Sub) == false)
                subs = new[] { module.Sub }.Concat(subs).ToArray();
            string[] names = subs.Select(s => "Move to " + s).ToArray();
            OpenMenu(anchor, names, Array.IndexOf(subs, _layout.SubOf(module)), i =>
            {
                _layout.Move(module, subs[i]);
                SaveLayout();
                _rebuildPage = true;
            }, 170f);
        }

        private void SaveLayout()
        {
            _layoutEntry.Value = _layout.Write();
        }

        /// <summary>
        /// Where the column is this frame: beside the window - to its right, or to its left where the
        /// screen ends on the right - or, tucked away, under the window's edge with a third of its
        /// width showing and its buttons stacked on one another. It moves between the two.
        /// </summary>
        private void StepSubTabs(float deltaTime)
        {
            if (_side == null || _side.gameObject.activeSelf == false)
                return;

            // Brought out by a click, the column goes back under the edge once the pointer has left
            // it for a moment - unless one of its own menus is open.
            if (_plugin.Window.TuckSubTabs.Value && _sideOut)
            {
                if (_popupRect != null || RectTransformUtility.RectangleContainsScreenPoint(_side, Input.mousePosition, null))
                    _sideLeftAt = Time.unscaledTime;
                else if (Time.unscaledTime - _sideLeftAt > 0.8f)
                    _sideOut = false;
            }
            float target = SubTabsOut ? 1f : 0f;
            _sideOpen = Animated ? Mathf.MoveTowards(_sideOpen, target, deltaTime / SideTime) : target;
            float e = Ease(_sideOpen);

            float screenWidth = Screen.width / _canvas.scaleFactor;
            Vector2 window = _win.anchoredPosition;
            // Placed again only when something it is placed by has moved: this runs every frame the
            // window is open, and the column is at rest for nearly all of them. A step of no time is
            // the one made right after the column is built, which always places it.
            var placed = new Vector4(window.x, window.y, _sideOpen * 4096f + _sideItems.Count, screenWidth * 8f + _sideWidth);
            if (placed == _sidePlaced && deltaTime > 0f)
                return;
            _sidePlaced = placed;
            float shown = Mathf.Round(_sideWidth / 3f);
            float xOut = window.x + Width + SideGap, xIn = window.x + Width - (_sideWidth - shown);
            if (xOut + _sideWidth > screenWidth)
            {
                xOut = window.x - SideGap - _sideWidth;
                xIn = window.x - shown;
            }
            // The clip starts at the window's edge on the side the column stands, and takes it all in when out.
            bool left = xOut < window.x;
            float clipX = left ? xOut : window.x + Width;
            _sideClip.anchoredPosition = new Vector2(Mathf.Round(clipX), window.y - HeadHeight - 8f);
            _side.anchoredPosition = new Vector2(Mathf.Round(Mathf.Lerp(xIn, xOut, e)) - Mathf.Round(clipX), 0f);

            float step = Mathf.Lerp(SideStackStep, SideItemHeight + SideItemGap, e);
            for (int i = 0; i < _sideItems.Count; ++i)
                if (_sideItems[i] != null)
                    _sideItems[i].anchoredPosition = new Vector2(0f, -Mathf.Round(i * step));
            float height = Mathf.Round((_sideItems.Count - 1) * step) + SideItemHeight;
            if (_sideFoot != null)
            {
                // The two small buttons belong to the column when it is out; tucked, they are gone.
                _sideFoot.anchoredPosition = new Vector2(0f, -(height + SideItemGap));
                CanvasGroup foot = _sideFoot.GetComponent<CanvasGroup>();
                foot.alpha = e;
                foot.blocksRaycasts = e > 0.9f;
                if (e > 0.9f)
                    height += SideItemGap + SideFootButton;
            }
            _side.sizeDelta = new Vector2(_sideWidth, height);
            _sideClip.sizeDelta = new Vector2(_sideWidth + SideGap, height);
        }

        /// <summary>After the window has been dragged this frame, so the sub-tabs never trail it.</summary>
        private void LateUpdate()
        {
            if (_canvas != null && _canvas.gameObject.activeSelf)
                StepSubTabs(Time.unscaledDeltaTime);
        }

        #region Motion
        // All of it is short: the window is a tool, and anything it does more slowly is in the way.
        private const float OpenTime = 0.14f, PopupTime = 0.09f, SwitchTime = 0.12f, FoldTime = 0.14f, SideTime = 0.16f;

        private sealed class Motion
        {
            public float Start, Duration;
            public UnityEngine.Object Owner;
            public Action<float> Step;
            public Action Done;
        }

        private readonly List<Motion> _motions = new List<Motion>();
        private bool _shown;
        /// <summary>How open the window is, 0 to 1; it follows <see cref="Visible"/>.</summary>
        private float _openness;
        private string _pageShown;
        private readonly Dictionary<string, bool> _wasFolded = new Dictionary<string, bool>();
        /// <summary>The switches clicked a moment ago: what each was before, and when.</summary>
        private readonly Dictionary<object, KeyValuePair<bool, float>> _switched = new Dictionary<object, KeyValuePair<bool, float>>();

        private bool Animated => _plugin.Window.Animations.Value;

        private static float Ease(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        /// <summary>
        /// Runs a step from 0 to 1 over a time, for as long as the object it moves is alive - a page
        /// is rebuilt whenever something on it changes, and a movement on the old page just stops.
        /// With animations off the step is made once, at 1.
        /// </summary>
        private void Tween(float duration, UnityEngine.Object owner, Action<float> step, Action done = null)
        {
            if (Animated == false || duration <= 0f)
            {
                step(1f);
                done?.Invoke();
                return;
            }
            step(0f);
            _motions.Add(new Motion { Start = Time.unscaledTime, Duration = duration, Owner = owner, Step = step, Done = done });
        }

        /// <summary>The window's fade in and out, and every movement under way. Runs while the window is closing too.</summary>
        private void StepMotion()
        {
            if (_canvas == null)
                return;
            float target = _shown ? 1f : 0f;
            if (_openness != target)
            {
                _openness = Animated ? Mathf.MoveTowards(_openness, target, Time.unscaledDeltaTime / OpenTime) : target;
                ApplyOpenness();
            }
            if (_shown == false && _openness <= 0f && _menuAlone == false && _canvas.gameObject.activeSelf)
                _canvas.gameObject.SetActive(false);

            for (int i = _motions.Count - 1; i >= 0; --i)
            {
                Motion m = _motions[i];
                if (m.Owner == null)
                {
                    _motions.RemoveAt(i);
                    continue;
                }
                float t = Mathf.Clamp01((Time.unscaledTime - m.Start) / m.Duration);
                m.Step(Ease(t));
                if (t >= 1f)
                {
                    _motions.RemoveAt(i);
                    m.Done?.Invoke();
                }
            }
        }

        /// <summary>The window fades, and rises a few pixels into place as it does.</summary>
        private void ApplyOpenness()
        {
            float e = Ease(_openness);
            _fade.alpha = e;
            _fade.blocksRaycasts = _shown;
            _stage.anchoredPosition = new Vector2(0f, -Mathf.Round((1f - e) * 8f));
        }

        /// <summary>
        /// Opens or closes a card's body by its height. Opening, the height is only known once the
        /// page has been laid out, so the body starts shut and opens from there; closing, the caller
        /// rebuilds the page without the body when the movement is done.
        /// </summary>
        private void Fold(RectTransform body, bool open, Action done)
        {
            if (Animated == false)
            {
                done?.Invoke();
                return;
            }
            LayoutElement size = body.GetComponent<LayoutElement>() ?? body.gameObject.AddComponent<LayoutElement>();
            RectMask2D mask = body.GetComponent<RectMask2D>() ?? body.gameObject.AddComponent<RectMask2D>();
            Action<float> run = full => Tween(FoldTime, body, t =>
            {
                size.preferredHeight = full * (open ? t : 1f - t);
                _relayout = true;
            }, () =>
            {
                if (open)
                {
                    size.preferredHeight = -1f;
                    Destroy(mask);
                    _relayout = true;
                }
                done?.Invoke();
            });
            if (open == false)
            {
                run(body.rect.height);
                return;
            }
            size.preferredHeight = 0f;
            _afterLayout.Add(() =>
            {
                if (body == null)
                    return;
                size.preferredHeight = -1f;
                LayoutRebuilder.ForceRebuildLayoutImmediate(body);
                float full = LayoutUtility.GetPreferredHeight(body);
                run(full);
            });
        }
        #endregion

        private void ShowTab(string tab)
        {
            bool sameTab = _tab == tab;
            _tab = tab;
            if (_pageShown != null && _page != null && _scroll != null)
            {
                _pageScrollNorm[_pageShown] = _scroll.verticalNormalizedPosition;
                _pageScrollY[_pageShown] = _page.anchoredPosition.y;
            }
            _afterLayout.Clear();
            Tooltip.Hide();
            ClosePopup();

            // The rail and the chips are rebuilt with the page, and their refreshers with them.
            _chrome.Clear();
            _chrome.Add(_headChrome);
            BuildRail();

            bool special = tab == PresetsTab || tab == AboutTab || tab == UpgradeTab;
            Tab? current = null;
            if (_search == null && special == false)
                current = TabsInUse().First(x => Tabs.Name(x) == tab);
            BuildSubTabs(current);
            // A card opens with a movement only where it was closed a moment ago: on another page it
            // is simply a different card.
            string page = tab + "/" + (current.HasValue ? SubOf(current.Value) : "") + "/" + _search;
            if (page != _pageShown)
            {
                _pageShown = page;
                _wasFolded.Clear();
            }

            bool cards = _search == null && special == false;
            bool fill = OpenPage(cards ? page : null);
            if (_search != null)
                BuildSearchPage();
            else if (tab == PresetsTab)
                BuildPresetsPage();
            else if (tab == AboutTab)
                BuildAboutPage();
            else if (tab == UpgradeTab)
                BuildUpgradePage();
            else if (fill)
            {
                Tab t = current.Value;
                string sub = SubOf(t);
                foreach (Module m in _plugin.Modules.Where(m => m.Tab == t && (sub == null || _layout.SubOf(m) == sub)))
                    BuildCard(m);
            }

            bool hasY = _pageScrollY.TryGetValue(page, out float savedY);
            bool hasNorm = _pageScrollNorm.TryGetValue(page, out float savedNorm);
            _afterLayout.Add(() =>
            {
                if (_scroll == null || _page == null)
                    return;

                if (fill == false)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_page);
                if (hasY)
                {
                    float maxScroll = Mathf.Max(0f, _page.rect.height - _viewport.rect.height);
                    _page.anchoredPosition = new Vector2(_page.anchoredPosition.x, Mathf.Clamp(savedY, 0f, maxScroll));
                }
                else if (hasNorm)
                {
                    _scroll.verticalNormalizedPosition = savedNorm;
                }
                else
                {
                    _scroll.verticalNormalizedPosition = 1f;
                }
            });
            _dirty = true;
            // A page shown again is laid out already.
            if (fill)
                _relayout = true;
        }

        private static void Clear(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; --i)
                Destroy(parent.GetChild(i).gameObject);
            parent.DetachChildren();
        }

        // Shows the title or the search field in the head; kept across rebuilds of the chrome list.
        private Action _headChrome;
        #endregion

        #region Cards
        /// <summary>A rounded panel on the page; its children stack in a column.</summary>
        private static RectTransform Card(RectTransform parent, bool dim)
        {
            Image card = Kit.Box("Card", parent, Surface(dim ? CardOff : CardBg), 6f);
            Kit.Col(card.gameObject, 0f);
            Kit.Ring("Ring", card.transform, Pal.C(CardEdge), 6f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return card.rectTransform;
        }

        private static RectTransform CardBody(RectTransform card)
        {
            RectTransform body = Kit.Node("Body", card);
            Kit.Col(body.gameObject, 4f, new RectOffset(12, 12, 2, 10));
            return body;
        }

        /// <summary>A card's title alone, for the cards that are not modules.</summary>
        private static void CardTitle(RectTransform card, string title)
        {
            RectTransform head = Kit.Node("Head", card);
            Kit.Row(head.gameObject, 8f, 12f, 12f);
            Kit.Size(head.gameObject, -1f, 32f);
            Kit.Text("Name", head, title, 12, Pal.C(TextC), TextAnchor.MiddleLeft, true);
        }

        private void BuildCard(Module module, Func<Param, bool> filter = null)
        {
            _view.Modules.Add(module);
            bool on = module.Enabled == null || module.Enabled.Value;
            bool folded;
            if (filter != null)
                folded = false;
            else if (_folded.TryGetValue(module.Id, out folded) == false)
                folded = on == false;   // an effect that is off stays out of the way

            RectTransform card = Card(_page, on == false);

            Clickable head = Pill(card, "Head", 34f, 10f, 8f, Color.clear, filter != null ? Color.clear : Pal.C(0x2E3137), 6f);
            head.GetComponent<HorizontalLayoutGroup>().padding.right = 6;
            if (module.Enabled != null)
                Switch((RectTransform)head.transform, module.Enabled, string.Format(Lang.T("Turn {0} on or off"), Lang.T(module.Name)));
            Kit.Text("Name", head.transform, module.Name, 12, on ? Pal.C(TextC) : Pal.C(Dim), TextAnchor.MiddleLeft, on);
            Kit.Spacer(head.transform);
            Param[] timelineParams = _plugin.Window.ShowTimelineButtons.Value
                ? module.AllParams().Where(TimelineIntegration.Supports).ToArray() : Array.Empty<Param>();
            if (_plugin.Window.ShowTimelineButtons.Value && timelineParams.Length > 0)
            {
                Clickable allTracks = null;
                allTracks = Button((RectTransform)head.transform, "T...", () =>
                    OpenMenu((RectTransform)allTracks.transform,
                        timelineParams.Select(p => p.Label + " [" + p.Key + "]").ToArray(), -1,
                        index => { TimelineIntegration.Select(timelineParams[index]); _dirty = true; }, 280f),
                    "Choose any Timeline value in this effect, including advanced or currently hidden settings.");
                Kit.Size(allTracks.gameObject, 30f, 20f);
                _refreshers.Add(() => allTracks.disabled = !TimelineIntegration.Available);
            }
            if (module.Enabled != null)
                TimelineButton((RectTransform)head.transform, () => module.Enabled);
            Clickable reset = IconButton((RectTransform)head.transform, "undo", string.Format(Lang.T("Reset {0} to its defaults"), Lang.T(module.Name)), module.Reset);
            _refreshers.Add(() => reset.gameObject.SetActive(module.IsChanged));
            RectTransform body = null;
            if (filter == null)
            {
                RectTransform chev = Kit.Node("Chevron", head.transform);
                Kit.Size(chev.gameObject, 14f, 14f);
                Kit.Row(chev.gameObject, 0f, 0f, 0f, TextAnchor.MiddleCenter);
                Kit.Icon("Icon", chev, folded ? "right" : "down", Pal.C(Faint));
                head.onClick = () =>
                {
                    Action apply = () =>
                    {
                        _folded[module.Id] = !folded;
                        _rebuildPage = true;
                    };
                    // Closing, the body folds up first and the page is rebuilt without it.
                    if (folded == false && body != null)
                        Fold(body, false, apply);
                    else
                        apply();
                };
                // A card can be moved onto another sub-tab of its tab.
                if (SubsInUse(module.Tab).Skip(1).Any())
                    head.onRightClick = e => OpenMoveMenu((RectTransform)head.transform, module);

                bool wasFolded;
                bool opened = _wasFolded.TryGetValue(module.Id, out wasFolded) && wasFolded && folded == false;
                _wasFolded[module.Id] = folded;
                if (folded)
                    return;
                body = CardBody(card);
                if (opened)
                    Fold(body, true, null);
            }
            else
                body = CardBody(card);

            CanvasGroup group = body.gameObject.AddComponent<CanvasGroup>();
            if (module.Enabled != null)
                _refreshers.Add(() => group.alpha = module.Enabled.Value ? 1f : 0.5f);

            Text notice = Kit.Paragraph("Notice", body, "", 11, Pal.accent);
            notice.lineSpacing = 1.2f;
            ShowWhen(notice.rectTransform, () =>
            {
                string text = module.Notice(_plugin.Context);
                notice.text = Lang.T(text) ?? "";
                return text != null;
            });

            var advanced = new List<Param>();
            var boxed = new List<Param>();
            bool first = true;
            _objects = module as IObjectModule;
            if (_objects != null && filter == null)
            {
                BuildObjectList(body, _objects);
                first = false;
            }
            foreach (Param p in module.Params)
            {
                if (filter != null && filter(p) == false)
                    continue;
                var grading = filter == null ? module as HS2PostProcessing.Modules.ColorGrading : null;
                if (grading != null)
                {
                    ColorParam[] colors;
                    FloatParam[] levels;
                    CurveParam[] curves;
                    if (grading.TryWheelGroup(p, out colors, out levels))
                    {
                        RectTransform style = ChoiceRow(body, _plugin.Window.ColorControls, _plugin.Window.ColorControls);
                        if (p.ShownWhen != null)
                            ShowWhen(style, p.ShownWhen);
                        if (_plugin.Window.ColorControls.Value == HS2PostProcessing.Modules.WindowSettings.ColorControlStyle.Wheels)
                            BuildInlineWheels(body, p, colors, levels, true);
                        else
                            BuildRow(body, p, filter == null, true);
                        first = false;
                        continue;
                    }
                    if (grading.IsWheelContinuation(p) &&
                        _plugin.Window.ColorControls.Value == HS2PostProcessing.Modules.WindowSettings.ColorControlStyle.Wheels)
                        continue;
                    if (grading.TryCurveGroup(p, out curves))
                    {
                        BuildInlineCurves(body, p, curves, first == false, () => grading.CurvesUseYrgb);
                        first = false;
                        continue;
                    }
                    if (grading.IsCurveContinuation(p))
                        continue;
                }
                if (p.Box != null && filter == null)
                    boxed.Add(p);
                else if (p.Advanced && filter == null)
                    advanced.Add(p);
                else if (filter == null && p is BoolParam && p.Heading == "High-Quality Options")
                {
                    if (module.Params.Where(q => q is BoolParam && q.Heading == p.Heading).FirstOrDefault() == p)
                    {
                        BuildBoolColumns(body, module.Params.Where(q => q is BoolParam && q.Heading == p.Heading)
                            .Cast<BoolParam>().ToList(), p.Heading, first == false);
                        first = false;
                    }
                }
                else
                {
                    BuildRow(body, p, filter == null, first == false);
                    first = false;
                }
            }

            if (filter != null)
                return;

            foreach (ModuleAction a in module.Actions)
            {
                RectTransform line = Line(body);
                Kit.Size(Kit.Node("Indent", line).gameObject, LabelWidth, 1f);
                Button(line, a.Label, a.Run, a.Tooltip);
                if (a.ShownWhen != null)
                    ShowWhen(line, a.ShownWhen);
            }

            var dof = module as HS2PostProcessing.Modules.DepthOfField;
            if (dof != null)
                BuildDofCharacterList(body, dof);

            if (advanced.Count > 0)
            {
                bool open = _openAdvanced.Contains(module.Id);
                Clickable more = Pill(body, "More", 22f, 0f, 5f, Color.clear, Color.clear, 3f);
                RectTransform chev = Kit.Node("Chevron", more.transform);
                Kit.Size(chev.gameObject, 10f, 10f);
                Kit.Row(chev.gameObject, 0f, 0f, 0f, TextAnchor.MiddleCenter);
                IconView icon = Kit.Icon("Icon", chev, open ? "down" : "right", Pal.C(Dim));
                Text label = Kit.Text("Text", more.transform, "More settings", 11, Pal.C(Dim));
                // Only the advanced rows shown right now count; with none (all hidden by another
                // setting, an engine's own rows say) the pill goes too.
                var shown = new List<Func<bool>>();
                foreach (Param p in advanced)
                    shown.Add(Visibility(p) ?? (() => true));
                Func<int> visible = () => shown.Count(f => f());
                Text count = Kit.Text("Count", more.transform, "", 11, Pal.C(Faint));
                _refreshers.Add(() => count.text = visible().ToString(CultureInfo.InvariantCulture));
                ShowWhen((RectTransform)more.transform, () => visible() > 0);
                more.Tint(Pal.C(Dim), Pal.C(TextC), label, icon);
                more.onClick = () =>
                {
                    if (_openAdvanced.Remove(module.Id) == false)
                        _openAdvanced.Add(module.Id);
                    _rebuildPage = true;
                };
                if (open)
                {
                    RectTransform box = Kit.Node("Advanced", body);
                    Kit.Col(box.gameObject, 4f, new RectOffset(10, 0, 2, 0));
                    Image rule = Kit.Box("Rule", box, Pal.C(Rule));
                    rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    rule.rectTransform.Css(3f, 0f, float.NaN, 0f, 1f);
                    bool firstAdv = true;
                    foreach (Param p in advanced)
                    {
                        BuildRow(box, p, true, firstAdv == false);
                        firstAdv = false;
                    }
                }
            }

            // A param group that asked for a box of its own is a card of its own, after the module's.
            foreach (string boxName in boxed.Select(p => p.Box).Distinct())
            {
                List<Param> rows = boxed.Where(p => p.Box == boxName).ToList();
                RectTransform boxCard = Card(_page, on == false);
                CardTitle(boxCard, boxName);
                RectTransform boxBody = CardBody(boxCard);
                if (module.Enabled != null)
                {
                    CanvasGroup dim = boxBody.gameObject.AddComponent<CanvasGroup>();
                    _refreshers.Add(() => dim.alpha = module.Enabled.Value ? 1f : 0.5f);
                }
                // The card goes when every row in it is hidden by another setting, as the advanced pill does.
                var shownInBox = new List<Func<bool>>();
                foreach (Param p in rows)
                    shownInBox.Add(Visibility(p) ?? (() => true));
                ShowWhen(boxCard, () => shownInBox.Count(f => f()) > 0);
                foreach (Param p in rows)
                    BuildRow(boxBody, p, false, false);
            }
        }

        // The object module whose card is being built, if any: its per-object rows show only while something is selected.
        private IObjectModule _objects;

        private Func<bool> Visibility(Param p)
        {
            IObjectModule objects = _objects;
            if (p.PerObject == false || objects == null)
                return p.ShownWhen;
            Func<bool> own = p.ShownWhen;
            return () => objects.SelectedIndex >= 0 && (own == null || own());
        }

        private void TimelineButton(RectTransform parent, Func<Param> parameter)
        {
            if (!_plugin.Window.ShowTimelineButtons.Value || !TimelineIntegration.Supports(parameter())) return;
            Clickable button = Button(parent, "T", () =>
            {
                if (TimelineIntegration.Select(parameter())) _dirty = true;
            }, "Select this value in Timeline, then add the track/keyframes there. Float/color/vector interpolate; modes, assets and curves hold their key value.");
            Kit.Size(button.gameObject, 22f, 20f);
            bool? wasSelected = null;
            _refreshers.Add(() =>
            {
                Param p = parameter();
                button.disabled = !TimelineIntegration.Available ||
                    p.PerObject && (TimelineIntegration.ObjectModuleFor(p)?.SelectedIndex ?? -1) < 0;
                bool selected = TimelineIntegration.IsSelected(p);
                if (selected == wasSelected) return;
                wasSelected = selected;
                button.normal = selected ? Pal.Accent(0.25f) : Color.clear;
                button.Refresh();
            });
        }
        private void BuildRow(RectTransform parent, Param p, bool withHeading, bool ruleAbove)
        {
            Func<bool> shown = Visibility(p);
            if (withHeading && string.IsNullOrEmpty(p.Heading) == false)
                Caption(parent, p.Heading, ruleAbove, shown);

            RectTransform row = null;
            if (p is FloatParam f)
                row = FloatRow(parent, f);
            else if (p is IChoice c)
                row = ChoiceRow(parent, p, c);
            else if (p is BoolParam b)
                row = BoolRow(parent, b);
            else if (p is ColorParam col)
                row = ColorRow(parent, col);
            else if (p is CurveParam curve)
                row = CurveRow(parent, curve);
            else if (p is VectorParam vec)
                row = VectorRow(parent, vec);
            else if (p is MaskParam mask)
                row = MaskRow(parent, mask);
            else if (p is TextParam text && text.Shown)
                row = TextRow(parent, text);
            if (row != null)
                TimelineButton(row, () => p);
            if (row != null && shown != null)
                ShowWhen(row, shown);
        }

        /// <summary>
        /// The objects an object module lists: a switch and a name per row, the selected one marked;
        /// a click selects. Redrawn whenever the list changes (a light added, renamed, switched).
        /// </summary>
        private void BuildObjectList(RectTransform body, IObjectModule objects)
        {
            objects.Refresh();
            int version = objects.ListVersion;
            // Listed again twice a second at most. The refreshers run on every change - every frame of
            // a slider drag - and listing means going through the scene's lights each time.
            float listedAt = Time.unscaledTime;
            _refreshers.Add(() =>
            {
                if (Time.unscaledTime - listedAt >= 0.45f)
                {
                    listedAt = Time.unscaledTime;
                    objects.Refresh();
                }
                if (objects.ListVersion != version)
                    _invalidModules.Add((Module)objects);
            });

            Image frame = Kit.Box("List", body, Pal.C(Sunk), 5f);
            Kit.Col(frame.gameObject, 1f, new RectOffset(3, 3, 3, 3));
            Kit.Ring("Ring", frame.transform, Pal.C(SunkEdge), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rows = frame.rectTransform;
            const float rowHeight = 24f;

            // Which rows there are: a header where a run of objects in one folder starts (Studio's
            // folders, in the workspace's order), and the objects of an open folder under it. The
            // selected one's folder is opened first, so a pick made in Studio is never hidden.
            string listId = (objects as Module)?.Id ?? "";
            int selectedIndex = objects.SelectedIndex;
            if (selectedIndex >= 0 && _plugin.AutoExpandLightSelection.Value && selectedIndex != Or(_lastExpandedFor, listId, -1))
            {
                string folder = objects.FolderOf(selectedIndex);
                if (folder != null)
                    _collapsedFolders.Remove(listId + "/" + folder);
            }
            _lastExpandedFor[listId] = selectedIndex;
            var plan = new List<KeyValuePair<int, string>>();   // an object's index, or -1 and a folder's name
            string run = null;
            for (int i = 0; i < objects.ObjectCount; ++i)
            {
                string folder = objects.FolderOf(i);
                if (folder != run)
                {
                    run = folder;
                    if (folder != null)
                        plan.Add(new KeyValuePair<int, string>(-1, folder));
                }
                if (folder == null || _collapsedFolders.Contains(listId + "/" + folder) == false)
                    plan.Add(new KeyValuePair<int, string>(i, folder));
            }

            const int visibleRows = 7;
            ScrollRect listScroll = null;
            if (plan.Count > visibleRows)
            {
                rows = ScrollArea(frame.rectTransform, visibleRows * (rowHeight + 1f), out listScroll);
                Kit.Col(rows.gameObject, 1f);
            }
            if (objects.ObjectCount == 0)
            {
                RectTransform empty = Kit.Node("Empty", rows);
                Kit.Size(empty.gameObject, -1f, 30f);
                Text t = Kit.Text("Text", empty, objects.EmptyText, 11, Pal.C(Faint), TextAnchor.MiddleCenter);
                t.rectTransform.Fill();
            }
            int selectedRow = -1;
            for (int r = 0; r < plan.Count; ++r)
            {
                int i = plan[r].Key;
                if (i < 0)
                {
                    string folder = plan[r].Value, key = listId + "/" + folder;
                    bool closed = _collapsedFolders.Contains(key);
                    int inside = 0;
                    for (int k = 0; k < objects.ObjectCount; ++k)
                        if (objects.FolderOf(k) == folder)
                            ++inside;
                    Clickable header = Pill(rows, "Folder", rowHeight, 4f, 4f, Color.clear, Pal.C(CardBg), 4f);
                    Kit.Icon("Chevron", header.transform, closed ? "right" : "down", Pal.C(Dim));
                    Text title = Kit.Text("Name", header.transform, Kit.Escape(folder), 11, Pal.C(Dim), TextAnchor.MiddleLeft, true);
                    Kit.Flex(title.gameObject, rowHeight);
                    Kit.Text("Count", header.transform, inside.ToString(), 10, Pal.C(Faint), TextAnchor.MiddleRight);
                    header.tooltip = closed ? "Show the lights in this folder" : "Hide the lights in this folder";
                    header.onClick = () =>
                    {
                        if (_collapsedFolders.Remove(key) == false)
                            _collapsedFolders.Add(key);
                        _rebuildPage = true;
                    };
                    continue;
                }
                int index = i;
                bool selected = i == selectedIndex;
                if (selected)
                    selectedRow = r;
                // Inside a folder the row starts further in, under its header.
                Clickable row = Pill(rows, "Item", rowHeight, plan[r].Value != null ? 14f : 4f, 4f, selected ? Pal.C(Hover) : Color.clear, Pal.C(CardBg), 4f);
                Image bar = Kit.Box("Bar", row.transform, Pal.accent, 1f);
                bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                bar.rectTransform.Css(0f, 5f, float.NaN, 5f, 2f);
                bar.gameObject.SetActive(selected);
                // A refresh earlier in this same UI pass can remove/reorder objects. Old rows
                // must neither read stale indices nor write to a different object at that index.
                Func<bool> currentRow = () => objects.ListVersion == version && index < objects.ObjectCount;
                Text name = Kit.Text("Name", row.transform, Kit.Escape(objects.ObjectName(i)), 11, selected ? Pal.C(TextC) : Pal.C(Dim), TextAnchor.MiddleLeft, selected);
                Kit.Flex(name.gameObject, rowHeight);
                row.Tint(selected ? Pal.C(TextC) : Pal.C(Dim), Pal.C(TextC), name);
                row.onClick = () =>
                {
                    if (currentRow() == false)
                        return;
                    objects.SelectedIndex = index;
                    objects.SelectInStudio(index);
                    _dirty = true;
                };
                _refreshers.Add(() =>
                {
                    if (currentRow() == false)
                        return;
                    bool now = objects.SelectedIndex == index;
                    if (now == selected)
                        return;
                    selected = now;
                    bar.gameObject.SetActive(now);
                    row.normal = now ? Pal.C(Hover) : Color.clear;
                    name.fontStyle = now ? FontStyle.Bold : FontStyle.Normal;
                    row.Tint(now ? Pal.C(TextC) : Pal.C(Dim), Pal.C(TextC), name);
                    row.Refresh();
                });
                if (objects.ObjectHasOn(index))
                    SwitchControl((RectTransform)row.transform,
                        () => currentRow() && objects.ObjectOn(index),
                        on => { if (currentRow()) objects.SetObjectOn(index, on); },
                        "Switch it on or off", listId + "#" + index);
                // Last in the row's layout, so the timeline button sits against its right edge.
                if (_plugin.Window.ShowTimelineButtons.Value && TimelineIntegration.SupportsOn((Module)objects))
                {
                    Clickable timeline = Button((RectTransform)row.transform, "T", () =>
                    {
                        if (currentRow()) TimelineIntegration.SelectOn((Module)objects, index);
                    }, "Select this object's On/Off track in Timeline, then add it there.");
                    Kit.Size(timeline.gameObject, 22f, 20f);
                    _refreshers.Add(() => timeline.disabled = !TimelineIntegration.Available || !currentRow());
                }
            }

            int lastSelection = selectedIndex;
            _refreshers.Add(() =>
            {
                if (objects.ListVersion != version)
                    return;
                int now = objects.SelectedIndex;
                if (now == lastSelection)
                    return;
                lastSelection = now;
                if (now < 0)
                    return;
                string folder = objects.FolderOf(now);
                if (_plugin.AutoExpandLightSelection.Value && folder != null &&
                    _collapsedFolders.Remove(listId + "/" + folder))
                {
                    _invalidModules.Add((Module)objects);
                    return;
                }
                int rowIndex = plan.FindIndex(item => item.Key == now);
                if (listScroll != null && rowIndex >= 0)
                    listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(
                        (rowIndex - visibleRows / 2) / (float)(plan.Count - visibleRows));
                _listSelection[listId] = now;
            });

            // The selected row, brought into view when the selection is a new one (a pick made in
            // Studio, usually): a list that has to be scrolled to find what was just selected is half
            // a sync. Left alone otherwise, so scrolling by hand is not fought.
            if (listScroll != null)
            {
                int hidden = plan.Count - visibleRows;
                float keep;
                bool moved = Or(_listSelection, listId, -2) != selectedIndex;
                if (selectedRow >= 0 && moved)
                    keep = 1f - Mathf.Clamp01((selectedRow - visibleRows / 2) / (float)hidden);
                else
                    keep = Or(_listScroll, listId, 1f);
                _afterLayout.Add(() =>
                {
                    if (listScroll != null)
                        listScroll.verticalNormalizedPosition = keep;
                });
                listScroll.onValueChanged.AddListener(v => _listScroll[listId] = v.y);
                _listScroll[listId] = keep;
            }
            _listSelection[listId] = selectedIndex;

            if (objects.ListActions.Count > 0)
            {
                RectTransform actions = Line(body);
                foreach (ModuleAction a in objects.ListActions)
                {
                    ModuleAction action = a;
                    Button(actions, a.Label, () =>
                    {
                        action.Run();
                        _rebuildPage = true;
                    }, a.Tooltip);
                }
                RectTransform bottom = Kit.Node("ListActionsBottom", body);
                bottom.gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;
            }

            Text hint = Kit.Paragraph("Hint", body, "Pick one above to edit it.", 11, Pal.C(Faint));
            ShowWhen(hint.rectTransform, () => objects.ObjectCount > 0 && objects.SelectedIndex < 0);
        }

        /// <summary>Shows a row only while the condition holds, re-checked on every refresh.</summary>
        private void ShowWhen(RectTransform row, Func<bool> condition)
        {
            Action check = () =>
            {
                bool shown = condition();
                if (row.gameObject.activeSelf == shown)
                    return;
                row.gameObject.SetActive(shown);
                _relayout = true;
            };
            check();
            _refreshers.Add(check);
        }

        /// <summary>
        /// The Depth of Field card's character list, under its Focus button: one button a character,
        /// putting the "DOF Target" on its face. Rebuilt when the scene's characters change.
        /// </summary>
        private void BuildDofCharacterList(RectTransform body, HS2PostProcessing.Modules.DepthOfField dof)
        {
            RectTransform head = Line(body);
            Kit.Size(Kit.Node("Indent", head).gameObject, LabelWidth, 1f);
            Kit.Text("Label", head, "Focus on character", 11, Pal.C(Dim));

            RectTransform list = Kit.Node("Characters", body);
            Kit.Col(list.gameObject, 1f);

            // Read once as the card builds: the page rebuilds when the window opens on the tab.
            List<KeyValuePair<string, Action>> characters = dof.CharacterFocusActions();
            if (characters.Count == 0)
            {
                RectTransform row = Line(list);
                Kit.Size(Kit.Node("Indent", row).gameObject, LabelWidth, 1f);
                Kit.Text("Empty", row, "No characters", 11, Pal.C(Faint));
            }
            else
            {
                foreach (KeyValuePair<string, Action> c in characters)
                {
                    RectTransform row = Line(list);
                    Kit.Size(Kit.Node("Indent", row).gameObject, LabelWidth, 1f);
                    Button(row, Kit.Escape(c.Key), c.Value, "Focus on this character's face");
                }
            }

            // The Workspace is Studio's; elsewhere the list stays hidden.
            Func<bool> visible = () => KKAPI.Studio.StudioAPI.InsideStudio;
            ShowWhen(head, visible);
            ShowWhen(list, visible);
        }
        #endregion

        #region Rows
        /// <summary>
        /// The name of a setting: brighter, with an accent dot, once it differs from its default.
        /// Double-click resets it.
        /// </summary>
        private void Label(RectTransform line, Param p)
        {
            Text label = Kit.Text("L", line, p.Label, 11, Pal.C(Dim));
            Kit.Size(label.gameObject, LabelWidth, RowHeight);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = true;
            Clickable c = label.gameObject.AddComponent<Clickable>();
            c.tooltip = (string.IsNullOrEmpty(p.Tooltip) ? "" : Lang.T(p.Tooltip) + "\n") + Lang.T("Double-click to reset.");
            c.onDown = e =>
            {
                if (e.clickCount == 2)
                    p.Reset();
            };
            PaintArea mark = Circle(label.transform, 4f, Pal.accent);
            RectTransform mr = mark.rectTransform;
            mr.anchorMin = mr.anchorMax = new Vector2(0f, 0.5f);
            mr.sizeDelta = new Vector2(5f, 5f);
            mr.anchoredPosition = new Vector2(Mathf.Min(LabelWidth - 4f, Mathf.Ceil(Kit.TextWidth(p.Label, 11)) + 7f), 0f);
            _refreshers.Add(() =>
            {
                bool isDefault = p.IsDefault;
                label.color = p is BoolParam b ? (b.Value ? Pal.C(TextC) : Pal.C(Dim))
                                               : (isDefault ? Pal.C(Dim) : Pal.C(TextC));
                mark.gameObject.SetActive(isDefault == false);
            });
        }

        /// <summary>
        /// A number: a thin track with a knob, and the value in a box beside it that can be typed into.
        /// Pressing on the track jumps the knob there; Shift while dragging moves it ten times slower.
        /// A range that spans zero fills from zero, so a signed value reads at a glance.
        /// </summary>
        private RectTransform FloatRow(RectTransform parent, FloatParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);

            Image hit = Kit.Box("Slider", line, Color.clear);
            hit.raycastTarget = true;
            Kit.Flex(hit.gameObject, RowHeight);
            RectTransform rect = hit.rectTransform;
            RectTransform areaNode = Kit.Node("Track", rect).Fill();
            PaintArea area = areaNode.gameObject.AddComponent<PaintArea>();
            area.raycastTarget = false;
            areaNode.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            Module owner = _plugin.Modules.FirstOrDefault(m => m.Params.Contains(p));

            // The slider's maximum: a soft-max param grows when a larger value is typed, and with +.
            // Every other param's track is its whole range.
            Func<float> max = () =>
            {
                if (p.HasSoftMax == false)
                    return p.Max;
                if (p.Value > p.DisplayMax)
                    p.DisplayMax = Mathf.Min(p.Max, p.Value);
                return p.DisplayMax;
            };

            bool hover = false, dragging = false;
            Func<bool> faded = () => owner != null && owner.Enabled != null && owner.Enabled.Value == false;
            area.draw = a =>
            {
                float m = max();
                float zero = p.Min < 0f && m > 0f ? Mathf.InverseLerp(p.Min, m, 0f) : 0f;
                float def = Mathf.InverseLerp(p.Min, m, p.Default);
                DrawSlider(a, Mathf.InverseLerp(p.Min, m, p.Value), zero, def, hover || dragging, dragging, faded() ? 0.5f : 1f, p.Track);
            };

            Func<PointerEventData, float> at = e =>
            {
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, null, out local);
                Rect r = rect.rect;
                return Mathf.Clamp01((local.x - r.xMin - KnobInset) / Mathf.Max(1f, r.width - KnobInset * 2f));
            };
            float startValue = 0f, startT = 0f;
            Clickable press = hit.gameObject.AddComponent<Clickable>();
            press.onDown = e =>
            {
                startValue = p.Value;
                startT = at(e);
                if (Input.GetKey(KeyCode.LeftShift) == false && Input.GetKey(KeyCode.RightShift) == false)
                    p.Value = Snap(Mathf.Lerp(p.Min, max(), startT), p.Format);
                dragging = true;
                area.Redraw();
            };
            DragHandler drag = hit.gameObject.AddComponent<DragHandler>();
            drag.onBeginDrag = e => startValue = p.Value;
            drag.onDrag = e =>
            {
                float t = at(e);
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    p.Value = Snap(Mathf.Clamp(startValue + (t - startT) * (max() - p.Min) * 0.1f, p.Min, p.Max), p.Format + "0");
                else
                {
                    startT = t;
                    p.Value = Snap(Mathf.Lerp(p.Min, max(), t), p.Format);
                }
            };
            PointerUpHandler up = hit.gameObject.AddComponent<PointerUpHandler>();
            up.onPointerUp = e =>
            {
                dragging = false;
                area.Redraw();
            };
            hit.gameObject.AddComponent<HoverHandler>().onHover = h =>
            {
                hover = h;
                area.Redraw();
            };

            // What the row last drew, so a refresh that finds the value as it was does nothing at all.
            float shown = float.NaN;
            InputField field = Field(line, 52f, TextAnchor.MiddleRight, InputField.ContentType.DecimalNumber, s =>
            {
                float v;
                if (float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    p.Value = v;
                shown = float.NaN;   // the box shows the value again, whatever was typed
                _dirty = true;
            });

            // A soft-max track grows and shrinks by hand, as Graphics' light intensity did.
            if (p.HasSoftMax)
            {
                Clickable minus = Pill(line, "MaxMinus", 22f, 0f, 0f, Color.clear, Pal.C(Hover), 4f);
                Kit.Size(minus.gameObject, 22f, 22f);
                minus.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Kit.Text("Text", minus.transform, "-", 13, Pal.C(Dim), TextAnchor.MiddleCenter);
                minus.tooltip = "Shrink the slider's maximum.";
                minus.onClick = () => { p.DisplayMax = Mathf.Max(p.SoftMax, p.DisplayMax - 1f); area.Redraw(); };

                Clickable plus = Pill(line, "MaxPlus", 22f, 0f, 0f, Color.clear, Pal.C(Hover), 4f);
                Kit.Size(plus.gameObject, 22f, 22f);
                plus.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Kit.Text("Text", plus.transform, "+", 13, Pal.C(Dim), TextAnchor.MiddleCenter);
                plus.tooltip = "Grow the slider's maximum.";
                plus.onClick = () => { p.DisplayMax = Mathf.Min(p.Max, p.DisplayMax + 1f); area.Redraw(); };
            }

            _refreshers.Add(() =>
            {
                float key = p.Value + (faded() ? 1e6f : 0f);
                if (key == shown)
                    return;
                // Not while it is being typed into; it catches up when the box is left.
                if (field.isFocused)
                {
                    area.Redraw();
                    return;
                }
                shown = key;
                field.text = p.Value.ToString(p.Format, CultureInfo.InvariantCulture);
                area.Redraw();
            });
            return line;
        }

        private static void DrawSlider(PaintArea a, float t, float zero, float def, bool hot, bool dragging, float alpha,
            Color[] track = null, float visualScale = 1f)
        {
            Color under = Pal.C(CardOff);
            Func<Color, Color> fade = c => alpha >= 1f ? c : Color.Lerp(under, c, alpha);
            float x0 = KnobInset * visualScale, len = Mathf.Max(1f, a.width - x0 * 2f), cy = Mathf.Round(a.height * 0.5f);
            Func<float, float> x = v => x0 + v * len;

            float outer = 5f * visualScale, inner = 3f * visualScale;
            a.RoundRect(x0 - visualScale, cy - outer * 0.5f, len + visualScale * 2f, outer, outer * 0.5f, fade(Pal.C(Rule)));
            a.RoundRect(x0, cy - inner * 0.5f, len, inner, inner * 0.5f, fade(Pal.C(0x15171B)));
            if (zero > 0f)
                a.Rect(Mathf.Round(x(zero)) - 0.5f * visualScale, cy - 4.5f * visualScale,
                    visualScale, 9f * visualScale, fade(Pal.C(0x5A5D63)));
            else if (def > 0.001f)
                a.Rect(Mathf.Round(x(def)) - 0.5f * visualScale, cy + 3f * visualScale,
                    visualScale, 3f * visualScale, fade(Pal.C(0x6F7278)));
            if (track != null && track.Length > 1)
            {
                // A track that shows what the value does, from one end's colour to the other's: the
                // whole of it is painted, so there is no filled part - the knob says where the value is.
                float step = len / (track.Length - 1);
                for (int i = 0; i < track.Length - 1; ++i)
                {
                    Color left = fade(track[i]), right = fade(track[i + 1]);
                    a.Gradient(x0 + i * step, cy - inner * 0.5f, step, inner, left, right, right, left);
                }
            }
            else
            {
                float from = x(Mathf.Min(zero, t)), to = x(Mathf.Max(zero, t));
                if (to - from > 0.5f)
                    a.RoundRect(from, cy - inner * 0.5f, to - from, inner, inner * 0.5f, fade(Pal.accent));
            }

            float k = x(t);
            if (hot)
                a.Circle(k, cy, (dragging ? 10f : 9f) * visualScale, Pal.Accent(0.28f * alpha));
            a.Circle(k, cy + visualScale, 6.5f * visualScale, new Color(0f, 0f, 0f, 0.45f * alpha));
            a.Circle(k, cy, 6f * visualScale, fade(new Color(0.914f, 0.922f, 0.937f, 1f)));
        }

        /// <summary>A short choice as segments; a long one as a box that opens a list.</summary>
        private RectTransform ChoiceRow(RectTransform parent, Param p, IChoice choice)
        {
            RectTransform line = Line(parent);
            Label(line, p);

            // A file's list is its folder read from the disk: not asked for until its menu opens.
            bool segmented = (p is FileParam) == false && (p.SegmentColumns > 0 || (choice.Names.Length <= 4 && choice.Names.Sum(n => n.Length) <= 26));
            if (segmented)
            {
                int cols = choice.Names.Length;
                if (p.SegmentColumns > 0)
                {
                    float segAvail = Width - RailWidth - LabelWidth - 52f;
                    int maxCols = Mathf.Max(1, Mathf.FloorToInt(segAvail / 100f));
                    cols = Mathf.Clamp(p.SegmentColumns, 1, maxCols);
                }
                int rows = Mathf.Max(1, Mathf.CeilToInt(choice.Names.Length / (float)cols));
                float boxHeight = rows * 20f + (rows - 1) * 2f + 4f;
                if (rows > 1)
                {
                    line.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
                    Kit.Size(line.gameObject, -1f, boxHeight);
                }

                Image box = Kit.Box("Seg", line, Pal.C(Sunk), 5f);
                if (rows == 1)
                    Kit.Row(box.gameObject, 2f).padding = new RectOffset(2, 2, 2, 2);
                else
                    Kit.Col(box.gameObject, 2f, new RectOffset(2, 2, 2, 2));
                Kit.Flex(box.gameObject, boxHeight);
                var segments = new List<Clickable>();
                var texts = new List<Text>();
                for (int r = 0; r < rows; ++r)
                {
                    Transform rowParent = box.transform;
                    if (rows > 1)
                    {
                        RectTransform sub = Kit.Node("Row", box.transform);
                        Kit.Row(sub.gameObject, 2f);
                        Kit.Size(sub.gameObject, -1f, 20f);
                        rowParent = sub;
                    }
                    int start = r * cols;
                    int end = Mathf.Min(choice.Names.Length, start + cols);
                    for (int i = start; i < end; ++i)
                    {
                        int index = i;
                        Clickable seg = Pill(rowParent, "Item", 20f, 4f, 0f, Color.clear, Pal.C(CardBg), 3f);
                        seg.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                        Kit.Flex(seg.gameObject, 20f);
                        Text txt = Kit.Text("Text", seg.transform, choice.Names[i], 11, Pal.C(Dim), TextAnchor.MiddleCenter);
                        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        txt.verticalOverflow = VerticalWrapMode.Truncate;
                        texts.Add(txt);
                        seg.onClick = () => choice.Index = index;
                        segments.Add(seg);
                    }
                    if (rows > 1)
                        for (int pad = end - start; pad < cols; ++pad)
                            Kit.Flex(Kit.Node("Empty", rowParent).gameObject, 20f);
                }
                int shownIndex = -2;
                _refreshers.Add(() =>
                {
                    int current = choice.Index;
                    if (current == shownIndex)
                        return;
                    shownIndex = current;
                    for (int i = 0; i < segments.Count; ++i)
                    {
                        bool on = i == current;
                        segments[i].normal = on ? Pal.C(Selected) : Color.clear;
                        segments[i].hover = segments[i].pressed = on ? Pal.C(Selected) : Pal.C(CardBg);
                        segments[i].Tint(on ? Pal.C(TextC) : Pal.C(Dim), Pal.C(TextC), texts[i]);
                    }
                });
                return line;
            }

            Clickable dd = Pill(line, "Dropdown", RowHeight, 8f, 6f, Pal.C(Sunk), Pal.C(0x1B1D21), 5f);
            Kit.Flex(dd.gameObject, RowHeight);
            Kit.Ring("Ring", dd.transform, Pal.C(SunkEdge), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            FileParam gallery = p as FileParam;
            RawImage thumb = null;
            if (gallery != null && gallery.Previews)
            {
                ((HorizontalLayoutGroup)dd.GetComponent<HorizontalLayoutGroup>()).padding.left = 3;
                thumb = Kit.Node("Thumb", dd.transform).gameObject.AddComponent<RawImage>();
                Kit.Size(thumb.gameObject, 32f, 18f);
                thumb.raycastTarget = false;
            }
            Text current_ = Kit.Text("Text", dd.transform, "", 11, Pal.C(TextC));
            Kit.Flex(current_.gameObject, RowHeight);
            Kit.Icon("Chevron", dd.transform, "down", Pal.C(Dim));
            if (thumb != null)
                dd.onClick = () => OpenGallery((RectTransform)dd.transform, gallery);
            else
                dd.onClick = () => OpenMenu((RectTransform)dd.transform, choice.Names, choice.Index, i => choice.Index = i);
            string shownName = null;
            _refreshers.Add(() =>
            {
                // A file's name is its value: asking the list for it would read the folder again, once a
                // second, for as long as the row is on screen.
                string name = gallery != null ? (gallery.Value.Length == 0 ? "None" : gallery.Value) : choice.Names[choice.Index];
                if (name == shownName)
                    return;
                shownName = name;
                current_.text = Kit.Escape(gallery != null && gallery.Value.Length > 0 ? name : Lang.T(name));
                if (thumb == null)
                    return;
                Texture2D t = Thumbnails.Load(gallery.PreviewPath(gallery.Value));
                thumb.texture = t;
                thumb.color = t != null ? Color.white : Pal.C(Rule);
                thumb.uvRect = Cover(t, 32f / 18f);
            });
            return line;
        }

        /// <summary>
        /// A slim vertical scrollbar tucked along the right edge: an 8 px transparent hit strip holding
        /// a 4 px rounded pill, auto-hidden when the content fits the viewport.
        /// </summary>
        private static Scrollbar AttachScrollbar(RectTransform host, ScrollRect scroll, float top = 6f, float bottom = 10f, float right = 2f)
        {
            Image track = Kit.Box("Scrollbar", host, Color.clear);
            track.raycastTarget = true;
            track.rectTransform.Css(float.NaN, top, right, bottom, 8f);

            RectTransform sliding = Kit.Node("Sliding Area", track.transform).Fill();
            RectTransform handle = Kit.Node("Handle", sliding).Fill();

            Image thumb = Kit.Box("Thumb", handle, Color.white, 2f);
            thumb.raycastTarget = false;
            thumb.rectTransform.Css(float.NaN, 0f, 0f, 0f, 4f);

            Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            bar.transition = Selectable.Transition.ColorTint;
            bar.colors = new ColorBlock
            {
                normalColor = Pal.C(Faint, 0.55f),
                highlightedColor = Pal.C(Dim, 0.85f),
                pressedColor = Pal.C(TextC, 0.95f),
                disabledColor = Color.clear,
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };

            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return bar;
        }

        /// <summary>A scrolling area of the given height inside a popup or list, for long lists.</summary>
        private static RectTransform ScrollArea(RectTransform parent, float height, out ScrollRect scroll, bool scrollbar = true)
        {
            RectTransform viewport = Kit.Node("Scroll", parent);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            Kit.Size(viewport.gameObject, -1f, height);

            RectTransform content = Kit.Node("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 24f;
            if (scrollbar)
            {
                content.sizeDelta = new Vector2(-10f, 0f);
                AttachScrollbar(viewport, scroll, top: 2f, bottom: 2f, right: 1f);
            }
            return content;
        }

        private readonly Dictionary<FileParam, KeyValuePair<string, float>> _galleryPositions =
            new Dictionary<FileParam, KeyValuePair<string, float>>();

        /// <summary>
        /// A picker of files by their previews: a filter field over a grid of thumbnails with names,
        /// "None" first. Thumbnails load a few per frame, so a folder of hundreds opens at once.
        /// </summary>
        private void OpenGallery(RectTransform anchor, FileParam p)
        {
            const int columns = 4;
            const float cell = 104f;
            // The picture's box takes the shape of this folder's previews (a sky's are square, a lens
            // dirt's a screen), and each preview is shown whole inside it: a box of one fixed shape
            // squeezed every picture that was not 16:9 into it.
            float boxWidth = cell - 6f;
            float boxHeight = Mathf.Round(Mathf.Clamp(boxWidth / Mathf.Max(0.1f, p.PreviewAspect), 40f, boxWidth));
            float imageHeight = boxHeight + 3f;
            RectTransform panel = OpenPopup(anchor, columns * (cell + 4f) + 28f);
            ((VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>()).spacing = 6f;
            ((VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>()).padding = new RectOffset(6, 6, 6, 6);

            InputField filter = Field(panel, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, null, "Filter " + p.Label.ToLowerInvariant() + (p.Label.EndsWith("x") ? "es" : "s"));
            Text count = Kit.Text("Count", panel, "", 10, Pal.C(Faint));
            ScrollRect scroll;
            float rowHeight = imageHeight + 20f;
            const float galleryHeight = 380f;
            RectTransform grid = ScrollArea(panel, galleryHeight, out scroll, scrollbar: true);
            GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(cell, imageHeight + 20f);
            layout.spacing = new Vector2(4f, 4f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;

            bool restoring = true;
            scroll.onValueChanged.AddListener(v =>
            {
                if (restoring == false && filter.text.Length == 0)
                    _galleryPositions[p] = new KeyValuePair<string, float>(p.Value, grid.anchoredPosition.y);
            });
            int generation = 0;
            Action fill = null;
            fill = () =>
            {
                restoring = true;
                int filled = ++generation;
                Clear(grid);
                _thumbQueue.Clear();
                string q = filter.text.Trim();
                string[] names = p.Names;
                int shown = 0, ready = 0, selected = -1;
                for (int i = 0; i < names.Length; ++i)
                {
                    string name = names[i];
                    bool none = i == 0;
                    if (none == false && q.Length > 0 && name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    shown++;
                    bool on = none ? p.Value.Length == 0 : string.Equals(name, p.Value, StringComparison.OrdinalIgnoreCase);
                    if (on)
                        selected = shown - 1;
                    Clickable item = Pill(grid, "Item", imageHeight + 20f, 0f, 0f, on ? Pal.Accent(0.25f) : Color.clear, Pal.C(Hover), 5f);
                    UnityEngine.Object.Destroy(item.GetComponent<HorizontalLayoutGroup>());
                    if (on)
                        Kit.Ring("Ring", item.transform, Pal.accent, 5f);
                    RectTransform box = Kit.Node("Box", item.transform).Css(3f, 3f, 3f, float.NaN, float.NaN, boxHeight);
                    Image backing = box.gameObject.AddComponent<Image>();
                    backing.color = Pal.C(Sunk);
                    backing.raycastTarget = false;
                    RawImage image = Kit.Node("Image", box).gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    image.color = Color.clear;
                    image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    image.rectTransform.anchoredPosition = Vector2.zero;
                    Text label = Kit.Text("Name", item.transform, Kit.Escape(name), 10, on ? Pal.C(TextC) : Pal.C(Dim), TextAnchor.MiddleCenter);
                    label.rectTransform.Css(3f, float.NaN, 3f, 2f, float.NaN, 16f);
                    label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    label.verticalOverflow = VerticalWrapMode.Truncate;
                    item.tooltip = name;
                    item.onClick = () =>
                    {
                        string value = none ? "" : name;
                        if (q.Length == 0)
                            _galleryPositions[p] = new KeyValuePair<string, float>(value, grid.anchoredPosition.y);
                        else
                            _galleryPositions.Remove(p);
                        ClosePopup();
                        p.Value = value;
                    };
                    if (none == false)
                    {
                        string preview = p.PreviewPath(name);
                        Action show = () =>
                        {
                            if (image == null)
                                return;
                            Texture2D t = Thumbnails.Load(preview);
                            image.texture = t;
                            image.color = t != null ? Color.white : Color.clear;
                            if (t != null)
                            {
                                // The whole picture, as large as the box lets it be.
                                float fit = Mathf.Min(boxWidth / t.width, boxHeight / t.height);
                                image.rectTransform.sizeDelta = new Vector2(Mathf.Round(t.width * fit), Mathf.Round(t.height * fit));
                            }
                        };
                        // Previews that exist cost next to nothing and go first; one that has to be made
                        // decodes a full picture, so those wait their turn (see Update).
                        if (Thumbnails.Ready(preview))
                            _thumbQueue.Insert(ready++, show);
                        else
                            _thumbQueue.Add(show);
                    }
                }
                count.text = (shown - 1) + " of " + (names.Length - 1);
                _afterLayout.Add(() =>
                {
                    if (grid == null || filled != generation)
                        return;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
                    float maxY = Mathf.Max(0f, grid.rect.height - galleryHeight);
                    float y = 0f;
                    KeyValuePair<string, float> saved;
                    if (q.Length == 0 && _galleryPositions.TryGetValue(p, out saved) && saved.Key == p.Value)
                        y = saved.Value;
                    if (selected >= 0)
                    {
                        float top = (selected / columns) * (rowHeight + 4f);
                        // Preserve the last position if the selection is visible; otherwise bring it into view.
                        y = Mathf.Clamp(y, Mathf.Max(0f, top + rowHeight - galleryHeight), top);
                    }
                    grid.anchoredPosition = new Vector2(grid.anchoredPosition.x, Mathf.Clamp(y, 0f, maxY));
                    restoring = false;
                });
            };
            filter.onValueChanged.AddListener(s => fill());
            fill();
            PlacePopup();
            filter.ActivateInputField();
        }

        // The object lists: folders the user has closed (list id + "/" + folder), where each list is
        // scrolled to, and the selection each was last drawn with.
        private readonly HashSet<string> _collapsedFolders = new HashSet<string>();
        private readonly Dictionary<string, float> _listScroll = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _listSelection = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _lastExpandedFor = new Dictionary<string, int>();
        /// <summary>Run once after the next layout pass: a scroll position means nothing before the content has a size.</summary>
        private readonly List<Action> _afterLayout = new List<Action>();

        private static T Or<T>(Dictionary<string, T> values, string key, T fallback)
        {
            T value;
            return values.TryGetValue(key, out value) ? value : fallback;
        }

        // Thumbnails waiting to be loaded, a few milliseconds' worth per frame.
        private readonly List<Action> _thumbQueue = new List<Action>();
        private readonly System.Diagnostics.Stopwatch _thumbClock = new System.Diagnostics.Stopwatch();

        /// <summary>The part of a picture that fills a box of the given shape without squeezing it: centred, the overflow cut off.</summary>
        private static Rect Cover(Texture texture, float boxAspect)
        {
            if (texture == null || texture.height == 0)
                return new Rect(0f, 0f, 1f, 1f);
            float aspect = texture.width / (float)texture.height;
            if (aspect > boxAspect)
            {
                float w = boxAspect / aspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            float h = aspect / boxAspect;
            return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        /// <summary>A set of layers: a box with a summary that opens the layers, each with a tick.</summary>
        private RectTransform MaskRow(RectTransform parent, MaskParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);
            Clickable dd = Pill(line, "Dropdown", RowHeight, 8f, 6f, Pal.C(Sunk), Pal.C(0x1B1D21), 5f);
            Kit.Flex(dd.gameObject, RowHeight);
            Kit.Ring("Ring", dd.transform, Pal.C(SunkEdge), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Text summary = Kit.Text("Text", dd.transform, "", 11, Pal.C(TextC));
            Kit.Flex(summary.gameObject, RowHeight);
            Kit.Icon("Chevron", dd.transform, "down", Pal.C(Dim));
            dd.onClick = () => OpenMask((RectTransform)dd.transform, p);
            _refreshers.Add(() => summary.text = Lang.T(p.Summary));
            return line;
        }

        private void OpenMask(RectTransform anchor, MaskParam p)
        {
            RectTransform menu = OpenPopup(anchor, anchor.rect.width);
            var layers = new List<KeyValuePair<int, string>>(MaskParam.Layers());
            RectTransform all = Line(menu);
            Button(all, "Everything", () => p.Value = -1, null);
            Button(all, "Nothing", () => p.Value = 0, null);
            RectTransform items = menu;
            if (layers.Count > 14)
            {
                ScrollRect scroll;
                items = ScrollArea(menu, 14 * 23f, out scroll);
                Kit.Col(items.gameObject, 1f);
            }
            foreach (KeyValuePair<int, string> layer in layers)
            {
                int bit = 1 << layer.Key;
                Clickable item = Pill(items, "Item", 22f, 8f, 6f, Color.clear, Pal.C(Hover), 4f);
                Image box = Kit.Box("Tick", item.transform, Pal.C(0x15171B), 3f);
                Kit.Size(box.gameObject, 13f, 13f);
                IconView check = Kit.Icon("Check", box.transform, "check", Pal.onAccent, 0.9f);
                ((RectTransform)check.transform).Fill(1.5f, 1.5f, 1.5f, 1.5f);
                Text t = Kit.Text("Text", item.transform, Kit.Escape(layer.Value), 11, Pal.C(0xD5D8DD));
                Action refresh = () =>
                {
                    bool on = (p.Value & bit) != 0;
                    box.color = on ? Pal.accent : Pal.C(0x15171B);
                    check.gameObject.SetActive(on);
                };
                refresh();
                // With the popup's own, which go when it closes: among the page's they outlived the
                // popup and ran on its destroyed ticks at the next refresh, which threw and cut the
                // rest of the window's update short until the page was rebuilt.
                _popupRefreshers.Add(refresh);
                item.onClick = () =>
                {
                    p.Value ^= bit;
                    refresh();
                };
            }
            PlacePopup();
        }

        /// <summary>A line of text, typed into a field (a light's name).</summary>
        private RectTransform TextRow(RectTransform parent, TextParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);
            InputField field = Field(line, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, s => p.Value = s);
            _refreshers.Add(() =>
            {
                if (field.isFocused == false)
                    field.text = p.Value;
            });
            return line;
        }

        private RectTransform BoolRow(RectTransform parent, BoolParam p)
        {
            RectTransform line = Line(parent);
            if (p.AsCheckbox)
            {
                Checkbox(line, p.Label, () => p.Value, v => p.Value = v, p.Tooltip);
                return line;
            }
            Label(line, p);
            Kit.Spacer(line);
            Switch(line, p, p.Tooltip);
            return line;
        }

        private void BuildBoolColumns(RectTransform parent, List<BoolParam> parameters, string heading, bool ruleAbove)
        {
            Caption(parent, heading, ruleAbove);
            RectTransform grid = Kit.Node("BoolColumns", parent);
            Kit.Col(grid.gameObject, 3f);

            const float rowHeight = 22f;
            for (int i = 0; i < parameters.Count; i += 2)
            {
                RectTransform row = Kit.Node("BoolColumnRow", grid);
                Kit.Row(row.gameObject, 6f);
                Kit.Size(row.gameObject, -1f, rowHeight);

                for (int column = 0; column < 2; ++column)
                {
                    int index = i + column;
                    if (index >= parameters.Count)
                    {
                        Kit.Flex(Kit.Node("Empty", row).gameObject, rowHeight);
                        continue;
                    }

                    BoolParam p = parameters[index];
                    Clickable cell = Checkbox(row, p.Label, () => p.Value, v => p.Value = v, p.Tooltip);
                    Func<bool> shown = Visibility(p);
                    if (shown != null)
                        ShowWhen((RectTransform)cell.transform, shown);
                }
            }

            grid.gameObject.AddComponent<LayoutElement>().minHeight =
                Mathf.CeilToInt(parameters.Count / 2f) * (rowHeight + 3f) - 3f;
        }

        /// <summary>A colour as a small swatch and its red, green and blue (0 to 255); click either for the picker.</summary>
        private RectTransform ColorRow(RectTransform parent, ColorParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);
            Clickable pick = Pill(line, "Pick", RowHeight, 0f, 8f, Color.clear, Color.clear, 4f);
            Kit.Flex(pick.gameObject, RowHeight);
            Image swatch = Kit.Box("Swatch", pick.transform, p.Value, 4f);
            Kit.Size(swatch.gameObject, 34f, 20f);
            Kit.Ring("Ring", swatch.transform, new Color(1f, 1f, 1f, 0.15f), 4f);
            Text rgb = Kit.Text("Rgb", pick.transform, "", 11, Pal.C(Dim));
            pick.Tint(Pal.C(Dim), Pal.C(TextC), rgb);
            pick.onClick = () => OpenPicker((RectTransform)swatch.transform, p);
            _refreshers.Add(() =>
            {
                swatch.color = p.Value;
                Color32 c = p.Value;
                rgb.text = p.EditAlpha ? c.r + ", " + c.g + ", " + c.b + ", " + c.a
                                   : c.r + ", " + c.g + ", " + c.b;
            });
            return line;
        }

        private RectTransform CurveRow(RectTransform parent, CurveParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);
            Clickable edit = Pill(line, "EditCurve", RowHeight, 8f, 4f, Pal.C(Sunk), Pal.C(Hover), 4f);
            Kit.Flex(edit.gameObject, RowHeight);
            Text state = Kit.Text("State", edit.transform, "", 11, Pal.C(Dim));
            edit.onClick = () => OpenCurveEditor((RectTransform)edit.transform, p);
            edit.tooltip = "Edit the curve; right-click a point to remove it.";
            _refreshers.Add(() => state.text = p.IsDefault ? "Edit curve" : "Edited · " + p.Count + " points");
            return line;
        }

        private void BuildInlineWheels(RectTransform parent, Param first, ColorParam[] colors, FloatParam[] levels, bool ruleAbove)
        {
            Func<bool> shown = Visibility(first);
            if (string.IsNullOrEmpty(first.Heading) == false)
                Caption(parent, first.Heading, ruleAbove, shown);
            RectTransform row = Kit.Node("BalanceWheels", parent);
            Kit.Row(row.gameObject, 8f);
            Kit.Size(row.gameObject, -1f, 250f);
            for (int i = 0; i < 3; ++i)
            {
                ColorParam color = colors[i];
                FloatParam level = levels[i];
                Image card = Kit.Box(color.Label + "Wheel", row, Pal.C(CardOff), 6f);
                Kit.Col(card.gameObject, 4f, new RectOffset(9, 9, 8, 8));
                Kit.Flex(card.gameObject, 250f);
                Kit.Ring("Edge", card.transform, Pal.C(Rule), 6f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                RectTransform heading = Kit.Node("WheelHeading", card.transform);
                Kit.Row(heading.gameObject, 0f);
                Kit.Size(heading.gameObject, -1f, 18f);
                Kit.Text("Name", heading, color.Label, 11, Pal.C(TextC), TextAnchor.MiddleLeft, true);
                Kit.Spacer(heading);
                TimelineButton(heading, () => color);
                string range = i == 0 ? colors[0].Key.EndsWith("Lift") ? "Shadows" : "Dark range" :
                    i == 1 ? "Midtones" : "Highlights";
                Kit.Text("Range", heading, range, 9, Pal.C(Faint), TextAnchor.MiddleRight);
                ColorPicker wheel = ColorPicker.BuildInline(card.rectTransform, color, 122f);
                wheel.onChanged = () => _dirty = true;

                RectTransform levelHead = Kit.Node("LevelHeading", card.transform);
                Kit.Row(levelHead.gameObject, 4f);
                Kit.Size(levelHead.gameObject, -1f, 22f);
                Kit.Text("Level", levelHead, level.Label, 10, Pal.C(Dim));
                TimelineButton(levelHead, () => level);
                Kit.Spacer(levelHead);
                InputField number = Field(levelHead, 46f, TextAnchor.MiddleRight, InputField.ContentType.DecimalNumber, s =>
                {
                    float value;
                    if (float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                        level.Value = value;
                    _dirty = true;
                });
                Image slider = Kit.Box("Track", card.transform, Color.clear);
                slider.raycastTarget = true;
                Kit.Size(slider.gameObject, -1f, 24f);
                RectTransform trackRect = slider.rectTransform;
                PaintArea track = Kit.Node("Paint", trackRect).Fill().gameObject.AddComponent<PaintArea>();
                track.draw = a => DrawSlider(a, Mathf.InverseLerp(level.Min, level.Max, level.Value),
                    level.Min < 0f ? Mathf.InverseLerp(level.Min, level.Max, 0f) : 0f,
                    Mathf.InverseLerp(level.Min, level.Max, level.Default), false, false, 1f, null, 1.35f);
                Func<PointerEventData, float> at = e =>
                {
                    Vector2 local;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(trackRect, e.position, e.pressEventCamera, out local);
                    float inset = KnobInset * 1.35f;
                    return Mathf.Clamp01((local.x - trackRect.rect.xMin - inset) /
                        Mathf.Max(1f, trackRect.rect.width - inset * 2f));
                };
                Action<PointerEventData> change = e =>
                {
                    level.Value = Snap(Mathf.Lerp(level.Min, level.Max, at(e)), level.Format);
                    track.Redraw();
                    _dirty = true;
                };
                slider.gameObject.AddComponent<PointerDownHandler>().onPointerDown = change;
                slider.gameObject.AddComponent<DragHandler>().onDrag = change;

                RectTransform colorLine = Line(card.rectTransform);
                Clickable pick = Pill(colorLine, "RgbPicker", 20f, 3f, 4f, Color.clear, Pal.C(Hover), 4f);
                Kit.Flex(pick.gameObject, 20f);
                Image swatch = Kit.Box("Swatch", pick.transform, color.Value, 3f);
                Kit.Size(swatch.gameObject, 21f, 16f);
                Text rgb = Kit.Text("Rgb", pick.transform, "", 10, Pal.C(Dim));
                pick.onClick = () => OpenPicker((RectTransform)swatch.transform, color);
                pick.tooltip = "Enter exact RGB values.";
                IconButton(colorLine, "undo", "Reset this wheel and its level", () =>
                {
                    color.Reset();
                    level.Reset();
                    _dirty = true;
                });
                Color lastColor = new Color(-1f, -1f, -1f);
                float lastLevel = float.NaN;
                _refreshers.Add(() =>
                {
                    if (color.Value != lastColor)
                    {
                        lastColor = color.Value;
                        wheel.Sync();
                        swatch.color = color.Value;
                        Color32 c = color.Value;
                        rgb.text = c.r + ", " + c.g + ", " + c.b;
                    }
                    if (level.Value != lastLevel)
                    {
                        lastLevel = level.Value;
                        track.Redraw();
                    }
                    if (number.isFocused == false)
                        number.text = level.Value.ToString(level.Format, CultureInfo.InvariantCulture);
                });
            }
            if (shown != null)
                ShowWhen(row, shown);
        }

        private void BuildInlineCurves(RectTransform parent, Param first, CurveParam[] curves, bool ruleAbove, Func<bool> yRgbAvailable)
        {
            Caption(parent, first.Heading ?? "Color curves", ruleAbove);
            Image curveCard = Kit.Box("ColorCurves", parent, Pal.C(CardOff), 6f);
            RectTransform panel = curveCard.rectTransform;
            Kit.Col(panel.gameObject, 5f, new RectOffset(8, 8, 8, 8));
            Kit.Ring("Edge", panel, Pal.C(Rule), 6f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            string[] tabs = { "YRGB", "Hue vs Hue", "Hue vs Sat", "Sat vs Sat", "Lum vs Sat" };
            int[] indexes = { 0, 4, 5, 6, 7 };
            RectTransform tabsRow = Kit.Node("CurveTabs", panel);
            Kit.Row(tabsRow.gameObject, 3f);
            Kit.Size(tabsRow.gameObject, -1f, 23f);
            RectTransform channels = Kit.Node("Channels", panel);
            Kit.Row(channels.gameObject, 3f);
            Kit.Size(channels.gameObject, -1f, 22f);
            var tabButtons = new List<Clickable>();
            var channelButtons = new List<Clickable>();
            CurveEditor editor = CurveEditor.Build(panel, curves[Mathf.Clamp(_gradingCurveTab, 0, 7)]);
            editor.onChanged = () => _dirty = true;
            RectTransform foot = Line(panel);
            Text state = Kit.Text("State", foot, "", 10, Pal.C(Dim));
            Kit.Flex(state.gameObject, RowHeight);
            TimelineButton(foot, () => curves[Mathf.Clamp(_gradingCurveTab, 0, curves.Length - 1)]);
            IconButton(foot, "undo", "Reset selected curve", () =>
            {
                curves[_gradingCurveTab].Reset();
                editor.Sync();
                _dirty = true;
            });
            int selectedTab = -1;
            string shownCurve = null;
            Action refresh = () =>
            {
                bool yrgb = yRgbAvailable();
                if (!yrgb && _gradingCurveTab < 4)
                {
                    _gradingCurveTab = 4;
                    editor.SetParam(curves[4]);
                }
                if (tabButtons.Count > 0 && tabButtons[0].gameObject.activeSelf != yrgb)
                    tabButtons[0].gameObject.SetActive(yrgb);
                if (selectedTab != _gradingCurveTab)
                {
                    selectedTab = _gradingCurveTab;
                    int tab = _gradingCurveTab < 4 ? 0 : _gradingCurveTab - 3;
                    for (int i = 0; i < tabButtons.Count; ++i)
                    {
                        bool active = i == tab;
                        tabButtons[i].normal = active ? Pal.C(Selected) : Pal.C(Sunk);
                        tabButtons[i].Refresh();
                    }
                    for (int i = 0; i < channelButtons.Count; ++i)
                    {
                        bool active = i == _gradingCurveTab;
                        channelButtons[i].normal = active ? Pal.C(Selected) : Pal.C(Sunk);
                        channelButtons[i].Refresh();
                    }
                    channels.gameObject.SetActive(yrgb && _gradingCurveTab < 4);
                    shownCurve = null;
                }
                string current = curves[_gradingCurveTab].Write();
                if (current != shownCurve)
                {
                    shownCurve = current;
                    editor.Sync();
                    state.text = curves[_gradingCurveTab].IsDefault ? "Default · no custom curve" :
                        "Edited · " + curves[_gradingCurveTab].Count + " points";
                }
            };
            for (int i = 0; i < tabs.Length; ++i)
            {
                int index = indexes[i];
                Clickable button = Pill(tabsRow, "Tab", 23f, 2f, 0f, Pal.C(Sunk), Pal.C(Hover), 4f);
                Kit.Flex(button.gameObject, 23f);
                button.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Kit.Text("Text", button.transform, tabs[i], 10, Pal.C(TextC), TextAnchor.MiddleCenter);
                button.onClick = () => { _gradingCurveTab = index; editor.SetParam(curves[index]); refresh(); };
                tabButtons.Add(button);
            }
            for (int i = 0; i < 4; ++i)
            {
                int index = i;
                Clickable button = Pill(channels, "Channel", 22f, 2f, 0f, Pal.C(Sunk), Pal.C(Hover), 4f);
                Kit.Flex(button.gameObject, 22f);
                button.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Kit.Text("Text", button.transform, curves[i].Label, 10, Pal.C(TextC), TextAnchor.MiddleCenter);
                button.onClick = () => { _gradingCurveTab = index; editor.SetParam(curves[index]); refresh(); };
                channelButtons.Add(button);
            }
            _refreshers.Add(refresh);
            editor.Sync();
            refresh();
        }

        /// <summary>Two or three numbers side by side, each typed in its own box.</summary>
        private RectTransform VectorRow(RectTransform parent, VectorParam p)
        {
            RectTransform line = Line(parent);
            Label(line, p);
            RectTransform boxes = Kit.Node("Boxes", line);
            Kit.Row(boxes.gameObject, 4f);
            Kit.Flex(boxes.gameObject, RowHeight);
            for (int i = 0; i < p.Size; ++i)
            {
                int axis = i;
                InputField field = Field(boxes, -1f, TextAnchor.MiddleRight, InputField.ContentType.Standard, s =>
                {
                    float v;
                    if (float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                        p[axis] = v;
                    _dirty = true;
                });
                Text name = Kit.Text("Axis", field.transform, "XYZ".Substring(i, 1), 10, Pal.C(Faint));
                ((RectTransform)name.transform).Fill(6f, 0f, 0f, 0f);
                _refreshers.Add(() =>
                {
                    if (field.isFocused == false)
                        field.text = p[axis].ToString("0.###", CultureInfo.InvariantCulture);
                });
            }
            return line;
        }

        /// <summary>A quiet capital caption that starts a group of rows, under a rule unless it comes first.</summary>
        private void Caption(RectTransform parent, string text, bool rule, Func<bool> shownWhen = null)
        {
            RectTransform cap = Kit.Node("Cap", parent);
            Kit.Size(cap.gameObject, -1f, rule ? 36f : 26f);
            if (rule)
                Kit.Box("Rule", cap, Pal.C(Rule)).rectTransform.Css(0f, 6f, 0f, float.NaN, float.NaN, 1f);
            // Translated before it is put in capitals: the table is keyed by the heading as written.
            Text t = Kit.Text("Text", cap, Lang.T(text).ToUpperInvariant(), 13, Pal.C(Dim), TextAnchor.MiddleLeft, false);
            t.rectTransform.Css(0f, float.NaN, 0f, 5f, float.NaN, 16f);
            if (shownWhen != null)
                ShowWhen(cap, shownWhen);
        }

        private static void Note(RectTransform parent, string text)
        {
            Text note = Kit.Paragraph("Note", parent, text, 11, Pal.C(Dim));
            note.lineSpacing = 1.2f;
        }
        #endregion

        #region Search
        private void BuildSearchPage()
        {
            string q = (_search ?? "").Trim();
            if (q.Length < 2)
            {
                Note(_page, "Type two letters or more. Every tab is searched; click a heading to go there.");
                return;
            }
            int hits = 0;
            foreach (Module m in _plugin.Modules)
            {
                // By the name as shown as well as the English one, so either finds it.
                bool all = m.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || Lang.T(m.Name).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                Func<Param, bool> match = p => (all || p.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                                    || Lang.T(p.Label).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                                               && (p.ShownWhen == null || p.ShownWhen());
                if (m.Params.Any(match) == false)
                    continue;
                hits++;

                Module module = m;
                string where = Tabs.Name(m.Tab) + (_layout.SubOf(m) != null ? "  ›  " + _layout.SubOf(m) : "");
                Clickable link = Pill(_page, "Where", 16f, 2f, 0f, Color.clear, Color.clear, 0f);
                Text text = Kit.Text("Text", link.transform, where, 10, Pal.C(Faint));
                link.Tint(Pal.C(Faint), Pal.C(TextC), text);
                link.tooltip = string.Format(Lang.T("Go to {0}"), Lang.T(module.Name));
                link.onClick = () =>
                {
                    _search = null;
                    _searchField.text = "";
                    if (_layout.SubOf(module) != null)
                        _sub[module.Tab] = _layout.SubOf(module);
                    _folded[module.Id] = false;
                    ShowTab(Tabs.Name(module.Tab));
                };
                BuildCard(m, match);
            }
            if (hits == 0)
                Note(_page, "Nothing matches.");
        }
        #endregion

        #region Presets
        private void BuildPresetsPage()
        {
            PresetStore store = _plugin.Presets;

            RectTransform saveCard = Card(_page, false);
            CardTitle(saveCard, "Save current look");
            RectTransform saveBody = CardBody(saveCard);
            RectTransform saveLine = Line(saveBody);
            InputField name = Field(saveLine, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, null, "Preset name");
            if (_lastPreset != null)
                name.text = _lastPreset;
            string shownPreset = _lastPreset;
            _refreshers.Add(() =>
            {
                if (shownPreset == _lastPreset)
                    return;
                shownPreset = _lastPreset;
                name.text = _lastPreset ?? "";
            });
            Clickable save = Button(saveLine, "Save", () =>
            {
                string n = PresetStore.Clean(name.text);
                if (n.Length == 0)
                    return;
                Write(() => store.Save(n, _plugin.WritePreset()));
                _lastPreset = n;
                ShowTab(PresetsTab);
            }, "Save the current look under this name. An existing preset of that name is replaced.");
            Kit.Size(save.gameObject, 64f, RowHeight);

            float avail = Width - RailWidth - 44f;

            RectTransform filtersCard = Card(_page, false);
            CardTitle(filtersCard, "Preset filters");
            RectTransform filtersBody = CardBody(filtersCard);
            ((VerticalLayoutGroup)filtersBody.GetComponent<VerticalLayoutGroup>()).spacing = 3f;
            ((VerticalLayoutGroup)filtersBody.GetComponent<VerticalLayoutGroup>()).padding = new RectOffset(8, 8, 0, 8);
            Note(filtersBody, "What loading a preset loads. Unticked keeps the current value (sky, GI, shadows\u2026) instead of the preset's.");
            int filterCols = Mathf.Max(2, Mathf.FloorToInt(avail / 112f));
            var filters = GraphicsPresets.Filters;
            for (int i = 0; i < filters.Length; i += filterCols)
            {
                RectTransform row = Kit.Node("FilterRow", filtersBody);
                Kit.Row(row.gameObject, 4f);
                Kit.Size(row.gameObject, -1f, 22f);
                int end = Mathf.Min(filters.Length, i + filterCols);
                for (int j = i; j < end; ++j)
                {
                    var f = filters[j];
                    ConfigEntry<bool> entry = _plugin.PresetFilters[f.Key];
                    string shortName = f.Key.Substring("Load Preset ".Length);
                    Checkbox(row, shortName, () => entry.Value, v => entry.Value = v,
                        "Load preset \"" + shortName + "\": tick to load it, untick to keep the current.");
                }
                for (int pad = end - i; pad < filterCols; ++pad)
                    Kit.Flex(Kit.Node("Empty", row).gameObject, 22f);
            }

            RectTransform listCard = Card(_page, false);
            CardTitle(listCard, "Presets");
            RectTransform listBody = CardBody(listCard);
            ((VerticalLayoutGroup)listBody.GetComponent<VerticalLayoutGroup>()).spacing = 4f;
            ((VerticalLayoutGroup)listBody.GetComponent<VerticalLayoutGroup>()).padding = new RectOffset(6, 6, 0, 8);
            List<string> presets = new List<string>();
            Write(() => presets = store.List());
            if (presets.Count > 0)
            {
                InputField find = Field(listBody, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, s => { _presetFilter = s; ShowTab(PresetsTab); }, "Filter presets\u2026");
                find.text = _presetFilter ?? "";
            }
            else
                Note(listBody, "No presets yet. Save the current look above.");
            // Adaptive button grid: column count follows the window width, and long libraries scroll
            // inside the card rather than pushing Defaults far down the page.
            int columns = Mathf.Max(1, Mathf.FloorToInt(avail / 155f));
            PresetList(listBody, "presets", presets, (_presetFilter ?? "").Trim(), columns);
            _presetFolderShownFor = _lastPreset;

            RectTransform defCard = Card(_page, false);
            CardTitle(defCard, "Defaults");
            RectTransform defBody = CardBody(defCard);
            ((VerticalLayoutGroup)defBody.GetComponent<VerticalLayoutGroup>()).spacing = 6f;
            string currentMode = Plugin.CurrentDefaultType();
            Note(defBody, string.IsNullOrEmpty(_plugin.DefaultPreset.Value)
                ? "Each mode loads its own .default file at startup and for scenes without a look of their own. Tick a preset above to override it."
                : "\"" + _plugin.DefaultPreset.Value + "\" is ticked above and overrides the mode default until unticked or saved here.");
            foreach (var mode in Plugin.DefaultModes)
            {
                string modeKey = mode.Key, modeLabel = mode.Label;
                bool active = modeKey == currentMode;
                RectTransform row = Line(defBody);
                Text lab = Kit.Text("Mode", row, modeLabel, 11, active ? Pal.accent : Pal.C(Dim), TextAnchor.MiddleLeft, active);
                Kit.Size(lab.gameObject, 88f, RowHeight);
                Button(row, "Load Default", () => Write(() =>
                {
                    _plugin.LoadModeDefault(modeKey);
                    _lastPreset = null;
                    _dirty = true;
                }), "Load " + modeLabel + " default (" + modeKey + ".default).");
                Button(row, "Save as Default", () => Write(() =>
                {
                    _plugin.SaveModeDefault(modeKey);
                    ShowTab(PresetsTab);
                }), "Save the current look as " + modeLabel + " default (" + modeKey + ".default).");
                Button(row, "Factory Reset", () => Write(() =>
                {
                    _plugin.RestoreModeDefault(modeKey);
                    _lastPreset = null;
                    _dirty = true;
                    ShowTab(PresetsTab);
                }), "Restore " + modeLabel + " default to factory defaults and load it.");
            }

            RectTransform mapCard = Card(_page, false);
            CardTitle(mapCard, "Map lights");
            RectTransform mapBody = CardBody(mapCard);
            ((VerticalLayoutGroup)mapBody.GetComponent<VerticalLayoutGroup>()).spacing = 8f;
            Note(mapBody, "Save and reload the map's own lights and reflection probes, apart from the look. "
                + "This scene: " + MapLightPreset.SceneName
                + (MapLightPreset.MapName != null ? " (" + MapLightPreset.MapName + ")" : "") + ".");
            RectTransform mapTools = Line(mapBody);
            Button(mapTools, "Save", () => Write(() => MapLightPreset.Save(false)),
                "Save the map's lights to " + MapLightPreset.Folder + ".");
            Button(mapTools, "Load", () => Write(() => MapLightPreset.Load(false)),
                "Load the map's saved lights.");
            Button(mapTools, "Reset", () => Write(() => MapLightPreset.Reset()),
                "Back to the map's own lights, as first loaded (-original).");
        }

        private void LoadPreset(string preset)
        {
            // The filters apply to this plugin's own presets too, not only Graphics': whatever is
            // unticked is kept from the current look.
            Write(() =>
            {
                _plugin.LoadLook(preset);
                _lastPreset = preset;
                _dirty = true;
            });
        }

        /// <summary>One of Graphics' preset files: a click loads it, as Graphics did.</summary>
        /// <summary>The folders of the preset lists that are open; a folder starts shut, so a long library is a short list.</summary>
        private readonly HashSet<string> _openPresetFolders = new HashSet<string>();

        /// <summary>The preset whose folder was last opened for it, so a folder shut by hand stays shut.</summary>
        private string _presetFolderShownFor;

        /// <summary>Saved scroll offset inside the Presets card when it scrolls independently.</summary>
        private float _presetListScrollY;

        /// <summary>
        /// A multi-column button grid of presets grouped by folder: top-level presets first, then a
        /// collapsible header for each subfolder with its presets in a grid underneath. A filter shows
        /// every match regardless of folder state, and the folder of the active preset opens once.
        /// </summary>
        private void PresetList(RectTransform body, string listId, List<string> names, string filter, int columns)
        {
            var folders = new List<string>();
            var inside = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                if (filter.Length > 0 && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                int cut = Mathf.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
                string folder = cut > 0 ? name.Substring(0, cut) : "";
                List<string> list;
                if (inside.TryGetValue(folder, out list) == false)
                {
                    inside[folder] = list = new List<string>();
                    if (folder.Length > 0)
                        folders.Add(folder);
                }
                list.Add(name);
            }

            // Decide open folders up front so we can size the optional inner scroll viewport accurately.
            var openFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                string key = listId + "/" + folder;
                List<string> list = inside[folder];
                if (_lastPreset != null && _presetFolderShownFor != _lastPreset
                    && list.Any(n => string.Equals(n, _lastPreset, StringComparison.OrdinalIgnoreCase)))
                    _openPresetFolders.Add(key);
                if (filter.Length > 0 || _openPresetFolders.Contains(key))
                    openFolders.Add(folder);
            }

            const float tileHeight = 26f, rowGap = 4f, folderHeight = 24f, maxScrollHeight = 300f;
            float estimated = 0f;
            List<string> top;
            if (inside.TryGetValue("", out top) && top.Count > 0)
                estimated += Mathf.CeilToInt(top.Count / (float)columns) * (tileHeight + rowGap);
            foreach (string folder in folders)
            {
                estimated += folderHeight + rowGap;
                if (openFolders.Contains(folder))
                    estimated += Mathf.CeilToInt(inside[folder].Count / (float)columns) * (tileHeight + rowGap);
            }

            RectTransform container = body;
            if (estimated > maxScrollHeight)
            {
                ScrollRect listScroll;
                container = ScrollArea(body, maxScrollHeight, out listScroll);
                Kit.Col(container.gameObject, rowGap);
                bool restoring = true;
                listScroll.onValueChanged.AddListener(_ =>
                {
                    if (restoring == false)
                        _presetListScrollY = container.anchoredPosition.y;
                });
                _afterLayout.Add(() =>
                {
                    if (container == null)
                        return;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(container);
                    float maxY = Mathf.Max(0f, container.rect.height - maxScrollHeight);
                    container.anchoredPosition = new Vector2(container.anchoredPosition.x, Mathf.Clamp(_presetListScrollY, 0f, maxY));
                    restoring = false;
                });
            }

            if (top != null && top.Count > 0)
                PresetGrid(container, top, 0, columns, tileHeight, rowGap);

            foreach (string f in folders)
            {
                string folder = f, key = listId + "/" + folder;
                List<string> list = inside[folder];
                bool open = openFolders.Contains(folder);
                Clickable header = Pill(container, "Folder", folderHeight, 4f, 4f, Color.clear, Pal.C(Hover), 4f);
                Kit.Icon("Chevron", header.transform, open ? "down" : "right", Pal.C(Dim));
                Text title = Kit.Text("Name", header.transform, Kit.Escape(folder.Replace('\\', '/')), 11, Pal.C(Dim), TextAnchor.MiddleLeft, true);
                Kit.Flex(title.gameObject, folderHeight);
                Kit.Text("Count", header.transform, list.Count.ToString(CultureInfo.InvariantCulture), 10, Pal.C(Faint), TextAnchor.MiddleRight);
                header.tooltip = open ? "Hide the presets in this folder" : "Show the presets in this folder";
                header.onClick = () =>
                {
                    if (_openPresetFolders.Remove(key) == false)
                        _openPresetFolders.Add(key);
                    ShowTab(PresetsTab);
                };
                if (open)
                    PresetGrid(container, list, folder.Length + 1, columns, tileHeight, rowGap);
            }
        }

        private void PresetGrid(RectTransform parent, List<string> items, int prefixLength, int columns, float tileHeight, float gap)
        {
            for (int i = 0; i < items.Count; i += columns)
            {
                RectTransform row = Kit.Node("PresetRow", parent);
                Kit.Row(row.gameObject, gap);
                Kit.Size(row.gameObject, -1f, tileHeight);
                int end = Mathf.Min(items.Count, i + columns);
                for (int j = i; j < end; ++j)
                {
                    string preset = items[j];
                    string label = prefixLength > 0 && preset.Length > prefixLength ? preset.Substring(prefixLength) : preset;
                    PresetTile(row, preset, label, tileHeight);
                }
                for (int pad = end - i; pad < columns; ++pad)
                    Kit.Flex(Kit.Node("Empty", row).gameObject, tileHeight);
            }
        }

        /// <summary>A preset button tile: click to load, tick to make default, cross twice to delete.</summary>
        private void PresetTile(RectTransform parent, string preset, string shown, float height)
        {
            PresetStore store = _plugin.Presets;
            bool current = string.Equals(_lastPreset, preset, StringComparison.OrdinalIgnoreCase);
            Color idleBg = Pal.C(0x31343B), idleHover = Pal.C(0x3E424B);
            Color activeBg = Pal.Accent(0.24f), activeHover = Pal.Accent(0.32f);
            Clickable tile = Pill(parent, "Preset", height, 7f, 2f, current ? activeBg : idleBg, current ? activeHover : idleHover, 5f);
            Kit.Flex(tile.gameObject, height);
            Image ring = Kit.Ring("Ring", tile.transform, Pal.accent, 5f);
            ring.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            ring.gameObject.SetActive(current);

            Text label = Kit.Text("Name", tile.transform, Kit.Escape(shown ?? preset), 11, current ? Pal.C(TextC) : Pal.C(0xD5D8DD), TextAnchor.MiddleLeft, current);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Kit.Flex(label.gameObject, 16f);
            tile.tooltip = string.Format(Lang.T("Load {0}"), preset);
            tile.onClick = () => LoadPreset(preset);
            _refreshers.Add(() =>
            {
                bool selected = string.Equals(_lastPreset, preset, StringComparison.OrdinalIgnoreCase);
                if (selected == current)
                    return;
                current = selected;
                tile.normal = selected ? activeBg : idleBg;
                tile.hover = tile.pressed = selected ? activeHover : idleHover;
                ring.gameObject.SetActive(selected);
                label.color = selected ? Pal.C(TextC) : Pal.C(0xD5D8DD);
                label.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
                tile.Refresh();
            });

            bool isDefault = string.Equals(_plugin.DefaultPreset.Value, preset, StringComparison.OrdinalIgnoreCase);
            Clickable tick = SmallIconButton((RectTransform)tile.transform, "check",
                isDefault ? "The default. Click to go back to the built-in values." : "Make this the default",
                () =>
                {
                    _plugin.DefaultPreset.Value = isDefault ? "" : preset;
                    ShowTab(PresetsTab);
                });
            if (isDefault)
            {
                tick.GetComponentInChildren<IconView>().Set("check", Pal.accent);
                tick.tintNormal = Pal.accent;
            }

            float armedAt = -10f;
            Clickable delete = SmallIconButton((RectTransform)tile.transform, "close", "Delete", null);
            IconView cross = delete.GetComponentInChildren<IconView>();
            delete.onClick = () =>
            {
                if (Time.unscaledTime - armedAt < 3f)
                {
                    Write(() => store.Delete(preset));
                    if (isDefault)
                        _plugin.DefaultPreset.Value = "";
                    if (current)
                        _lastPreset = null;
                    ShowTab(PresetsTab);
                    return;
                }
                armedAt = Time.unscaledTime;
                cross.Set("close", Pal.playhead);
                delete.tintNormal = Pal.playhead;
                delete.tooltip = string.Format(Lang.T("Click again to delete {0}"), preset);
                Tooltip.Show(delete.tooltip);
            };
        }

        private static Clickable SmallIconButton(RectTransform parent, string icon, string tip, Action act)
        {
            Clickable b = Pill(parent, "IconBtn", 18f, 0f, 0f, Color.clear, Pal.C(Hover), 4f);
            Kit.Size(b.gameObject, 18f, 18f);
            b.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            IconView view = Kit.Icon("Icon", b.transform, icon, Pal.C(Faint), 0.78f);
            b.Tint(Pal.C(Faint), Pal.C(TextC), view);
            b.tooltip = tip;
            b.onClick = act;
            return b;
        }

        /// <summary>The head's preset list: a click loads one.</summary>
        private void OpenPresetMenu(RectTransform anchor)
        {
            List<string> presets = new List<string>();
            Write(() => presets = _plugin.Presets.List());
            if (presets.Count == 0)
            {
                ShowTab(PresetsTab);
                return;
            }
            int current = presets.FindIndex(n => string.Equals(n, _lastPreset, StringComparison.OrdinalIgnoreCase));
            OpenMenu(anchor, presets.Select(Kit.Escape).ToArray(), current, i =>
            {
                LoadPreset(presets[i]);
            }, 200f);
        }

        /// <summary>Runs a preset file operation; a locked or missing file is reported, not thrown.</summary>
        private static void Write(Action io)
        {
            try
            {
                io();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Logger.LogMessage("Preset: " + e.Message);
            }
        }
        #endregion

        #region About
        private const int AboutTitleSize = 14;
        private const int AboutTextSize = 13;
        private const int AboutCardPad = 18;

        private static bool IsLightTheme()
        {
            Color bg = Pal.C(CardBg);
            return bg.r * 0.299f + bg.g * 0.587f + bg.b * 0.114f > 0.5f;
        }

        /// <summary>Universal highlight colour for callout cards and markers, legible on both dark and light themes.</summary>
        private static Color HighlightColor()
        {
            return IsLightTheme() ? Pal.Hex(0xC68B00) : Pal.Hex(0xF2C94C);
        }

        /// <summary>Bright yellow-green highlight colour for engine upgrade callouts, legible on both dark and light themes.</summary>
        private static Color EngineHighlightColor()
        {
            return IsLightTheme() ? Pal.Hex(0x5C8F00) : Pal.Hex(0xB5F238);
        }

        private void ApplyInfoPagePadding()
        {
            VerticalLayoutGroup pageLayout = _page.GetComponent<VerticalLayoutGroup>();
            pageLayout.padding = new RectOffset(16, 16, 14, 18);
            pageLayout.spacing = 12f;
        }

        private void BuildAboutPage()
        {
            ApplyInfoPagePadding();

            RectTransform infoCard = Card(_page, false);
            AboutCardTitle(infoCard, "Graphics Lite");
            RectTransform infoBody = AboutCardBody(infoCard, 8f);
            InfoRow(infoBody, "Version", Plugin.Version);
            AboutNote(infoBody, "Post-processing plugin for AIGirl and HoneySelect2.\nFree Lite edition built on the latest HS2 Post Processing stack with essential features, core fixes, and optimizations.");
            Kit.Size(Kit.Node("Gap", infoBody).gameObject, -1f, 2f);
            RectTransform linksRow = Line(infoBody);
            Kit.Size(linksRow.gameObject, -1f, 26f);
            AboutButton(linksRow, "GitHub", () => Application.OpenURL(RepoUrl), "Open the GitHub repository in your browser.");
            AboutButton(linksRow, "Releases", () => Application.OpenURL(RepoUrl + "/releases"), "Open the Releases page in your browser.");
            AboutButton(linksRow, "Issues", () => Application.OpenURL(RepoUrl + "/issues"), "Open the Issues page in your browser.");

            RectTransform keptCard = Card(_page, false);
            AboutCardTitle(keptCard, "Features");
            RectTransform keptBody = AboutCardBody(keptCard, 6f);
            Bullet(keptBody, "New fast UI with search, themes, custom sub-tabs, and crisp scaling");
            Bullet(keptBody, "Volumetric Lights (engine 1) and Aura 2 (when its plugin is installed)");
            Bullet(keptBody, "Sky (cubemaps, ground projection, Enhanced Sky Shader)");
            Bullet(keptBody, "Deferred decals (HS2), underwater (LuxWater)");
            Bullet(keptBody, "Subsurface scattering: new HSSSS");
            Bullet(keptBody, "SEGI");
            Bullet(keptBody, "Standard Post Processing Stack V2 Effects");
            Bullet(keptBody, "Color grading (LDR, HDR, AgX)");
            Bullet(keptBody, "Anti-aliasing: FXAA, SMAA, TAA, CTAA, FSR3, MSAA");
            Bullet(keptBody, "Timeline integration (Studio): animate effect parameters, lights, and probes with keyframes");
        }

        private void BuildUpgradePage()
        {
            ApplyInfoPagePadding();

            Color highlight = HighlightColor();
            RectTransform fullCard = HighlightCard(_page, highlight);
            AboutCardTitle(fullCard, "Upgrade to Full Version", highlight);
            RectTransform fullBody = AboutCardBody(fullCard, 6f);
            Text lead = Kit.Paragraph("Lead", fullBody, "Want the full visual toolkit? Upgrade to the full version of HS2 Post Processing to unlock:", AboutTextSize, Pal.C(TextC));
            lead.lineSpacing = 1.25f;
            Bullet(fullBody, "Next-gen shadows: NGSS and contact shadows", highlight);
            Bullet(fullBody, "Atmosphere & weather: Volumetric Lights 2 with volumes, atmospheric fog, rain, raindrops, and frost", highlight);
            Bullet(fullBody, "Advanced lighting & reflections: Radiant GI, planar reflections, Stochastic SSR, and Shiny SSR", highlight);
            Bullet(fullBody, "Enhanced post-processing: Beautify bloom & sun flares, Advanced DoF, and Oklab color grading", highlight);
            Bullet(fullBody, "Extra lens & creative effects: lens distortion, chromatic distortion, sharpen, stylize, and glitch effects", highlight);
            Bullet(fullBody, "Performance tools: the Optimize tab", highlight);
            Bullet(fullBody, "Personal technical support", highlight);
            Kit.Size(Kit.Node("Gap", fullBody).gameObject, -1f, 4f);
            HighlightButton(fullBody, "Upgrade", highlight, () => OpenUpgradeWindow("Upgrade to Full Version", highlight, FullPatreonUrl, FullGumroadUrl, FullAfdianUrl));

            Color engineHighlight = EngineHighlightColor();
            RectTransform engineCard = HighlightCard(_page, engineHighlight);
            AboutCardTitle(engineCard, "Engine Upgrade", engineHighlight);
            RectTransform engineBody = AboutCardBody(engineCard, 6f);
            Text engineLead = Kit.Paragraph("Lead", engineBody, "Play Honey Select 2 on a modern Unity engine \u2014 without touching your original game.", AboutTextSize, Pal.C(TextC));
            engineLead.lineSpacing = 1.25f;
            AboutSubHeading(engineBody, "Performance");
            Bullet(engineBody, "The port unlocks DirectX 12 and other modern rendering paths, with far better CPU and GPU utilization. The difference is especially dramatic on high-end hardware: depending on the scene, powerful GPUs see anywhere from 30% up to 500% higher framerates compared to the original game. Scenes that previously bottlenecked on a single CPU core or an outdated DX11 pipeline finally scale with your hardware.", engineHighlight);
            AboutSubHeading(engineBody, "Graphics Features");
            Bullet(engineBody, "RTX Ray tracing \u2014 real-time ray-traced lighting and reflections.", engineHighlight);
            Bullet(engineBody, "DLSS / FSR upscaling \u2014 higher effective resolution and framerate with modern upscalers. No frame gen yet.", engineHighlight);
            Bullet(engineBody, "Ray Reconstruction \u2014 effectively reduces the RT noise and artifacts.", engineHighlight);
            Bullet(engineBody, "Better shader compilation, modern HDR output, and up-to-date graphics driver support.", engineHighlight);
            Kit.Size(Kit.Node("Gap", engineBody).gameObject, -1f, 4f);
            HighlightButton(engineBody, "Upgrade", engineHighlight, () => OpenUpgradeWindow("Engine Upgrade", engineHighlight, EnginePatreonUrl, EngineGumroadUrl, EngineAfdianUrl));
        }

        private void OpenUpgradeWindow(string title, Color accent, string patreonUrl, string gumroadUrl, string afdianUrl)
        {
            ClosePopup();
            const float width = 300f;

            Image backdrop = Kit.Box("Backdrop", _popups, new Color(0f, 0f, 0f, 0.45f));
            backdrop.raycastTarget = true;
            backdrop.rectTransform.Fill();
            backdrop.gameObject.AddComponent<Clickable>().onDown = e => ClosePopup();

            Image win = Kit.Box("UpgradeWindow", _popups, Pal.C(PageBg), 8f);
            win.raycastTarget = true;
            RectTransform rect = win.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, 0f);
            Kit.Col(win.gameObject, 0f);
            win.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            win.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            CanvasGroup appearing = win.gameObject.AddComponent<CanvasGroup>();
            Tween(PopupTime, win, t => appearing.alpha = t);

            RectTransform head = Kit.Node("Head", rect);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = HeadHeight;
            Image headBg = Kit.Box("Bg", head, Pal.C(Chrome));
            headBg.rectTransform.Fill();
            headBg.raycastTarget = true;
            Kit.Box("Border", head, Pal.C(0x111215)).rectTransform.Css(0f, float.NaN, 0f, 0f, float.NaN, 1f);
            RectTransform headRow = Kit.Node("Row", head).Fill(14f, 0f, 6f, 1f);
            Kit.Row(headRow.gameObject, 6f);
            Kit.Text("Title", headRow, title, AboutTextSize, accent, TextAnchor.MiddleLeft, true);
            new Spacer(headRow);
            IconButton(headRow, "close", "Close", ClosePopup);

            DragHandler drag = headBg.gameObject.AddComponent<DragHandler>();
            Vector2 start = Vector2.zero, mouse = Vector2.zero;
            drag.onBeginDrag = e =>
            {
                start = rect.anchoredPosition;
                mouse = e.position / _canvas.scaleFactor;
            };
            drag.onDrag = e =>
            {
                float scale = _canvas.scaleFactor;
                Vector2 at = start + e.position / scale - mouse;
                Vector2 area = _popups.rect.size;
                at.x = Mathf.Clamp(at.x, 40f - width, area.x - 40f);
                at.y = Mathf.Clamp(at.y, -(area.y - HeadHeight), 0f);
                rect.anchoredPosition = new Vector2(Mathf.Round(at.x * scale), Mathf.Round(at.y * scale)) / scale;
            };

            RectTransform body = Kit.Node("Body", rect);
            Kit.Col(body.gameObject, 8f, new RectOffset(16, 16, 12, 16));
            AboutNote(body, "Choose a platform to support the project and get access:");
            PlatformButton(body, "Patreon", patreonUrl);
            PlatformButton(body, "Gumroad", gumroadUrl);
            PlatformButton(body, "Afdian", afdianUrl);

            Color border = new Color(accent.r, accent.g, accent.b, 0.85f);
            Kit.Ring("Border", rect, border, 8f, 1.5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Vector2 pos = new Vector2(
                _win.anchoredPosition.x + (_win.sizeDelta.x - width) * 0.5f,
                _win.anchoredPosition.y - (_win.sizeDelta.y - rect.rect.height) * 0.5f);
            pos.x = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, _popups.rect.width - width));
            pos.y = Mathf.Clamp(pos.y, -Mathf.Max(0f, _popups.rect.height - rect.rect.height), 0f);
            rect.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
            _popupRect = rect;
        }

        private static void PlatformButton(RectTransform parent, string name, string url)
        {
            Clickable b = Pill(parent, "PlatformBtn", 32f, 12f, 8f, Pal.C(0x393C43), Pal.C(0x44474E), 5f);
            Kit.Ring("Ring", b.transform, Pal.C(CardEdge), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Text label = Kit.Text("Text", b.transform, name, AboutTextSize, Pal.C(TextC), TextAnchor.MiddleLeft, true);
            Kit.Spacer(b.transform);
            IconView icon = Kit.Icon("Icon", b.transform, "popout", Pal.C(Dim));
            b.Tint(Pal.C(Dim), Pal.C(TextC), icon);
            b.tooltip = string.IsNullOrEmpty(url) ? "Coming soon" : url;
            b.onClick = () =>
            {
                if (string.IsNullOrEmpty(url) == false)
                    Application.OpenURL(url);
            };
        }

        private static void AboutSubHeading(RectTransform parent, string title)
        {
            Kit.Size(Kit.Node("Gap", parent).gameObject, -1f, 2f);
            Text heading = Kit.Paragraph("SubHeading", parent, title, AboutTextSize, Pal.C(TextC));
            heading.fontStyle = FontStyle.Bold;
            heading.lineSpacing = 1.2f;
        }

        private static Clickable HighlightButton(RectTransform parent, string text, Color accent, Action act)
        {
            Color hover = Color.Lerp(accent, Color.white, 0.14f);
            Color pressed = Color.Lerp(accent, Color.black, 0.1f);
            Clickable b = Pill(parent, "HighlightBtn", 30f, 12f, 5f, accent, hover, 5f);
            b.pressed = pressed;
            b.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            float lum = accent.r * 0.299f + accent.g * 0.587f + accent.b * 0.114f;
            Color onHighlight = lum > 0.53f ? Pal.Hex(0x1B1D21) : Color.white;
            Kit.Text("Text", b.transform, text, AboutTextSize, onHighlight, TextAnchor.MiddleCenter, true);
            b.onClick = act;
            return b;
        }

        private static RectTransform HighlightCard(RectTransform parent, Color accent)
        {
            Color baseBg = Surface(CardBg);
            Color bg = Color.Lerp(baseBg, new Color(accent.r, accent.g, accent.b, baseBg.a), 0.06f);
            Image card = Kit.Box("HighlightCard", parent, bg, 6f);
            Kit.Col(card.gameObject, 0f);
            Color border = new Color(accent.r, accent.g, accent.b, 0.8f);
            Kit.Ring("Ring", card.transform, border, 6f, 1.5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return card.rectTransform;
        }

        private static void AboutCardTitle(RectTransform card, string title, Color? color = null)
        {
            RectTransform head = Kit.Node("Head", card);
            Kit.Row(head.gameObject, 8f, AboutCardPad, AboutCardPad);
            Kit.Size(head.gameObject, -1f, 38f);
            Kit.Text("Name", head, title, AboutTitleSize, color ?? Pal.C(TextC), TextAnchor.MiddleLeft, true);
        }

        private static RectTransform AboutCardBody(RectTransform card, float spacing)
        {
            RectTransform body = Kit.Node("Body", card);
            Kit.Col(body.gameObject, spacing, new RectOffset(AboutCardPad, AboutCardPad, 4, 16));
            return body;
        }

        private static void AboutNote(RectTransform parent, string text)
        {
            Text note = Kit.Paragraph("Note", parent, text, AboutTextSize, Pal.C(Dim));
            note.lineSpacing = 1.25f;
        }

        private static void AboutButton(RectTransform parent, string text, Action act, string tip)
        {
            Clickable b = Button(parent, text, act, tip);
            Kit.Flex(b.gameObject, 26f);
            Text label = b.GetComponentInChildren<Text>();
            if (label != null)
                label.fontSize = AboutTextSize;
        }

        private static void Bullet(RectTransform parent, string text, Color? dotColor = null)
        {
            string prefix = "<color=" + Pal.Html(dotColor ?? Pal.accent) + ">\u2022</color>  ";
            Text item = Kit.Paragraph("Item", parent, prefix + Lang.T(text), AboutTextSize, Pal.C(Dim));
            item.lineSpacing = 1.25f;
        }

        private static void InfoRow(RectTransform parent, string label, string value)
        {
            RectTransform row = Line(parent);
            Text name = Kit.Text("Name", row, label, AboutTextSize, Pal.C(Dim), TextAnchor.MiddleLeft);
            Kit.Size(name.gameObject, LabelWidth, RowHeight);
            Text val = Kit.Text("Value", row, Kit.Escape(value), AboutTextSize, Pal.C(TextC), TextAnchor.MiddleLeft);
            Kit.Flex(val.gameObject, RowHeight);
        }
        #endregion

        #region Popups
        /// <summary>
        /// A popup over everything, below the given element (above it when there is no room), with a
        /// see-through backdrop that closes it on a click elsewhere.
        /// </summary>
        private RectTransform OpenPopup(RectTransform anchor, float width)
        {
            ClosePopup();
            Image backdrop = Kit.Box("Backdrop", _popups, Color.clear);
            backdrop.raycastTarget = true;
            backdrop.rectTransform.Fill();
            Clickable close = backdrop.gameObject.AddComponent<Clickable>();
            close.onDown = e => ClosePopup();

            Image panel = Kit.Box("Popup", _popups, Pal.C(Chrome), 6f);
            panel.raycastTarget = true;
            RectTransform rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            Kit.Col(panel.gameObject, 1f, new RectOffset(4, 4, 4, 4));
            ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            rect.sizeDelta = new Vector2(width, 0f);
            Kit.Ring("Border", rect, Pal.C(0x0D0E10), 6f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            CanvasGroup appearing = panel.gameObject.AddComponent<CanvasGroup>();
            Tween(PopupTime, panel, t => appearing.alpha = t);

            // Placed in the popup layer's space from the anchor's corners on screen.
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector2 bottomLeft, topLeft;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_popups, corners[0], null, out bottomLeft);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_popups, corners[1], null, out topLeft);
            Rect area = _popups.rect;
            _popupBelow = new Vector2(bottomLeft.x - area.xMin, bottomLeft.y - area.yMax - 3f);
            _popupAbove = new Vector2(topLeft.x - area.xMin, topLeft.y - area.yMax + 3f);
            _popupRect = rect;
            rect.anchoredPosition = _popupBelow;
            return rect;
        }

        private RectTransform _popupRect;
        private Vector2 _popupBelow, _popupAbove;

        /// <summary>Once the popup knows its height: flips it above its anchor and keeps it on screen.</summary>
        private void PlacePopup()
        {
            if (_popupRect == null)
                return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_popupRect);
            float h = _popupRect.rect.height, w = _popupRect.rect.width;
            Rect area = _popups.rect;
            Vector2 pos = _popupBelow;
            if (-pos.y + h > area.height)
                pos = new Vector2(_popupAbove.x, _popupAbove.y + h);
            pos.x = Mathf.Clamp(pos.x, 0f, Mathf.Max(0f, area.width - w));
            pos.y = Mathf.Clamp(pos.y, -(area.height - h), 0f);
            _popupRect.anchoredPosition = pos;
        }

        /// <summary>What a popup re-reads when a value changes, for as long as it is open.</summary>
        private readonly List<Action> _popupRefreshers = new List<Action>();

        private void ClosePopup()
        {
            _popupRefreshers.Clear();
            _popupRect = null;
            _thumbQueue.Clear();
            _contextOpen = false;
            if (_menuAlone)
            {
                _menuAlone = false;
                if (_shown == false && _canvas != null)
                    _canvas.gameObject.SetActive(false);
            }
            if (_popups == null || _popups.childCount == 0)
                return;
            Clear(_popups);
            if (_canvas != null)
                Thumbnails.Trim(_canvas.GetComponentsInChildren<RawImage>(true).Select(i => i.texture));
        }

        private void OpenMenu(RectTransform anchor, string[] names, int current, Action<int> pick, float width = -1f)
        {
            RectTransform menu = OpenPopup(anchor, width > 0f ? width : anchor.rect.width);
            if (names.Length > 16)
            {
                ScrollRect scroll;
                menu = ScrollArea(menu, 16 * 23f, out scroll);
                Kit.Col(menu.gameObject, 1f);
                // Open with the current item in view.
                float y = Mathf.Max(0, current - 7) * 23f;
                menu.anchoredPosition = new Vector2(0f, Mathf.Min(y, Mathf.Max(0f, names.Length * 23f - 16 * 23f)));
            }
            for (int i = 0; i < names.Length; ++i)
            {
                int index = i;
                Clickable item = Pill(menu, "Item", 22f, 8f, 6f, Color.clear, Pal.C(Hover), 4f);
                Text t = Kit.Text("Text", item.transform, names[i], 11, i == current ? Pal.accent : Pal.C(0xD5D8DD), TextAnchor.MiddleLeft, i == current);
                item.Tint(i == current ? Pal.accent : Pal.C(0xD5D8DD), Pal.C(TextC), t);
                item.onClick = () =>
                {
                    ClosePopup();
                    pick(index);
                };
            }
            PlacePopup();
        }

        private void OpenPicker(RectTransform anchor, ColorParam p)
        {
            RectTransform panel = OpenPopup(anchor, 216f);
            ((VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>()).spacing = 6f;
            ((VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>()).padding = new RectOffset(8, 8, 8, 8);
            ColorPicker picker = ColorPicker.Build(panel, p);
            picker.onChanged = () => _dirty = true;

            RectTransform line = Line(panel);
            Image preview = Kit.Box("Preview", line, p.Value, 4f);
            Kit.Size(preview.gameObject, 26f, 20f);
            // The channels as they are usually written, 0 to 255, each typed in its own box - with a
            // fourth for a colour whose alpha is edited. Each box is also a scrubber: dragging across
            // it to the left lowers the channel, to the right raises it (Shift for fine steps).
            // Only the one channel changes: the others, an HDR light's above 255 included, and a
            // light's hidden alpha stay exactly as they are.
            var channels = new InputField[p.EditAlpha ? 4 : 3];
            Action<int, float> setChannel = (channel, value) =>
            {
                Color c = p.Value;
                c[channel] = value / 255f;
                p.Value = c;
                picker.Sync();
                _dirty = true;
            };
            for (int i = 0; i < channels.Length; ++i)
            {
                int channel = i;
                channels[i] = Field(line, -1f, TextAnchor.MiddleCenter, InputField.ContentType.IntegerNumber, s =>
                {
                    int typed;
                    if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out typed) == false)
                        return;
                    setChannel(channel, Mathf.Clamp(typed, 0, 255));
                }, "RGBA".Substring(i, 1));

                float start = 0f, max = 255f, moved = 0f;
                Scrubber scrub = Scrubber.Over(channels[i]);
                scrub.onBegin = () =>
                {
                    start = p.Value[channel] * 255f;
                    // A channel already above 255 (HDR) may be scrubbed down and back, not cut to 255.
                    max = Mathf.Max(255f, start);
                    moved = 0f;
                };
                scrub.onScrub = (dx, fine) =>
                {
                    moved += dx * (fine ? 0.1f : 0.5f);
                    float value = Mathf.Round(Mathf.Clamp(start + moved, 0f, max));
                    setChannel(channel, value);
                    channels[channel].text = ((int)value).ToString(CultureInfo.InvariantCulture);
                };
            }
            IconButton(line, "undo", "Back to the default", () =>
            {
                p.Reset();
                picker.Sync();
                _dirty = true;
            });

            // A hex code row, RRGGBB or RRGGBBAA for a colour whose alpha is edited. RRGGBB keeps the
            // colour's alpha as it is.
            RectTransform hexLine = Line(panel);
            Kit.Text("Hash", hexLine, "#", 11, Pal.C(Dim));
            InputField hex = Field(hexLine, -1f, TextAnchor.MiddleLeft, InputField.ContentType.Standard, s =>
            {
                string code = s.Trim().TrimStart('#');
                uint packed;
                if ((code.Length != 6 && (code.Length != 8 || p.EditAlpha == false)) ||
                    uint.TryParse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out packed) == false)
                    return;
                Color32 c = p.Value;
                int shift = code.Length == 8 ? 8 : 0;
                c.r = (byte)(packed >> (16 + shift));
                c.g = (byte)(packed >> (8 + shift));
                c.b = (byte)(packed >> shift);
                if (code.Length == 8)
                    c.a = (byte)(packed & 0xFF);
                p.Value = c;
                picker.Sync();
                _dirty = true;
            }, p.EditAlpha ? "RRGGBBAA" : "RRGGBB");
            hex.characterLimit = p.EditAlpha ? 9 : 7;

            picker.onPainted = () =>
            {
                preview.color = p.Value;
                Color32 c = p.Value;
                byte[] now = { c.r, c.g, c.b, c.a };
                for (int i = 0; i < channels.Length; ++i)
                    if (channels[i].isFocused == false)
                        channels[i].text = now[i].ToString(CultureInfo.InvariantCulture);
                if (hex.isFocused == false)
                    hex.text = p.EditAlpha
                        ? string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.r, c.g, c.b, c.a)
                        : string.Format("#{0:X2}{1:X2}{2:X2}", c.r, c.g, c.b);
            };
            picker.Sync();
            PlacePopup();
        }

        private void OpenCurveEditor(RectTransform anchor, CurveParam p)
        {
            RectTransform panel = OpenPopup(anchor, 252f);
            var layout = (VerticalLayoutGroup)panel.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            Kit.Text("CurveName", panel, p.Label, 11, Pal.C(TextC));
            CurveEditor editor = CurveEditor.Build(panel, p);
            editor.onChanged = () => _dirty = true;
            RectTransform line = Line(panel);
            Text help = Kit.Text("Help", line, "Click: add   Drag: move   Right-click: delete", 10, Pal.C(Dim));
            Kit.Flex(help.gameObject, RowHeight);
            IconButton(line, "undo", "Reset curve", () => { p.Reset(); editor.Sync(); _dirty = true; });
            editor.Sync();
            PlacePopup();
        }
        #endregion

        #region Widgets
        /// <summary>A row of controls with a gap, one row high.</summary>
        private static RectTransform Line(RectTransform parent)
        {
            RectTransform line = Kit.Node("Line", parent);
            Kit.Row(line.gameObject, 8f);
            Kit.Size(line.gameObject, -1f, RowHeight);
            return line;
        }

        /// <summary>A button one row high, filling the row unless sized afterwards.</summary>
        private static Clickable Button(RectTransform parent, string text, Action act, string tip)
        {
            Clickable b = Pill(parent, "Btn", RowHeight, 10f, 5f, Pal.C(0x393C43), Pal.C(0x44474E), 5f);
            b.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Kit.Flex(b.gameObject, RowHeight);
            Kit.Text("Text", b.transform, text, 11, Pal.C(0xD5D8DD), TextAnchor.MiddleCenter);
            b.onClick = act;
            b.tooltip = tip;
            return b;
        }

        /// <summary>A 24 by 22 icon button.</summary>
        private static Clickable IconButton(RectTransform parent, string icon, string tip, Action act)
        {
            Clickable b = Pill(parent, "IconBtn", 22f, 0f, 0f, Color.clear, Pal.C(Hover), 4f);
            Kit.Size(b.gameObject, 24f, 22f);
            b.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            IconView view = Kit.Icon("Icon", b.transform, icon, Pal.C(Dim));
            b.Tint(Pal.C(Dim), Pal.C(TextC), view);
            b.tooltip = tip;
            b.onClick = act;
            return b;
        }

        private static void PaintCheckbox(Paint p, bool state, bool hovered)
        {
            float w = p.width, h = p.height;
            if (state)
            {
                p.RoundRect(0.5f, 0.5f, w - 1f, h - 1f, 3f, Pal.accent);
                Icons.DrawCentred(p, "check", w * 0.5f, h * 0.5f, Pal.onAccent, 0.9f);
            }
            else
            {
                p.RoundRect(0.5f, 0.5f, w - 1f, h - 1f, 3f, hovered ? Pal.C(Dim) : Pal.C(0x3D4047));
                p.RoundRect(1.5f, 1.5f, w - 3f, h - 3f, 2f, Pal.C(0x15171B));
            }
        }

        /// <summary>
        /// A compact vector checkbox + label pill: smooth anti-aliased rounded box and SVG checkmark
        /// drawn through PaintArea so it stays crisp at any UI scale.
        /// </summary>
        private Clickable Checkbox(RectTransform parent, string label, Func<bool> get, Action<bool> set, string tip)
        {
            bool state = get(), hovered = false;
            Clickable hit = Pill(parent, "Check", 22f, 4f, 6f, Color.clear, Pal.C(Hover), 4f);
            Kit.Flex(hit.gameObject, 22f);

            RectTransform boxNode = Kit.Node("Box", hit.transform);
            Kit.Size(boxNode.gameObject, 14f, 14f);
            PaintArea box = boxNode.gameObject.AddComponent<PaintArea>();
            box.raycastTarget = false;
            box.draw = p => PaintCheckbox(p, state, hovered);

            Text text = Kit.Text("Name", hit.transform, Kit.Escape(label), 11, state ? Pal.C(TextC) : Pal.C(Dim), TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Kit.Flex(text.gameObject, 16f);

            hit.gameObject.AddComponent<HoverHandler>().onHover = on =>
            {
                if (hovered == on)
                    return;
                hovered = on;
                text.color = on || state ? Pal.C(TextC) : Pal.C(Dim);
                box.Redraw();
            };

            Action sync = () =>
            {
                bool now = get();
                if (now == state)
                    return;
                state = now;
                text.color = hovered || state ? Pal.C(TextC) : Pal.C(Dim);
                box.Redraw();
            };
            hit.tooltip = tip;
            hit.onClick = () =>
            {
                set(get() == false);
                sync();
            };
            _refreshers.Add(sync);
            return hit;
        }

        /// <summary>An on/off switch: a 28 by 16 pill whose knob slides right and takes the accent when on.</summary>
        private void Switch(RectTransform parent, BoolParam param, string tip)
        {
            SwitchControl(parent, () => param.Value, on => param.Value = on, tip, param);
        }

        /// <summary>The switch, for any on/off state.</summary>
        private void SwitchControl(RectTransform parent, Func<bool> get, Action<bool> set, string tip, object key = null)
        {
            Clickable hit = Pill(parent, "Switch", RowHeight, 2f, 0f, Color.clear, Color.clear, 3f);
            hit.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Kit.Size(hit.gameObject, 32f, RowHeight);
            Image track = Kit.Box("Track", hit.transform, Pal.C(0x15171B), 8f);
            Kit.Size(track.gameObject, 28f, 16f);
            Image ring = Kit.Ring("Ring", track.transform, Pal.C(0x3D4047), 8f);
            Image knob = Kit.Box("Knob", track.transform, Pal.C(0x6D7077), 5f);
            RectTransform k = knob.rectTransform;
            k.anchorMin = k.anchorMax = k.pivot = new Vector2(0f, 0.5f);
            k.sizeDelta = new Vector2(10f, 10f);
            hit.tooltip = tip;
            Action refresh = null;
            // The knob slides to its new side. Many switches rebuild the page they are on (a module's
            // own does), so the switch that slides is often not the one that was clicked: what was
            // clicked is remembered by its key, and the switch built in its place carries on from there.
            float slidingUntil = 0f;
            int slideVersion = 0;
            bool? shownState = null;
            Action<bool, float> slide = (from, duration) =>
            {
                float a = from ? 15f : 3f, b = from ? 3f : 15f;
                slidingUntil = Time.unscaledTime + duration;
                int version = ++slideVersion;
                Tween(duration, knob, t =>
                {
                    if (version == slideVersion)
                        k.anchoredPosition = new Vector2(Mathf.Lerp(a, b, t), 0f);
                });
            };
            hit.onClick = () =>
            {
                bool was = get();
                if (key != null)
                    _switched[key] = new KeyValuePair<bool, float>(was, Time.unscaledTime);
                set(!was);
                refresh();
                if (get() != was)
                    slide(was, SwitchTime);
                _dirty = true;
            };
            refresh = () =>
            {
                bool on = get();
                if (shownState == on)
                    return;
                shownState = on;
                track.color = on ? Pal.accent : Pal.C(0x15171B);
                ring.gameObject.SetActive(on == false);
                knob.color = on ? Pal.onAccent : Pal.C(0x6D7077);
                if (Time.unscaledTime >= slidingUntil)
                    k.anchoredPosition = new Vector2(on ? 15f : 3f, 0f);
            };
            refresh();
            KeyValuePair<bool, float> clicked;
            if (key != null && _switched.TryGetValue(key, out clicked))
            {
                float left = SwitchTime - (Time.unscaledTime - clicked.Value);
                if (left > 0.02f && clicked.Key != get())
                    slide(clicked.Key, left);
                else if (left <= 0f)
                    _switched.Remove(key);
            }
            _refreshers.Add(refresh);
        }

        /// <summary>A sunken field with the accent outline while it is being typed into. A width below zero fills the row.</summary>
        private static InputField Field(Transform parent, float width, TextAnchor align, InputField.ContentType type, Action<string> commit, string placeholder = null)
        {
            Image box = Kit.Box("Fld", parent, Pal.C(Sunk), 4f);
            box.raycastTarget = true;
            if (width >= 0f)
                Kit.Size(box.gameObject, width, 22f);
            else
                Kit.Flex(box.gameObject, 22f);
            Kit.Ring("Edge", box.transform, Pal.C(SunkEdge), 4f);

            Text text = Kit.Text("Text", box.transform, "", 11, Pal.C(TextC), align);
            ((RectTransform)text.transform).Fill(7f, 0f, 7f, 0f);
            text.supportRichText = false;

            InputField field = box.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            if (placeholder != null)
            {
                Text hint = Kit.Text("Hint", box.transform, placeholder, 11, Pal.C(Faint), align);
                ((RectTransform)hint.transform).Fill(7f, 0f, 7f, 0f);
                field.placeholder = hint;
            }
            field.targetGraphic = box;
            field.transition = Selectable.Transition.None;
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = type;
            field.caretColor = Pal.C(TextC);
            field.selectionColor = Pal.Accent(0.35f);
            if (commit != null)
                field.onEndEdit.AddListener(s => commit(s));

            Image focus = Kit.Ring("Focus", box.transform, Pal.accent, 4f);
            focus.gameObject.SetActive(false);
            FocusRing ring = box.gameObject.AddComponent<FocusRing>();
            ring.field = field;
            ring.ring = focus.gameObject;
            return field;
        }

        private static Clickable Pill(Transform parent, string name, float height, float pad, float gap, Color normal, Color hover, float radius)
        {
            Image box = Kit.Box(name, parent, normal, radius);
            box.raycastTarget = true;
            Kit.Row(box.gameObject, gap, pad, pad);
            Kit.Size(box.gameObject, -1f, height);
            Clickable c = box.gameObject.AddComponent<Clickable>();
            c.background = box;
            c.normal = normal;
            c.hover = hover;
            c.pressed = hover;
            c.Refresh();
            return c;
        }

        private void BuildTooltip()
        {
            Image tip = Kit.Box("Tooltip", _canvas.transform, Pal.C(Chrome), 5f);
            _tip = tip.rectTransform;
            _tip.anchorMin = _tip.anchorMax = Vector2.zero;
            _tip.pivot = new Vector2(0f, 1f);
            Kit.Row(tip.gameObject, 0f).padding = new RectOffset(8, 8, 5, 6);
            ContentSizeFitter fit = tip.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _tipText = Kit.Text("Text", _tip, "", 11, Pal.C(0xD5D8DD));
            Kit.Ring("Border", _tip, Pal.C(0x0D0E10), 5f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _tipFade = tip.gameObject.AddComponent<CanvasGroup>();
            _tipFade.blocksRaycasts = false;
            _tip.gameObject.SetActive(false);
        }
        #endregion

        private static float Snap(float v, string format)
        {
            // Round to the precision the value is shown at, so a dragged knob lands on what it displays.
            int dot = format.IndexOf('.');
            return (float)Math.Round(v, dot < 0 ? 0 : format.Length - dot - 1);
        }

        private Vector2 Clamp(Vector2 pos)
        {
            Vector2 screen = new Vector2(Screen.width, Screen.height) / _canvas.scaleFactor;
            pos.x = Mathf.Clamp(pos.x, 40f - Width, screen.x - 40f);
            pos.y = Mathf.Clamp(pos.y, -(screen.y - HeadHeight), 0f);
            return pos;
        }

        /// <summary>
        /// The UI scale, grown with the screen above 1080p so the window keeps its share of it, and
        /// rounded to an eighth so that 1 interface pixel is a whole or simple fraction of screen pixels.
        /// </summary>
        private float WantedScale
        {
            get
            {
                float s = _plugin.Window.UiScale.Value * Mathf.Max(1f, Screen.height / 1080f);
                return Mathf.Max(0.5f, Mathf.Round(s * 8f) / 8f);
            }
        }

        private void ApplyScale()
        {
            _scaler.scaleFactor = WantedScale;
            // The scaler hands it on at its own next update; a window built again (a colour or the
            // opacity changed) is not shown at the wrong size in between.
            _canvas.scaleFactor = WantedScale;
        }

        private void Update()
        {
            if (_rebuildAll)
            {
                _rebuildAll = false;
                if (_canvas != null)
                    Rebuild();
            }
            StepMotion();
            if (Visible == false)
                return;
            Clickable.animate = Animated;

            // Studio and the H scenes lock and hide the cursor while the camera turns; the window
            // needs it, as Graphics' did.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_requestedTab != null)
            {
                string tab = _requestedTab;
                _requestedTab = null;
                ShowTab(tab);
            }
            if (_rebuildPage)
            {
                _rebuildPage = false;
                if (_pageShown != null && _page != null && _scroll != null)
                {
                    _pageScrollNorm[_pageShown] = _scroll.verticalNormalizedPosition;
                    _pageScrollY[_pageShown] = _page.anchoredPosition.y;
                }
                DropPages();
                _invalidModules.Clear();
                ShowTab(_tab);
            }
            else if (_invalidModules.Count > 0)
            {
                bool rebuildCurrent = _view != null && _view.Modules.Overlaps(_invalidModules);
                foreach (var pair in _pages.Where(p => p.Value.Modules.Overlaps(_invalidModules)).ToArray())
                {
                    _pages.Remove(pair.Key);
                    // ShowTab still needs the current content's position before replacing it.
                    if (pair.Value != _view && pair.Value.Root != null)
                        Destroy(pair.Value.Root.gameObject);
                }
                _invalidModules.Clear();
                if (rebuildCurrent)
                {
                    PageView old = _view;
                    ShowTab(_tab);
                    if (old.Key != null && old.Root != null)
                        Destroy(old.Root.gameObject);
                }
            }

            // Keep pixel alignment stable: toggling it after every scroll/drag changes text
            // placement and dirties the entire canvas again when the timeout expires.
            bool perfect = _plugin.Window.PixelPerfect.Value;
            if (_canvas.pixelPerfect != perfect)
                _canvas.pixelPerfect = perfect;

            // Notices and conditional rows depend on the scene and the camera as well as on values,
            // so they are re-read twice a second even when nothing was edited.
            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 0.5f;
                _dirty = true;
            }

            if (_dirty)
            {
                _dirty = false;
                foreach (Action r in _chrome)
                    r();
                foreach (Action r in _refreshers)
                    r();
                for (int i = 0; i < _popupRefreshers.Count; ++i)
                    _popupRefreshers[i]();
            }

            if (_relayout || Mathf.Approximately(_scaler.scaleFactor, WantedScale) == false)
            {
                _relayout = false;
                ApplyScale();
                // A fixed height the page scrolls inside, so the window does not grow and shrink from
                // page to page; never taller than the screen.
                float room = Screen.height / _scaler.scaleFactor - 40f;
                _win.sizeDelta = new Vector2(Width, Mathf.Clamp(_plugin.Window.Height.Value, MinHeight, Mathf.Max(MinHeight, room)));
                _win.anchoredPosition = Clamp(_win.anchoredPosition);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_page);
            }

            if (_afterLayout.Count > 0)
            {
                foreach (Action a in _afterLayout)
                    a();
                _afterLayout.Clear();
            }

            if (_search != null && Input.GetKeyDown(KeyCode.Escape))
            {
                _search = null;
                _searchField.text = "";
                ShowTab(_tab);
            }

            // Previews, for a few milliseconds a frame: one that is cached takes none of that, and one
            // that has to be made from a 4K picture takes all of it, so the count is the clock's.
            if (_thumbQueue.Count > 0)
            {
                _thumbClock.Reset();
                _thumbClock.Start();
                while (_thumbQueue.Count > 0 && _thumbClock.ElapsedMilliseconds < 2)
                {
                    Action load = _thumbQueue[0];
                    _thumbQueue.RemoveAt(0);
                    load();
                }
            }

            if (Tooltip.text != null && Time.unscaledTime - Tooltip.since > 0.45f)
            {
                string tip = Lang.T(Tooltip.text);
                if (_tip.gameObject.activeSelf == false || _tipText.text != tip)
                {
                    bool appears = _tip.gameObject.activeSelf == false;
                    _tipText.text = tip;
                    _tip.gameObject.SetActive(true);
                    // Its size is the new text's from this frame on, which is what keeps it on screen below.
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_tip);
                    if (appears)
                        Tween(PopupTime, _tip, t => _tipFade.alpha = t);
                }
                // Beside the pointer, and on the other side of it where the screen ends.
                Vector2 screen = new Vector2(Screen.width, Screen.height) / _scaler.scaleFactor;
                Vector2 at = (Vector2)Input.mousePosition / _scaler.scaleFactor + new Vector2(12f, -10f);
                Vector2 size = _tip.rect.size;
                if (at.x + size.x > screen.x - 4f)
                    at.x = Mathf.Max(4f, at.x - size.x - 24f);
                if (at.y - size.y < 4f)
                    at.y = Mathf.Min(screen.y - 4f, at.y + size.y + 20f);
                _tip.anchoredPosition = new Vector2(Mathf.Round(at.x), Mathf.Round(at.y));
                _tip.SetAsLastSibling();
            }
            else if (_tip.gameObject.activeSelf)
                _tip.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_canvas != null)
                Destroy(_canvas.gameObject);
        }
    }

    /// <summary>The accent outline a field gets while it is being typed into.</summary>
    internal class FocusRing : MonoBehaviour
    {
        public InputField field;
        public GameObject ring;

        private void Update()
        {
            bool on = field != null && field.isFocused;
            if (ring != null && ring.activeSelf != on)
                ring.SetActive(on);
        }
    }
}
