using System.Collections.Generic;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// The window's tabs, in the order Graphics has them. A tab is only shown once some module lives
    /// in it, so the list can be complete from the start.
    /// </summary>
    internal enum Tab
    {
        Environment,
        Lights,
        GlobalIllumination,
        Reflections,
        PostProcessing,
        AntiAliasing,
        SSS,
        Screenshot,
        Settings,
    }

    internal static class Tabs
    {
        public static string Name(Tab tab)
        {
            switch (tab)
            {
                case Tab.GlobalIllumination: return "Global Illumination";
                case Tab.PostProcessing: return "Post Processing";
                case Tab.AntiAliasing: return "Anti-Aliasing";
                default: return tab.ToString();
            }
        }

        /// <summary>The name shown in the rail, where Global Illumination does not fit.</summary>
        public static string Short(Tab tab)
        {
            return tab == Tab.GlobalIllumination ? "Global Illum." : Name(tab);
        }

        /// <summary>
        /// The sub-tabs of a tab, in rail order. A module names its sub-tab; one listed here that no
        /// module uses yet is simply not shown.
        /// </summary>
        public static string[] Subs(Tab tab)
        {
            switch (tab)
            {
                case Tab.Environment: return new[] { "Sky", "Ambient", "Fog", "Decals", "Water" };
                case Tab.Lights: return new[] { "Directional", "Point", "Spot", "Shadows", "Volumetrics" };
                case Tab.GlobalIllumination: return new[] { "Occlusion", "Lighting" };
                case Tab.Reflections: return new[] { "Probes", "Screen Space" };
                case Tab.PostProcessing: return new[] { "Color", "Bloom", "Depth of Field", "Lens" };
                default: return new string[0];
            }
        }
    }

    /// <summary>
    /// One feature: its params, and how it puts them into effect. A module is everything a feature
    /// needs - there is no separate manager, settings or inspector class to keep in step. The window
    /// draws it from <see cref="Params"/>, presets and scenes store it under <see cref="Id"/>, and
    /// <see cref="Apply"/> runs once per frame at most, only after something changed.
    /// </summary>
    internal abstract class Module
    {
        private readonly List<Param> _params = new List<Param>();
        private readonly List<ModuleAction> _actions = new List<ModuleAction>();

        /// <summary>Section name in presets and scenes. Never rename one that has shipped.</summary>
        public abstract string Id { get; }
        public abstract string Name { get; }
        public abstract Tab Tab { get; }

        /// <summary>The sub-tab within <see cref="Tab"/> (one of <see cref="Tabs.Subs"/>), or null for a tab without any.</summary>
        public virtual string Sub => null;

        /// <summary>
        /// A preference of the install (the window's own settings) rather than part of the look: kept
        /// in BepInEx config, left out of presets and scenes.
        /// </summary>
        public virtual bool InConfig => false;

        /// <summary>Where an <see cref="InConfig"/> module's params are in the config: Graphics' names where it had the setting.</summary>
        public virtual string ConfigSection => Name;

        public virtual string ConfigKey(Param param)
        {
            return param.Label;
        }

        /// <summary>Whether any value differs from its default; the window shows the reset button then.</summary>
        public bool IsChanged
        {
            get
            {
                foreach (Param p in AllParams())
                    if (p.IsDefault == false && p.Mirror == false)
                        return true;
                return false;
            }
        }

        /// <summary>The section's on/off switch, or null for a feature that is always on.</summary>
        public BoolParam Enabled { get; protected set; }

        /// <summary>Everything the window draws, in order. <see cref="Enabled"/> is not among them.</summary>
        public IReadOnlyList<Param> Params => _params;

        /// <summary>Set when a param changes; the host clears it after <see cref="Apply"/>.</summary>
        public bool Dirty { get; set; } = true;

        protected T Add<T>(T param) where T : Param
        {
            _params.Add(param);
            param.Changed += () => Dirty = true;
            return param;
        }

        /// <summary>Adds a row that shows another module's value (see <see cref="Param.Mirror"/>); it does not make this module apply again.</summary>
        protected T AddMirror<T>(T param) where T : Param
        {
            param.Mirror = true;
            _params.Add(param);
            return param;
        }

        protected BoolParam Switch(bool on)
        {
            Enabled = new BoolParam("Enabled", on);
            Enabled.Changed += () => Dirty = true;
            return Enabled;
        }

        /// <summary>Every param including the switch: what a preset reads and writes.</summary>
        public IEnumerable<Param> AllParams()
        {
            if (Enabled != null)
                yield return Enabled;
            foreach (Param p in _params)
                yield return p;
        }

        public void Reset()
        {
            foreach (Param p in AllParams())
                if (p.Mirror == false)
                    p.Reset();
        }

        /// <summary>Resets the module's own values, leaving the objects an object module lists as they are: what loading a look does first.</summary>
        public void ResetLook()
        {
            foreach (Param p in AllParams())
            {
                if (p.PerObject || p.Mirror)
                    continue;
                p.Reset();
                p.Stated = false;
            }
            OnLookReset();
        }

        /// <summary>A look is about to be read into this module (a preset or a scene), after its values were reset.</summary>
        protected virtual void OnLookReset() { }

        /// <summary>Puts the current values into effect on the given stack.</summary>
        public abstract void Apply(RenderContext context);

        /// <summary>Runs every frame, for the few modules that follow something live (a focus target).</summary>
        public virtual void Update(RenderContext context) { }

        /// <summary>
        /// Runs at the end of every frame, for engine globals the game and other plugins write after
        /// Update has had its turn - being the last writer is the only way to keep a scene's own value
        /// (see RenderQuality.LateUpdate).
        /// </summary>
        public virtual void LateUpdate(RenderContext context) { }

        /// <summary>
        /// A screenshot or recording is starting: raise quality for it through <paramref name="capture"/>,
        /// which puts every change back afterwards. Runs whether or not the module is on.
        /// </summary>
        public virtual void Capture(CaptureScope capture) { }

        /// <summary>The param stored under a key, for modules that do not keep a field for each.</summary>
        protected Param Find(string key)
        {
            foreach (Param p in AllParams())
                if (p.Key == key)
                    return p;
            return null;
        }

        /// <summary>A warning shown under the section's head, or null. Re-read whenever the window refreshes.</summary>
        public virtual string Notice(RenderContext context) { return null; }

        /// <summary>Buttons shown at the end of the section: things to do rather than values to keep.</summary>
        public IReadOnlyList<ModuleAction> Actions => _actions;

        protected void Action(string label, string tooltip, System.Action run, System.Func<bool> shownWhen = null)
        {
            _actions.Add(new ModuleAction { Label = label, Tooltip = tooltip, Run = run, ShownWhen = shownWhen });
        }
    }

    internal sealed class ModuleAction
    {
        public string Label;
        public string Tooltip;
        public System.Action Run;
        public System.Func<bool> ShownWhen;
    }
}
