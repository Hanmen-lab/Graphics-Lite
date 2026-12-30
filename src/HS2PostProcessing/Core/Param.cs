using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// One value a module exposes. A param is the single description of a setting: the window draws
    /// it, presets and scenes store it under its key, and the module reads it when it applies itself.
    /// Values are plain fields, not BepInEx config - a look belongs to a preset or a scene, not to
    /// the install.
    /// </summary>
    internal abstract class Param
    {
        /// <summary>Stable name inside the module's preset section. Never rename one that has shipped.</summary>
        public readonly string Key;
        public readonly string Label;
        public readonly string Tooltip;

        /// <summary>When set, the window shows the row only while this returns true (e.g. a distance only in manual focus).</summary>
        public Func<bool> ShownWhen;

        /// <summary>A caption the window draws above this row, starting a group within the section.</summary>
        public string Heading;

        /// <summary>
        /// A card of its own after the module's, rather than a row among its params: params that name
        /// the same box share the card, under the name as its title (MSAA apart from the AA modes, say).
        /// </summary>
        public string Box;

        /// <summary>When above 0, draws a choice as a segmented button grid with at most this many columns instead of a dropdown.</summary>
        public int SegmentColumns;

        /// <summary>Listed under the section's "More settings" rather than with the rest.</summary>
        public bool Advanced;

        /// <summary>
        /// A setting of each object an <see cref="ObjectModule{T}"/> lists (a light's colour, say)
        /// rather than of the module: it shows the selected object's value, and presets store it once
        /// per object.
        /// </summary>
        public bool PerObject;

        /// <summary>
        /// Shows a value another module holds, in this module's card as well (the sky's Intensity is
        /// Environment Lighting's). The window draws it like any other; presets do not store it and a
        /// reset leaves it alone, since the module that holds the value does both.
        /// </summary>
        public bool Mirror;

        /// <summary>
        /// Whether the look last read had a line for this param. A module asks when a missing line
        /// means something a default cannot say (a choice that did not exist when the look was saved).
        /// </summary>
        public bool Stated;

        public event Action Changed;
        internal uint Revision { get; private set; }

        protected Param(string key, string label, string tooltip)
        {
            Key = key;
            Label = label ?? key;
            Tooltip = tooltip;
        }

        protected void RaiseChanged()
        {
            unchecked { Revision++; }
            Changed?.Invoke();
        }

        public abstract bool IsDefault { get; }
        public abstract void Reset();

        /// <summary>The value as it is written to a preset: invariant culture, enums by name.</summary>
        public abstract string Write();

        /// <summary>Reads a preset value. Anything unparsable is ignored and the current value kept.</summary>
        public abstract void Read(string text);
    }

    internal sealed class FloatParam : Param
    {
        public readonly float Default, Min, Max;
        /// <summary>Display format; also the precision a dragged slider snaps to.</summary>
        public readonly string Format;
        /// <summary>
        /// The slider's starting maximum when set (NaN otherwise): the track begins here and grows as
        /// a larger value is typed or with the + button, up to <see cref="Max"/>. Graphics' light
        /// intensity had this, so its 0-8 range was not a sliver of a 0-1000 track.
        /// </summary>
        public readonly float SoftMax;
        /// <summary>
        /// Whether the track grows at all. Asked for by name, not by comparing <see cref="SoftMax"/>
        /// with the range: "none" used to be 0, which sits inside every range that spans zero, so
        /// exposure, contrast and the rest got a track from their minimum to zero and the buttons too.
        /// </summary>
        public bool HasSoftMax => float.IsNaN(SoftMax) == false;
        /// <summary>The slider's current maximum: <see cref="SoftMax"/> at first, never above <see cref="Max"/>.</summary>
        public float DisplayMax;
        /// <summary>
        /// The colours of the slider's track from left to right, for a value that sets a colour: the
        /// track then shows what moving the knob does (a temperature from blue to orange), as
        /// Graphics' did. Null is the plain track.
        /// </summary>
        public Color[] Track { get; private set; }

        public FloatParam Coloured(Color[] track)
        {
            Track = track;
            return this;
        }
        private float _value;

        public FloatParam(string key, float value, float min, float max, string format = "0.00", string label = null, string tooltip = null, float softMax = float.NaN)
            : base(key, label, tooltip)
        {
            Default = _value = value;
            Min = min;
            Max = max;
            Format = format;
            SoftMax = softMax > min && softMax < max ? softMax : float.NaN;
            DisplayMax = HasSoftMax ? SoftMax : max;
        }

        public float Value
        {
            get { return _value; }
            set
            {
                value = Mathf.Clamp(value, Min, Max);
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public override bool IsDefault => _value == Default;
        public override void Reset() { Value = Default; }
        public override string Write() { return _value.ToString("R", CultureInfo.InvariantCulture); }

        public override void Read(string text)
        {
            float v;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                Value = v;
        }
    }

    /// <summary>
    /// A colour, written to presets as #RRGGBB - or #RRGGBBAA with <see cref="Alpha"/>, when the
    /// effect behind it actually reads the fourth channel (the rain's tint does: its alpha is the
    /// raindrops' opacity).
    /// </summary>
    internal sealed class ColorParam : Param
    {
        public readonly Color Default;
        public readonly bool Alpha;
        /// <summary>
        /// Whether the colour popup shows the alpha. A light keeps its colour's alpha (the volumetric
        /// shader reads it), but it is not a channel anyone picks: the popup edits RGB and leaves it be.
        /// </summary>
        public readonly bool EditAlpha;
        private Color _value;

        public ColorParam(string key, Color value, string label = null, string tooltip = null, bool alpha = false, bool editAlpha = true)
            : base(key, label, tooltip)
        {
            Alpha = alpha;
            EditAlpha = alpha && editAlpha;
            if (alpha == false)
                value.a = 1f;
            Default = _value = value;
        }

        public Color Value
        {
            get { return _value; }
            set
            {
                if (Alpha == false)
                    value.a = 1f;
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public override bool IsDefault => Hex(_value, Alpha) == Hex(Default, Alpha);
        public override void Reset() { Value = Default; }
        public override string Write() { return Hex(_value, Alpha); }

        public override void Read(string text)
        {
            Color c;
            if (TryParseHdr(text, out c))
            {
                Value = c;
                return;
            }
            // #RRGGBBAA parses as well, so an alpha colour's presets round-trip; a plain #RRGGBB
            // reads as opaque, which keeps presets saved before Alpha existed valid.
            if (ColorUtility.TryParseHtmlString(text.Trim(), out c))
                Value = c;
        }

        public static string Hex(Color c) { return Hex(c, false); }

        /// <summary>
        /// "#RRGGBB" (or "#RRGGBBAA"), or "r, g, b[, a]" in floats when a channel is outside 0-1. Maps
        /// carry HDR light colours (a statue spot at 2.79, 2.60, 2.26 that Graphics kept as such); hex
        /// clamped them to white, nearly three times darker. Colours in range are written as before.
        /// </summary>
        public static string Hex(Color c, bool alpha)
        {
            if (OutOfRange(c.r) || OutOfRange(c.g) || OutOfRange(c.b))
                return alpha
                    ? string.Format(CultureInfo.InvariantCulture, "{0:0.####}, {1:0.####}, {2:0.####}, {3:0.####}", c.r, c.g, c.b, c.a)
                    : string.Format(CultureInfo.InvariantCulture, "{0:0.####}, {1:0.####}, {2:0.####}", c.r, c.g, c.b);
            return "#" + (alpha ? ColorUtility.ToHtmlStringRGBA(c) : ColorUtility.ToHtmlStringRGB(c));
        }

        private static bool OutOfRange(float v) => v > 1.0001f || v < -0.0001f;

        private static bool TryParseHdr(string text, out Color c)
        {
            c = Color.white;
            if (text == null || text.IndexOf(',') < 0)
                return false;
            string[] parts = text.Split(',');
            if (parts.Length < 3)
                return false;
            float[] v = new float[4] { 0f, 0f, 0f, 1f };
            for (int i = 0; i < parts.Length && i < 4; ++i)
                if (float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) == false)
                    return false;
            c = new Color(v[0], v[1], v[2], v[3]);
            return true;
        }

        public static Color Rgb(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }

    /// <summary>A normalized grading curve, saved as x:y pairs in a look or scene.</summary>
    internal sealed class CurveParam : Param
    {
        private readonly Vector2[] _default;
        private Vector2[] _points;
        public readonly bool HueAxis;
        public readonly bool Identity;

        public CurveParam(string key, string label, bool identity, bool hueAxis, string tooltip = null)
            : base(key, label, tooltip)
        {
            Identity = identity;
            HueAxis = hueAxis;
            _default = identity ? new[] { new Vector2(0f, 0f), new Vector2(1f, 1f) }
                                : new[] { new Vector2(0f, 0.5f), new Vector2(1f, 0.5f) };
            _points = (Vector2[])_default.Clone();
        }

        public int Count => _points.Length;
        public Vector2 this[int index] => _points[index];

        public void Set(int index, Vector2 point)
        {
            if (index < 0 || index >= Count) return;
            point.x = index == 0 ? 0f : index == Count - 1 ? 1f
                : Mathf.Clamp(point.x, _points[index - 1].x + 0.005f, _points[index + 1].x - 0.005f);
            point.y = Mathf.Clamp01(point.y);
            if (_points[index] == point) return;
            _points[index] = point;
            RaiseChanged();
        }

        public int Add(Vector2 point)
        {
            if (Count >= 16) return -1;
            point.x = Mathf.Clamp(point.x, 0.005f, 0.995f);
            point.y = Mathf.Clamp01(point.y);
            int index = 1;
            while (index < Count - 1 && _points[index].x < point.x) ++index;
            if (point.x - _points[index - 1].x < 0.005f || _points[index].x - point.x < 0.005f)
                return -1;
            var points = new Vector2[Count + 1];
            Array.Copy(_points, points, index);
            points[index] = point;
            Array.Copy(_points, index, points, index + 1, Count - index);
            _points = points;
            RaiseChanged();
            return index;
        }

        public void Remove(int index)
        {
            if (index <= 0 || index >= Count - 1) return;
            var points = new Vector2[Count - 1];
            Array.Copy(_points, points, index);
            Array.Copy(_points, index + 1, points, index, Count - index - 1);
            _points = points;
            RaiseChanged();
        }

        public override bool IsDefault
        {
            get
            {
                if (Count != _default.Length) return false;
                for (int i = 0; i < Count; ++i)
                    if (_points[i] != _default[i]) return false;
                return true;
            }
        }

        public override void Reset()
        {
            if (IsDefault) return;
            _points = (Vector2[])_default.Clone();
            RaiseChanged();
        }

        public override string Write()
        {
            var parts = new string[Count];
            for (int i = 0; i < Count; ++i)
                parts[i] = _points[i].x.ToString("R", CultureInfo.InvariantCulture) + ":" +
                           _points[i].y.ToString("R", CultureInfo.InvariantCulture);
            return string.Join(";", parts);
        }

        public override void Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] parts = text.Split(';');
            if (parts.Length < 2 || parts.Length > 16) return;
            var points = new Vector2[parts.Length];
            for (int i = 0; i < parts.Length; ++i)
            {
                string[] pair = parts[i].Split(':');
                float x, y;
                if (pair.Length != 2 ||
                    !float.TryParse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                    !float.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                    float.IsNaN(x) || float.IsNaN(y) || x < 0f || x > 1f || y < 0f || y > 1f ||
                    (i > 0 && x - points[i - 1].x < 0.005f)) return;
                points[i] = new Vector2(x, y);
            }
            if (points[0].x != 0f || points[points.Length - 1].x != 1f) return;
            _points = points;
            RaiseChanged();
        }

        public AnimationCurve ToAnimationCurve()
        {
            var keys = new Keyframe[Count];
            for (int i = 0; i < Count; ++i)
                keys[i] = new Keyframe(_points[i].x, _points[i].y);
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < Count; ++i)
                curve.SmoothTangents(i, 0f);
            return curve;
        }
    }

    /// <summary>Two or three numbers (a direction, a position), written as "x, y, z".</summary>
    internal sealed class VectorParam : Param
    {
        public readonly Vector3 Default;
        public readonly int Size;
        private Vector3 _value;

        public VectorParam(string key, Vector3 value, int size = 3, string label = null, string tooltip = null)
            : base(key, label, tooltip)
        {
            Default = _value = value;
            Size = size;
        }

        public Vector3 Value
        {
            get { return _value; }
            set
            {
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public float this[int i]
        {
            get { return _value[i]; }
            set
            {
                Vector3 v = _value;
                v[i] = value;
                Value = v;
            }
        }

        public override bool IsDefault => _value == Default;
        public override void Reset() { Value = Default; }

        public override string Write()
        {
            var parts = new string[Size];
            for (int i = 0; i < Size; ++i)
                parts[i] = _value[i].ToString("R", CultureInfo.InvariantCulture);
            return string.Join(", ", parts);
        }

        public override void Read(string text)
        {
            string[] parts = text.Split(',');
            Vector3 v = _value;
            for (int i = 0; i < Size && i < parts.Length; ++i)
            {
                float f;
                if (float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    v[i] = f;
            }
            Value = v;
        }
    }

    internal sealed class BoolParam : Param
    {
        public readonly bool Default;
        /// <summary>When true, renders as a checkbox (box on the left, label on the right) instead of a toggle switch.</summary>
        public bool AsCheckbox;
        private bool _value;

        public BoolParam(string key, bool value, string label = null, string tooltip = null)
            : base(key, label, tooltip)
        {
            Default = _value = value;
        }

        public bool Value
        {
            get { return _value; }
            set
            {
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public override bool IsDefault => _value == Default;
        public override void Reset() { Value = Default; }
        public override string Write() { return _value ? "true" : "false"; }

        public override void Read(string text)
        {
            bool v;
            if (bool.TryParse(text, out v))
                Value = v;
        }
    }

    /// <summary>What the window needs from a choice, whatever its enum type.</summary>
    internal interface IChoice
    {
        string[] Names { get; }
        int Index { get; set; }
    }

    /// <summary>
    /// A name picked from a list that changes with the scene (its lights, say), stored by name.
    /// "None" is the empty name; a name the scene lacks stays, so it is not lost on save.
    /// </summary>
    internal sealed class NameParam : Param, IChoice
    {
        private readonly Func<IEnumerable<string>> _names;
        private string _value = "";
        private string[] _cached = { "None" };
        private float _listedAt = -10f;

        public NameParam(string key, Func<IEnumerable<string>> names, string label = null, string tooltip = null)
            : base(key, label, tooltip)
        {
            _names = names;
        }

        public string Value
        {
            get { return _value; }
            set
            {
                value = value ?? "";
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public string[] Names
        {
            get
            {
                if (Time.unscaledTime - _listedAt > 1f)
                {
                    _listedAt = Time.unscaledTime;
                    var list = new List<string> { "None" };
                    foreach (string n in _names())
                        if (string.IsNullOrEmpty(n) == false && list.Contains(n) == false)
                            list.Add(n);
                    if (_value.Length > 0 && list.Contains(_value) == false)
                        list.Add(_value);
                    _cached = list.ToArray();
                }
                return _cached;
            }
        }

        public int Index
        {
            get { return _value.Length == 0 ? 0 : Math.Max(0, Array.IndexOf(Names, _value)); }
            set
            {
                string[] names = Names;
                Value = value <= 0 || value >= names.Length ? "" : names[value];
            }
        }

        public override bool IsDefault => _value.Length == 0;
        public override void Reset() { Value = ""; }
        public override string Write() { return _value; }
        public override void Read(string text) { Value = (text ?? "").Trim(); }
    }

    /// <summary>
    /// A set of the scene's layers (a light's culling mask), stored as the mask's number. The window
    /// lists the named layers with a tick each.
    /// </summary>
    internal sealed class MaskParam : Param
    {
        public readonly int Default;
        private int _value;

        public MaskParam(string key, int value, string label = null, string tooltip = null) : base(key, label, tooltip)
        {
            Default = _value = value;
        }

        public int Value
        {
            get { return _value; }
            set
            {
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        /// <summary>The named layers, as (layer, name).</summary>
        public static IEnumerable<KeyValuePair<int, string>> Layers()
        {
            for (int i = 0; i < 32; ++i)
            {
                string name = LayerMask.LayerToName(i);
                if (string.IsNullOrEmpty(name) == false)
                    yield return new KeyValuePair<int, string>(i, name);
            }
        }

        /// <summary>A short description: Everything, Nothing, the one layer, or how many.</summary>
        public string Summary
        {
            get
            {
                var named = new List<KeyValuePair<int, string>>(Layers());
                int on = named.FindAll(l => (_value & (1 << l.Key)) != 0).Count;
                if (on == named.Count)
                    return "Everything";
                if (on == 0)
                    return "Nothing";
                if (on == 1)
                    return named.Find(l => (_value & (1 << l.Key)) != 0).Value;
                return on + " layers";
            }
        }

        public override bool IsDefault => _value == Default;
        public override void Reset() { Value = Default; }
        public override string Write() { return _value.ToString(CultureInfo.InvariantCulture); }

        public override void Read(string text)
        {
            int v;
            if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                Value = v;
        }
    }

    /// <summary>
    /// Free text a module keeps with the look but does not show as a setting (the glass Volumetric
    /// Lights 2 tints with, as a list of paths). The window skips it.
    /// </summary>
    internal sealed class TextParam : Param
    {
        private string _value = "";

        /// <summary>Drawn as a text field when it has a label; kept out of sight otherwise.</summary>
        public TextParam(string key, string label = null, string tooltip = null) : base(key, label, tooltip)
        {
            Shown = label != null;
        }

        public readonly bool Shown;

        public string Value
        {
            get { return _value; }
            set
            {
                value = value ?? "";
                if (value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public override bool IsDefault => _value.Length == 0;
        public override void Reset() { Value = ""; }
        public override string Write() { return _value; }
        public override void Read(string text) { Value = text; }
    }

    /// <summary>
    /// One name out of a fixed list - a LUT, a look - stored by that name, so the list can grow
    /// without breaking presets. Shown as a dropdown once it is long.
    /// </summary>
    internal sealed class ListParam : Param, IChoice
    {
        public readonly string Default;
        private readonly string[] _names;
        private string _value;

        public ListParam(string key, string value, string[] names, string label = null, string tooltip = null)
            : base(key, label, tooltip)
        {
            Default = _value = value;
            _names = names;
        }

        public string Value
        {
            get { return _value; }
            set
            {
                if (Array.IndexOf(_names, value) < 0 || value == _value)
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public string[] Names => _names;

        public int Index
        {
            get { return Math.Max(0, Array.IndexOf(_names, _value)); }
            set { Value = _names[Mathf.Clamp(value, 0, _names.Length - 1)]; }
        }

        public override bool IsDefault => _value == Default;
        public override void Reset() { Value = Default; }
        public override string Write() { return _value; }

        public override void Read(string text)
        {
            // Case-insensitive, like the enum choices; a name no longer listed keeps the current one.
            int i = Array.FindIndex(_names, n => string.Equals(n, text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (i >= 0)
                Value = _names[i];
        }
    }

    /// <summary>An enum picked from a short list, shown as a segmented control in the given order.</summary>
    internal sealed class ChoiceParam<T> : Param, IChoice, IEnumParam where T : struct
    {
        public object Boxed
        {
            get { return _value; }
            set { Value = (T)value; }
        }

        public readonly T Default;
        private readonly T[] _options;
        private readonly string[] _names;
        private T _value;

        public ChoiceParam(string key, T value, T[] options, string[] names, string label = null, string tooltip = null)
            : base(key, label, tooltip)
        {
            Default = _value = value;
            _options = options;
            _names = names;
        }

        public T Value
        {
            get { return _value; }
            set
            {
                if (Equals(value, _value))
                    return;
                _value = value;
                RaiseChanged();
            }
        }

        public string[] Names => _names;

        public int Index
        {
            get { return Math.Max(0, Array.IndexOf(_options, _value)); }
            set { Value = _options[Mathf.Clamp(value, 0, _options.Length - 1)]; }
        }

        public override bool IsDefault => Equals(_value, Default);
        public override void Reset() { Value = Default; }
        public override string Write() { return _value.ToString(); }

        /// <summary>
        /// Asked about a text that is none of the options: a value an older version saved under this
        /// key and that has since moved elsewhere. It does whatever the move takes.
        /// </summary>
        public Action<string> Legacy;

        public override void Read(string text)
        {
            try
            {
                T v = (T)Enum.Parse(typeof(T), text.Trim(), true);
                if (Array.IndexOf(_options, v) >= 0)
                {
                    Value = v;
                    return;
                }
            }
            catch (ArgumentException)
            {
                // A value from a newer or older version: the current one is kept, unless it is known below.
            }
            Legacy?.Invoke(text.Trim());
        }
    }
}

namespace HS2PostProcessing.Core
{
    /// <summary>Lets a module declare a param and how the window places it in one expression.</summary>
    internal static class ParamExtensions
    {
        public static T Under<T>(this T param, string heading) where T : Param
        {
            param.Heading = heading;
            return param;
        }

        public static T Boxed<T>(this T param, string box) where T : Param
        {
            param.Box = box;
            return param;
        }

        public static T Adv<T>(this T param) where T : Param
        {
            param.Advanced = true;
            return param;
        }

        public static T Each<T>(this T param) where T : Param
        {
            param.PerObject = true;
            return param;
        }

        public static T When<T>(this T param, Func<bool> condition) where T : Param
        {
            param.ShownWhen = condition;
            return param;
        }

        public static T Segments<T>(this T param, int columns) where T : Param
        {
            param.SegmentColumns = columns;
            return param;
        }
    }
}
