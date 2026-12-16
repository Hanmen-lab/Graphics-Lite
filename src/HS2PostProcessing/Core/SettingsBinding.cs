using System;
using System.Collections.Generic;
using System.Reflection;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Params bound to the ParameterOverride fields of a PPv2 effect's settings, by field name - the
    /// PPv2 counterpart of <see cref="FieldBinding{T}"/>, for effects with many settings (Raindrop).
    /// Every bound value is overridden, so the module's value is the one in effect. A two-component
    /// vector param drives a Vector2 parameter, a four-component one a Vector4.
    /// </summary>
    internal sealed class SettingsBinding<T> where T : PostProcessEffectSettings
    {
        private readonly List<KeyValuePair<Param, FieldInfo>> _entries = new List<KeyValuePair<Param, FieldInfo>>();

        public P Bind<P>(P param, string field) where P : Param
        {
            FieldInfo info = typeof(T).GetField(field, BindingFlags.Public | BindingFlags.Instance);
            if (info == null)
                throw new ArgumentException(typeof(T).Name + " has no field " + field);
            _entries.Add(new KeyValuePair<Param, FieldInfo>(param, info));
            return param;
        }

        public void Push(T settings)
        {
            foreach (KeyValuePair<Param, FieldInfo> e in _entries)
            {
                object target = e.Value.GetValue(settings);
                switch (target)
                {
                    case FloatParameter f when e.Key is FloatParam fp:
                        f.Override(fp.Value);
                        break;
                    case IntParameter i when e.Key is FloatParam ip:
                        i.Override(Mathf.RoundToInt(ip.Value));
                        break;
                    case BoolParameter b when e.Key is BoolParam bp:
                        b.Override(bp.Value);
                        break;
                    case ColorParameter c when e.Key is ColorParam cp:
                        c.Override(cp.Value);
                        break;
                    case Vector2Parameter v2 when e.Key is VectorParam vp:
                        v2.Override(new Vector2(vp[0], vp[1]));
                        break;
                    case Vector4Parameter v4 when e.Key is VectorParam vp4:
                        v4.Override(new Vector4(vp4[0], vp4[1], vp4.Size > 2 ? vp4[2] : 0f, vp4.Size > 3 ? vp4[3] : 0f));
                        break;
                }
            }
        }
    }
}
