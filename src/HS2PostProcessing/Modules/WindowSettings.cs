using HS2PostProcessing.Core;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// The window's own settings: its size and its colours. A preference of the install, so it lives
    /// in BepInEx config (Plugin binds every param, under Graphics' "UI") and never in presets or scenes.
    /// Graphics' window was another one, so only the language is under the name it had there.
    ///
    /// A theme fills the three colours; changing a colour by hand makes the theme Custom.
    /// </summary>
    internal sealed class WindowSettings : Module
    {
        public enum Theme { Amber, Ocean, Moss, Rose, Graphite, Light, Custom }
        /// <summary>Where a tab's sub-tabs are: a column beside the window, or listed under their tab in the rail as Graphics had them.</summary>
        public enum SubTabStyle { Side, Rail }
        public enum ColorControlStyle { Wheels, Classic }

        public override string Id => "Window";
        public override string Name => "Window";
        public override Tab Tab => Tab.Settings;
        public override bool InConfig => true;
        public override string ConfigSection => "UI";

        public readonly FloatParam UiScale, Width, ClassicWidth, Height, Opacity;
        public readonly ChoiceParam<SubTabStyle> SubTabs;
        public readonly ChoiceParam<ColorControlStyle> ColorControls;
        public readonly BoolParam PixelPerfect, Animations, TuckSubTabs, ShowTimelineButtons;
        public readonly ChoiceParam<Lang.Language> Language;
        public readonly ChoiceParam<Theme> Palette;
        public readonly ColorParam Accent, Background, Text;

        private bool _applying;

        // Background, accent, text.
        private static readonly uint[][] Palettes =
        {
            new uint[] { 0x21242A, 0xE8A33D, 0xE4E7EC },   // Amber: Timeline's own
            new uint[] { 0x1E242E, 0x4FA3E0, 0xE2E8F0 },   // Ocean
            new uint[] { 0x212622, 0x8CC266, 0xE3E8E2 },   // Moss
            new uint[] { 0x272228, 0xE2738F, 0xEDE4EA },   // Rose
            new uint[] { 0x1F1F20, 0xB8BCC4, 0xE6E6E6 },   // Graphite
            new uint[] { 0xECEDF0, 0xB86E0E, 0x1E2126 },   // Light
        };

        public WindowSettings()
        {
            // The languages are named in themselves, so that one can be found without reading the others.
            Language = Add(new ChoiceParam<Lang.Language>("Language", Lang.Language.Auto,
                new[] { Lang.Language.Auto, Lang.Language.English, Lang.Language.Japanese, Lang.Language.Korean, Lang.Language.ChineseSimplified },
                new[] { "Auto", "English", "\u65E5\u672C\u8A9E", "\uD55C\uAD6D\uC5B4", "\u7B80\u4F53\u4E2D\u6587" },
                tooltip: "The window's language. Auto follows the system's; what has no translation yet stays English."));
            // The name 3.0.0 wrote.
            Language.Legacy = text => Language.Value = text == "Chinese" ? Lang.Language.ChineseSimplified : Language.Value;
            UiScale = Add(new FloatParam("UiScale", 1f, 0.5f, 3f, label: "UI Scale",
                tooltip: "Size of the window. It also grows with the screen above 1080p, so it stays the same share of it."));
            Width = Add(new FloatParam("Width", 760f, 700f, 1400f, "0",
                tooltip: "The window's width with colour wheels, in interface pixels."));
            ClassicWidth = Add(new FloatParam("ClassicWidth", 500f, 360f, 1400f, "0", "Classic Width",
                "The window's width with the original colour and level rows."));
            ColorControls = Add(new ChoiceParam<ColorControlStyle>("ColorControls", ColorControlStyle.Wheels,
                new[] { ColorControlStyle.Wheels, ColorControlStyle.Classic },
                new[] { "Wheels", "Classic" }, "Color Controls",
                "Show three colour wheels in Color Grading, or the original colour and level rows.")).Adv();
            Height = Add(new FloatParam("Height", 640f, 360f, 1400f, "0",
                tooltip: "The window's height in interface pixels; the page scrolls inside it. Drag the window's bottom edge to change it."));
            PixelPerfect = Add(new BoolParam("PixelPerfect", true, "Pixel Perfect",
                "Snaps the window to whole screen pixels: sharpest, but Unity re-lays the whole window whenever any of it changes,\nwhich can cost frames while it is open. Off is a little softer and cheaper.")).Adv();
            ShowTimelineButtons = Add(new BoolParam("ShowTimelineButtons", true, "Show Timeline Buttons",
                "Show T and T... buttons throughout Graphics. Hiding them does not stop existing Timeline tracks."));
            Animations = Add(new BoolParam("Animations", true, "Animations",
                "The window fades in and out, cards open and close, switches slide. Off, everything changes at once."));
            SubTabs = Add(new ChoiceParam<SubTabStyle>("SubTabStyle", SubTabStyle.Rail, new[] { SubTabStyle.Side, SubTabStyle.Rail },
                new[] { "Beside the window", "Under their tab" }, "Sub-tabs",
                "Where a tab's sub-tabs are: a column beside the window, or a list under their tab on the left, as Graphics had them."));
            TuckSubTabs = Add(new BoolParam("TuckSubTabs", false, "Tuck Sub-tabs Away",
                "The sub-tabs beside the window slide under its edge, a third of them left showing; a click brings them out."))
                .When(() => SubTabs.Value == SubTabStyle.Side);
            // Graphics' name and scale for it (its UI branch), so the config's value means the same.
            Opacity = Add(new FloatParam("Opacity", 1f, 0.3f, 1f, label: "Background Opacity",
                tooltip: "How solid the window's panels are: lower lets the scene show through them. Text and controls stay solid."));
            Palette = Add(new ChoiceParam<Theme>("Theme", Theme.Amber,
                new[] { Theme.Amber, Theme.Ocean, Theme.Moss, Theme.Rose, Theme.Graphite, Theme.Light, Theme.Custom },
                new[] { "Amber", "Ocean", "Moss", "Rose", "Graphite", "Light", "Custom" },
                tooltip: "Fills the three colours below. Changing one of them by hand makes the theme Custom.")).Under("Colours");
            Accent = Add(new ColorParam("Accent", ColorParam.Rgb(Palettes[0][1]), tooltip: "Switches, sliders and the selected tab."));
            Background = Add(new ColorParam("Background", ColorParam.Rgb(Palettes[0][0]), tooltip: "The window's base colour; every panel is derived from it."));
            Text = Add(new ColorParam("Text", ColorParam.Rgb(Palettes[0][2])));

            Palette.Changed += () =>
            {
                if (_applying || Palette.Value == Theme.Custom)
                    return;
                uint[] p = Palettes[(int)Palette.Value];
                _applying = true;
                Background.Value = ColorParam.Rgb(p[0]);
                Accent.Value = ColorParam.Rgb(p[1]);
                Text.Value = ColorParam.Rgb(p[2]);
                _applying = false;
            };
            System.Action custom = () =>
            {
                if (_applying || Palette.Value == Theme.Custom || MatchesPalette())
                    return;
                _applying = true;
                Palette.Value = Theme.Custom;
                _applying = false;
            };
            Accent.Changed += custom;
            Background.Changed += custom;
            Text.Changed += custom;
        }

        private bool MatchesPalette()
        {
            uint[] p = Palettes[(int)Palette.Value];
            return Background.Write() == ColorParam.Hex(ColorParam.Rgb(p[0]))
                && Accent.Write() == ColorParam.Hex(ColorParam.Rgb(p[1]))
                && Text.Write() == ColorParam.Hex(ColorParam.Rgb(p[2]));
        }

        // The window reads these itself.
        public override void Apply(RenderContext context) { }
    }
}
