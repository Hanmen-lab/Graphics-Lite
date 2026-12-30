using System;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>Lossless Timeline values; preset color hex is deliberately not used.</summary>
    internal static class TimelineValue
    {
        private sealed class CachedText { public uint Revision; public string Value; }
        private static readonly Dictionary<Param, CachedText> _text = new Dictionary<Param, CachedText>();
        public static object Get(Param p)
        {
            if (p is FloatParam f) return f.Value;
            if (p is ColorParam c) return c.Value;
            if (p is VectorParam v) return v.Value;
            if (!_text.TryGetValue(p, out CachedText cached))
                _text[p] = cached = new CachedText { Revision = p.Revision, Value = p.Write() };
            else if (cached.Revision != p.Revision)
            {
                cached.Revision = p.Revision;
                cached.Value = p.Write();
            }
            return cached.Value;
        }
        public static void Set(Param p, object value)
        {
            if (p is FloatParam f) f.Value = (float)value;
            else if (p is ColorParam c) c.Value = (Color)value;
            else if (p is VectorParam v) v.Value = (Vector3)value;
            else if ((string)Get(p) != (string)value) p.Read((string)value);
        }
        public static object Blend(Param p, object a, object b, float t)
        {
            if (p is FloatParam) return Mathf.LerpUnclamped((float)a, (float)b, t);
            if (p is ColorParam) return Color.LerpUnclamped((Color)a, (Color)b, t);
            if (p is VectorParam) return Vector3.LerpUnclamped((Vector3)a, (Vector3)b, t);
            return a; // mode, bool, mask, curve and asset selection hold the left key
        }
        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        public static string Encode(Param p, object value)
        {
            if (p is FloatParam) return F((float)value);
            if (p is ColorParam) { Color c = (Color)value; return F(c.r) + ";" + F(c.g) + ";" + F(c.b); }
            if (p is VectorParam) { Vector3 v = (Vector3)value; return F(v.x) + ";" + F(v.y) + ";" + F(v.z); }
            return (string)value;
        }
        private static float Parse(string s)
        {
            float v = float.Parse(s, CultureInfo.InvariantCulture);
            if (float.IsNaN(v) || float.IsInfinity(v)) throw new FormatException("Non-finite Timeline value");
            return v;
        }
        public static object Decode(Param p, string value)
        {
            if (p is FloatParam) return Parse(value);
            if (p is ColorParam || p is VectorParam)
            {
                string[] parts = value.Split(';');
                if (parts.Length != 3) throw new FormatException("Expected three Timeline components");
                float x = Parse(parts[0]), y = Parse(parts[1]), z = Parse(parts[2]);
                if (p is ColorParam) return new Color(x, y, z, 1f);
                return new Vector3(x, y, z);
            }
            return value;
        }
    }
}
