using System;
using System.Collections.Generic;
using System.Linq;
using KKAPI.Studio;
using KKAPI.Utilities;
using Studio;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>Optional Timeline bridge. Stable IDs are independent of labels, language and UI visibility.</summary>
    internal static class TimelineIntegration
    {
        private const string Owner = "GraphicsStable";
        private sealed class Target
        {
            public Module Module;
            public Param Param; // null means object On
            public string Id, Name;
            public bool PerObject => Param == null || Param.PerObject;
        }
        private sealed class Binding
        {
            public Target Target;
            public string Key;
            public override bool Equals(object other) => other is Binding b && b.Target.Id == Target.Id && b.Key == Key;
            public override int GetHashCode() => Target.Id.GetHashCode() ^ (Key?.GetHashCode() ?? 0);
        }
        private sealed class Batch
        {
            public IObjectModule Objects;
            public string Key, On;
            public readonly Dictionary<Param, object> Values = new Dictionary<Param, object>();
        }
        private static readonly Dictionary<Param, Target> _targets = new Dictionary<Param, Target>();
        private static readonly Dictionary<Module, Target> _onTargets = new Dictionary<Module, Target>();
        private static readonly List<Target> _all = new List<Target>();
        private static readonly HashSet<string> _registered = new HashSet<string>();
        private static readonly Dictionary<Target, object> _globals = new Dictionary<Target, object>();
        private static readonly Dictionary<string, Batch> _objects = new Dictionary<string, Batch>();
        private static readonly List<string> _idleObjects = new List<string>();
        private static readonly HashSet<Module> _changed = new HashSet<Module>();
        private static Target _selected;
        private static string _selectedKey;
        private static float _retryAt;
        public static bool Available { get; private set; }
        public static int TargetCount => _all.Count;

        public static void Initialize(IEnumerable<Module> modules)
        {
            if (!StudioAPI.InsideStudio) return;
            foreach (Module m in modules)
            {
                if (m.InConfig || m.Tab == Tab.Screenshot) continue;
                foreach (Param p in m.AllParams())
                {
                    if (_targets.ContainsKey(p) || p.Key == "MixerChannel" || p.PerObject && p.Key == "Name" ||
                        p.Mirror && !(m.Id == "Camera" && p.Key == "Fov")) continue;
                    // Shared mirror Params are de-duplicated by reference; FOV is an editable live mirror.
                    Target target = new Target { Module = m, Param = p, Id = m.Id + "." + p.Key,
                        Name = "Graphics / " + m.Name + " / " + p.Label };
                    _targets.Add(p, target);
                    _all.Add(target);
                }
                if (m is IObjectModule)
                {
                    var target = new Target { Module = m, Id = m.Id + ".ObjectOn", Name = "Graphics / " + m.Name + " / On" };
                    _onTargets.Add(m, target);
                    _all.Add(target);
                }
            }
            // Sky's ambient intensity is a UI alias, not a second writer/track.
            Module ambient = modules.FirstOrDefault(m => m.Id == "Ambient");
            Module sky = modules.FirstOrDefault(m => m.Id == "Sky");
            Param canonical = ambient?.AllParams().FirstOrDefault(p => p.Key == "Intensity");
            Param alias = sky?.AllParams().FirstOrDefault(p => p.Key == "AmbientIntensity");
            if (alias != null && canonical != null && _targets.TryGetValue(canonical, out Target original))
                _targets[alias] = original;
            Tick();
        }
        public static void Tick()
        {
            if (!StudioAPI.InsideStudio || Available || Time.unscaledTime < _retryAt) return;
            _retryAt = Time.unscaledTime + 2f;
            try
            {
                if (!TimelineCompatibility.IsTimelineAvailable()) return;
                foreach (Target target in _all)
                {
                    Register(target, false);
                    if (target.PerObject) Register(target, true);
                }
                Available = true;
                Plugin.Logger.LogInfo("Timeline: " + TargetCount + " Graphics targets registered.");
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Timeline registration: " + e.Message); }
        }
        public static bool Supports(Param p) => p != null && _targets.ContainsKey(p);
        public static bool SupportsOn(Module m) => _onTargets.ContainsKey(m);
        public static bool IsSelected(Param p) => p != null && _targets.TryGetValue(p, out Target t) && _selected == t;
        public static IObjectModule ObjectModuleFor(Param p) => _targets.TryGetValue(p, out Target t) ? t.Module as IObjectModule : null;
        public static bool Select(Param p)
        {
            return p != null && _targets.TryGetValue(p, out Target target) && Select(target, -1);
        }
        public static bool SelectOn(Module m, int index)
        {
            return _onTargets.TryGetValue(m, out Target target) && Select(target, index);
        }
        private static bool Select(Target target, int index)
        {
            if (!Available) return false;
            string key = null;
            if (target.PerObject)
            {
                var objects = (IObjectModule)target.Module;
                if (index < 0) index = objects.SelectedIndex;
                key = objects.TimelineKey(index);
                if (key == null) return false;
                if (key.StartsWith("studio ", StringComparison.Ordinal)) objects.SelectInStudio(index);
            }
            _selected = target;
            _selectedKey = key;
            TimelineCompatibility.RefreshInterpolablesList();
            return true;
        }
        private static bool Compatible(Target t, bool studio, ObjectCtrlInfo oci)
        {
            if (_selected != t) return false;
            bool keyed = _selectedKey != null && _selectedKey.StartsWith("studio ", StringComparison.Ordinal);
            return studio ? keyed && oci?.objectInfo != null && _selectedKey == "studio " + oci.objectInfo.dicKey : !keyed;
        }
        // Timeline deletes tracks when integrity returns false. A map/object may arrive later
        // during scene loading, so keep a structurally valid binding and skip missing objects in Flush.
        private static bool Valid(Binding b) => b != null && (!b.Target.PerObject || !string.IsNullOrEmpty(b.Key));
        private static readonly Dictionary<string, float> _warnings = new Dictionary<string, float>();
        private static void Warn(string id, string message)
        {
            if (_warnings.TryGetValue(id, out float until) && Time.unscaledTime < until) return;
            _warnings[id] = Time.unscaledTime + 5f;
            Plugin.Logger.LogWarning("Timeline " + id + ": " + message);
        }
        private static void Register(Target target, bool studio)
        {
            string id = "v1." + target.Id + (studio ? ".studio" : "");
            if (_registered.Contains(id)) return;
            TimelineCompatibility.AddInterpolableModelDynamic<object, Binding>(
                owner: Owner, id: id, name: target.Name,
                interpolateBefore: (oci, b, left, right, factor) => Queue(b, TimelineValue.Blend(target.Param, left, right, factor)),
                interpolateAfter: null,
                isCompatibleWithTarget: oci => Compatible(target, studio, oci),
                getValue: (oci, b) => target.PerObject ? ((IObjectModule)target.Module).TimelineRead(b.Key, target.Param) : TimelineValue.Get(target.Param),
                readValueFromXml: (b, node) => TimelineValue.Decode(target.Param, node.Attributes["value"].Value),
                writeValueToXml: (b, writer, value) => writer.WriteAttributeString("value", TimelineValue.Encode(target.Param, value)),
                getParameter: oci => new Binding { Target = target, Key = _selectedKey },
                readParameterFromXml: (oci, node) => new Binding { Target = target,
                    Key = studio && oci?.objectInfo != null ? "studio " + oci.objectInfo.dicKey : node.Attributes["objectKey"]?.Value },
                writeParameterToXml: (oci, writer, b) => { if (b.Key != null) writer.WriteAttributeString("objectKey", b.Key); },
                checkIntegrity: (oci, b, left, right) => Valid(b) && left != null && right != null,
                useOciInHash: studio,
                getFinalName: (name, oci, b) => target.Name + (b.Key == null ? "" : " [" + b.Key + "]"),
                shouldShow: (oci, b) => true);
            _registered.Add(id);
        }
        private static void Queue(Binding binding, object value)
        {
            Target target = binding.Target;
            if (!target.PerObject) { _globals[target] = value; return; }
            string id = target.Module.Id + "\n" + binding.Key;
            if (!_objects.TryGetValue(id, out Batch batch))
                _objects[id] = batch = new Batch { Objects = (IObjectModule)target.Module, Key = binding.Key };
            if (target.Param == null) batch.On = (string)value;
            else batch.Values[target.Param] = value;
        }
        // Called in the plugin's LateUpdate after Timeline's Update interpolation. Multiple tracks
        // on the same object are pulled/pushed together without changing UI selection.
        public static void Flush(RenderContext context)
        {
            _changed.Clear();
            foreach (var pair in _globals)
            {
                try
                {
                    if (Equals(TimelineValue.Get(pair.Key.Param), pair.Value)) continue;
                    TimelineValue.Set(pair.Key.Param, pair.Value);
                    _changed.Add(pair.Key.Module);
                }
                catch (Exception e) { Warn(pair.Key.Id, e.Message); }
            }
            _globals.Clear();
            foreach (Module module in _changed)
            {
                try { module.Dirty = false; module.Apply(context); }
                catch (Exception e) { Warn(module.Id, e.Message); }
            }
            foreach (var pair in _objects)
            {
                Batch batch = pair.Value;
                if (batch.Values.Count == 0 && batch.On == null)
                {
                    _idleObjects.Add(pair.Key);
                    _warnings.Remove(batch.Key);
                    continue;
                }
                try
                {
                    if (batch.Objects.TimelineHas(batch.Key)) batch.Objects.TimelineApply(batch.Key, batch.Values, batch.On);
                    else Warn(batch.Key, "target is missing; track retained until it is available.");
                }
                catch (Exception e) { Warn(batch.Key, e.Message); }
                finally { batch.Values.Clear(); batch.On = null; }
            }
            // Reuse batches during continuous playback, release them on the first idle frame.
            // Otherwise every object ever animated stays in this cache until a scene change.
            foreach (string key in _idleObjects) _objects.Remove(key);
            _idleObjects.Clear();
        }
        public static void SceneChanging()
        {
            _globals.Clear(); _objects.Clear(); _idleObjects.Clear(); _warnings.Clear(); _selectedKey = null; _selected = null;
        }
    }
}
