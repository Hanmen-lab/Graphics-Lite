using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Params bound to the public fields of a component, by field name: one table instead of a
    /// hand-written line per setting in both directions, for components with dozens of settings
    /// (Volumetric Lights 2's). Numbers convert between float and int, an enum param holds the
    /// field's own enum, colours and vectors pass through. A property with a getter and setter binds
    /// the same way as a field.
    /// </summary>
    internal sealed class FieldBinding<T> where T : class
    {
        private sealed class Entry
        {
            public Param Param;
            public FieldInfo Field;
            public PropertyInfo Property;

            public Type Type => Field != null ? Field.FieldType : Property.PropertyType;
            public object Get(object target) { return Field != null ? Field.GetValue(target) : Property.GetValue(target, null); }
            public void Set(object target, object value) { if (Field != null) Field.SetValue(target, value); else Property.SetValue(target, value, null); }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public P Bind<P>(P param, string field) where P : Param
        {
            FieldInfo info = typeof(T).GetField(field, BindingFlags.Public | BindingFlags.Instance);
            PropertyInfo property = info == null ? typeof(T).GetProperty(field, BindingFlags.Public | BindingFlags.Instance) : null;
            if (info == null && (property == null || property.CanRead == false || property.CanWrite == false))
                throw new ArgumentException(typeof(T).Name + " has no public field or property " + field);
            _entries.Add(new Entry { Param = param, Field = info, Property = property });
            return param;
        }

        public IEnumerable<Param> Params
        {
            get
            {
                foreach (Entry e in _entries)
                    yield return e.Param;
            }
        }

        /// <summary>The component's values into the params.</summary>
        public void Pull(T target)
        {
            foreach (Entry e in _entries)
            {
                object v = e.Get(target);
                switch (e.Param)
                {
                    case FloatParam f:
                        f.Value = Convert.ToSingle(v);
                        break;
                    case BoolParam b:
                        b.Value = (bool)v;
                        break;
                    case ColorParam c:
                        c.Value = (Color)v;
                        break;
                    case VectorParam vec:
                        Vector3 x = v is Vector2 v2 ? (Vector3)v2 : (Vector3)v;
                        for (int i = 0; i < vec.Size; ++i)
                            vec[i] = x[i];
                        break;
                    case IEnumParam en:
                        en.Boxed = v;
                        break;
                    case MaskParam m:
                        m.Value = v is LayerMask lm ? lm.value : Convert.ToInt32(v);
                        break;
                }
            }
        }

        /// <summary>The params onto the component.</summary>
        public void Push(T target)
        {
            foreach (Entry e in _entries)
            {
                Type type = e.Type;
                object v;
                switch (e.Param)
                {
                    case FloatParam f:
                        v = type == typeof(int) ? (object)Mathf.RoundToInt(f.Value) : f.Value;
                        break;
                    case BoolParam b:
                        v = b.Value;
                        break;
                    case ColorParam c:
                        v = c.Value;
                        break;
                    case VectorParam vec:
                        v = type == typeof(Vector2) ? (object)new Vector2(vec[0], vec[1]) : new Vector3(vec[0], vec[1], vec.Size > 2 ? vec[2] : 0f);
                        break;
                    case IEnumParam en:
                        v = en.Boxed;
                        break;
                    case MaskParam m:
                        v = type == typeof(LayerMask) ? (object)(LayerMask)m.Value : m.Value;
                        break;
                    default:
                        continue;
                }
                e.Set(target, v);
            }
        }

        public void Reset()
        {
            foreach (Entry e in _entries)
                e.Param.Reset();
        }
    }

    /// <summary>An enum choice whose value can be read and set without knowing the enum.</summary>
    internal interface IEnumParam
    {
        object Boxed { get; set; }
    }
}
