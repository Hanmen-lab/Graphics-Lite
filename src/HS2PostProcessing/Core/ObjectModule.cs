using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>What the window and presets need of a module that lists objects of the scene.</summary>
    internal interface IObjectModule
    {
        /// <summary>Re-lists the objects; cheap enough to call twice a second.</summary>
        void Refresh();
        int ObjectCount { get; }
        string ObjectName(int index);
        /// <summary>Whether the row gets an on/off switch; some objects have nothing to switch.</summary>
        bool ObjectHasOn(int index);
        bool ObjectOn(int index);
        void SetObjectOn(int index, bool on);
        int SelectedIndex { get; set; }
        /// <summary>Selects the object in the host's own workspace (Studio's tree) too, when it has one. No-op otherwise.</summary>
        void SelectInStudio(int index);
        /// <summary>The Studio folder this object sits in, or null for none; consecutive equal names group in the list.</summary>
        string FolderOf(int index);
        /// <summary>Changes whenever the list does, so the window knows to redraw it.</summary>
        int ListVersion { get; }
        /// <summary>Buttons under the list: all on, all off, add one.</summary>
        IReadOnlyList<ModuleAction> ListActions { get; }
        /// <summary>What the list says when it is empty.</summary>
        string EmptyText { get; }

        string TimelineKey(int index);
        bool TimelineHas(string key);
        object TimelineRead(string key, Param param);
        void TimelineApply(string key, IReadOnlyDictionary<Param, object> values, string on);

        void WriteObjects(StringBuilder b);
        /// <summary>A text is about to be read: the objects it names are matched afresh.</summary>
        void BeginRead();
        void ReadObject(string key, IList<KeyValuePair<string, string>> values);
    }

    /// <summary>
    /// A module whose settings belong to objects of the scene - lights, reflection probes - rather
    /// than to the look as a whole.
    ///
    /// It lists the objects, and the window shows the list over the module's per-object params
    /// (<see cref="ParamExtensions.Each"/>). Those params always hold the selected object's values:
    /// selecting one reads them from it, they are re-read twice a second so a change made elsewhere
    /// (Studio's own light panel) shows, and editing one writes them back. Params not marked per
    /// object are the module's own, as in any module.
    ///
    /// A preset or scene stores every listed object in a section of its own, "[Id @ key]", keyed so
    /// the same object is found again: a Studio object by its Studio key, anything else by its path
    /// in the scene. Objects the text does not mention are left as they are.
    /// </summary>
    internal abstract class ObjectModule<T> : Module, IObjectModule where T : class
    {
        private readonly List<T> _objects = new List<T>();
        private readonly List<ModuleAction> _listActions = new List<ModuleAction>();
        private T _selected;
        private int _version;
        private string _signature = "";
        private float _pulledAt;

        protected abstract IEnumerable<T> FindObjects();
        protected abstract string KeyOf(T obj);
        protected abstract string NameOf(T obj);
        protected abstract bool IsAlive(T obj);
        protected abstract bool GetOn(T obj);
        protected abstract void SetOn(T obj, bool on);
        /// <summary>Whether the object gets an on/off switch in the list; everything does, by default.</summary>
        protected virtual bool HasOn(T obj) { return true; }
        /// <summary>The object's values into the per-object params.</summary>
        protected abstract void Pull(T obj);
        /// <summary>The per-object params onto the object.</summary>
        protected abstract void Push(T obj);

        /// <summary>An object a preset or scene names that is not in the scene yet, made on demand; null for none.</summary>
        protected virtual T Create(string key) { return null; }

        /// <summary>
        /// As <see cref="Create"/>, for a section whose own key found nothing, by its Studio key
        /// fallback (<paramref name="alt"/>); null for none.
        /// </summary>
        protected virtual T CreateFallback(string key, string alt) { return null; }

        /// <summary>The module's own values, applied whether or not anything is selected.</summary>
        protected virtual void ApplyModule(RenderContext context) { }

        public virtual string EmptyText => "Nothing in the scene.";

        public T Selected
        {
            get { return _selected != null && IsAlive(_selected) ? _selected : null; }
            set
            {
                if (EqualityComparer<T>.Default.Equals(_selected, value))
                    return;
                _selected = value;
                if (value != null)
                {
                    // Reading a selection is not an edit. Preserve pending module work, but do
                    // not schedule Push just because the new object's values differ in the UI.
                    bool dirty = Dirty;
                    try { Pull(value); }
                    finally { Dirty = dirty; }
                }
            }
        }

        protected IReadOnlyList<T> Objects => _objects;

        protected void AddListAction(string label, Action run, string tooltip = null)
        {
            _listActions.Add(new ModuleAction { Label = label, Run = run, Tooltip = tooltip });
        }

        public IReadOnlyList<ModuleAction> ListActions => _listActions;

        public void Refresh()
        {
            _objects.Clear();
            foreach (T o in FindObjects())
                if (o != null && IsAlive(o))
                    _objects.Add(o);
            // The folder is part of it: a light moved into another folder changes the list's headers.
            string signature = string.Join("\n", _objects.Select((o, i) => KeyOf(o) + "|" + NameOf(o) + "|" + FolderOf(i)).ToArray());
            if (signature != _signature)
            {
                _signature = signature;
                ++_version;
            }
            if (_selected != null && _objects.Contains(_selected) == false)
                Selected = null;
            else if (_selected == null && _objects.Count == 1)
                Selected = _objects[0];
        }

        public int ObjectCount => _objects.Count;
        private bool ValidIndex(int index) => index >= 0 && index < _objects.Count && IsAlive(_objects[index]);
        public string ObjectName(int index) { return ValidIndex(index) ? NameOf(_objects[index]) : ""; }
        public bool ObjectHasOn(int index) { return ValidIndex(index) && HasOn(_objects[index]); }
        public bool ObjectOn(int index) { return ValidIndex(index) && GetOn(_objects[index]); }

        public void SetObjectOn(int index, bool on)
        {
            if (ValidIndex(index) == false)
                return;
            SetOn(_objects[index], on);
            // On/off is live row state, not a structural change. Invalidating all rows here
            // briefly made every guarded ObjectOn read false before the UI rebuilt the page.
        }

        public int SelectedIndex
        {
            get { return _selected == null ? -1 : _objects.IndexOf(_selected); }
            set { Selected = value >= 0 && value < _objects.Count ? _objects[value] : null; }
        }

        public virtual void SelectInStudio(int index) { }

        public virtual string FolderOf(int index) { return null; }

        public int ListVersion => _version;

        public sealed override void Apply(RenderContext context)
        {
            ApplyModule(context);
            T selected = Selected;
            if (selected != null)
                Push(selected);
        }

        public override void Update(RenderContext context)
        {
            RetryPending();
            // Follow changes made elsewhere while nothing here is being edited.
            if (Dirty == false && Time.unscaledTime - _pulledAt > 0.5f)
            {
                _pulledAt = Time.unscaledTime;
                T selected = Selected;
                if (selected != null)
                {
                    Pull(selected);
                    Dirty = false;   // what was just read needs no writing back
                }
            }
        }

        // Resolve a track by stable scene key, never by current selection/list index.
        private readonly Dictionary<string, T> _timelineObjects = new Dictionary<string, T>();
        private float _timelineRefreshAt = -1f;
        private Param[] _timelineParams;
        private object[] _timelineSaved;
        protected override void OnLookReset()
        {
            _timelineObjects.Clear();
            _timelineRefreshAt = -1f;
        }
        public string TimelineKey(int index)
        {
            if (!ValidIndex(index)) return null;
            string key = KeyOf(_objects[index]);
            _timelineObjects[key] = _objects[index];
            return key;
        }
        private T TimelineFind(string key)
        {
            if (key == null) return null;
            if (_timelineObjects.TryGetValue(key, out T found) && IsAlive(found)) return found;
            if (Time.unscaledTime >= _timelineRefreshAt)
            {
                _timelineRefreshAt = Time.unscaledTime + 0.5f;
                Refresh();
                _timelineObjects.Clear();
                foreach (T obj in _objects) _timelineObjects[KeyOf(obj)] = obj;
            }
            return _timelineObjects.TryGetValue(key, out found) && IsAlive(found) ? found : null;
        }
        public bool TimelineHas(string key) => TimelineFind(key) != null;
        private void SaveTimelineParams()
        {
            if (_timelineParams == null)
            {
                _timelineParams = Params.Where(p => p.PerObject).ToArray();
                _timelineSaved = new object[_timelineParams.Length];
            }
            for (int i = 0; i < _timelineParams.Length; i++)
                _timelineSaved[i] = TimelineValue.Get(_timelineParams[i]);
        }
        private void RestoreTimelineParams()
        {
            for (int i = 0; i < _timelineParams.Length; i++)
                TimelineValue.Set(_timelineParams[i], _timelineSaved[i]);
        }
        public object TimelineRead(string key, Param param)
        {
            T target = TimelineFind(key);
            if (target == null) throw new InvalidOperationException("Timeline target is missing: " + key);
            if (param == null) return GetOn(target) ? "true" : "false";
            bool dirty = Dirty;
            SaveTimelineParams();
            try { Pull(target); return TimelineValue.Get(param); }
            finally { RestoreTimelineParams(); Dirty = dirty; }
        }
        public void TimelineApply(string key, IReadOnlyDictionary<Param, object> values, string on)
        {
            T target = TimelineFind(key);
            if (target == null) return;
            bool dirty = Dirty;
            bool selected = EqualityComparer<T>.Default.Equals(target, Selected);
            SaveTimelineParams();
            try
            {
                if (values.Count > 0)
                {
                    Pull(target);
                    bool changed = false;
                    foreach (var pair in values)
                    {
                        if (Equals(TimelineValue.Get(pair.Key), pair.Value)) continue;
                        TimelineValue.Set(pair.Key, pair.Value);
                        changed = true;
                    }
                    if (changed) Push(target);
                }
                if (on != null && GetOn(target) != (on == "true")) SetOn(target, on == "true");
            }
            finally
            {
                if (!selected) RestoreTimelineParams();
                Dirty = dirty;
            }
        }

        #region Presets
        public void WriteObjects(StringBuilder b)
        {
            Refresh();
            T selected = Selected;
            foreach (T o in _objects)
            {
                Pull(o);
                b.AppendLine();
                b.Append('[').Append(Id).Append(" @ ").Append(KeyOf(o)).AppendLine("]");
                b.Append("On = ").AppendLine(GetOn(o) ? "true" : "false");
                foreach (Param p in Params)
                    if (p.PerObject)
                        b.Append(p.Key).Append(" = ").AppendLine(p.Write());
            }
            if (selected != null)
                Pull(selected);
            Dirty = false;
        }

        private readonly HashSet<T> _read = new HashSet<T>();

        /// <summary>
        /// Sections whose object was not there yet. A Studio map loads after the scene's data is
        /// read, so its lights appear a few seconds later; their sections wait for them a while.
        /// </summary>
        private readonly List<Pending> _pending = new List<Pending>();
        private float _retryAt;

        private sealed class Pending
        {
            public string Key;
            public string Alt;
            public List<KeyValuePair<string, string>> Values;
            public float Until;
        }

        public void BeginRead()
        {
            _read.Clear();
            _pending.Clear();
        }

        /// <summary>
        /// A section converted from a Graphics scene can carry the light's Studio key under "StudioKey":
        /// Graphics stored a Studio light's dicKey in its record's LightId, and the first Studio object's
        /// dicKey is 0 - indistinguishable from a map light's 0 - so such a record is keyed by the light's
        /// path, which a Studio light never answers to (its key is "studio N"). The path is tried first:
        /// a map light's record never reaches the fallback, so its 0 cannot claim a Studio object. Modules
        /// whose objects have no Studio keys simply never match it.
        /// </summary>
        private static string Fallback(string key, IList<KeyValuePair<string, string>> values)
        {
            if (key == null || key.StartsWith("studio ", StringComparison.Ordinal))
                return null;
            foreach (KeyValuePair<string, string> kv in values)
                if (string.Equals(kv.Key, "StudioKey", StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            return null;
        }

        private T MatchEither(string key, string alt)
        {
            T target = Match(key);
            if (target != null || alt == null)
                return target;
            // The Studio key is only the record's own object when that object is at the record's
            // path (Graphics matched dicKey AND path first). A map light's record carries "studio 0"
            // as well, and its light can still be on its way: without this it claimed Studio object 0,
            // and the map light it belonged to never got it.
            target = Match(alt, peek: true);
            if (target == null || FallbackFits(target, key) == false)
                return null;
            _read.Add(target);
            return target;
        }

        /// <summary>
        /// Whether an object found by a section's Studio key fallback is the one at the section's own
        /// key (a scene path). Modules that cannot tell accept it.
        /// </summary>
        protected virtual bool FallbackFits(T target, string key) { return true; }

        private void RetryPending()
        {
            if (_pending.Count == 0 || Time.unscaledTime < _retryAt)
                return;
            _retryAt = Time.unscaledTime + 0.5f;
            Refresh();
            for (int i = 0; i < _pending.Count; ++i)
            {
                Pending p = _pending[i];
                T target = MatchEither(p.Key, p.Alt);
                if (target != null)
                    Read(target, p.Values);
                if (target == null && Time.unscaledTime > p.Until)
                {
                    string leaf = p.Key.Substring(p.Key.LastIndexOf('/') + 1);
                    Plugin.Logger.LogDebug(Id + ": nothing found for '" + p.Key + "'"
                        + (p.Alt != null ? " (nor '" + p.Alt + "')" : "") + ". Same name: "
                        + string.Join(" | ", _objects.Select(KeyOf).Where(k => k.EndsWith("/" + leaf) || k == leaf).Take(3).ToArray()));
                }
                if (target != null || Time.unscaledTime > p.Until)
                    _pending.RemoveAt(i--);
            }
        }

        private T Match(string key, bool peek = false)
        {
            // Graphics keyed objects by their path alone, so every copy of a map's candle has the same
            // key, once per copy: each goes to the next copy of that path not read yet (the first copy
            // has no number, so even an exact match must not be one read already).
            T target = _objects.FirstOrDefault(o => _read.Contains(o) == false && KeyOf(o) == key);
            if (target == null && key != null && key.IndexOf('#') < 0)
                target = _objects.FirstOrDefault(o => _read.Contains(o) == false && ScenePath.Unnumbered(KeyOf(o)) == key);
            if (target == null)
                target = _objects.FirstOrDefault(o => KeyOf(o) == key);
            if (target != null && peek == false)
                _read.Add(target);
            return target;
        }

        public void ReadObject(string key, IList<KeyValuePair<string, string>> values)
        {
            Refresh();
            string alt = Fallback(key, values);
            T target = MatchEither(key, alt);
            if (target == null)
            {
                target = Create(key);
                if (target == null && alt != null)
                    target = CreateFallback(key, alt);
                if (target == null)
                {
                    _pending.Add(new Pending { Key = key, Alt = alt, Values = new List<KeyValuePair<string, string>>(values), Until = Time.unscaledTime + 30f });
                    return;
                }
                Refresh();
            }
            Read(target, values);
        }

        private void Read(T target, IList<KeyValuePair<string, string>> values)
        {
            T selected = Selected;
            Pull(target);
            Dictionary<string, Param> byKey = Params.Where(p => p.PerObject).ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in values)
            {
                Param p;
                if (string.Equals(kv.Key, "On", StringComparison.OrdinalIgnoreCase))
                    SetOn(target, kv.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase));
                else if (byKey.TryGetValue(kv.Key, out p))
                    p.Read(kv.Value);
            }
            Push(target);
            if (selected != null)
                Pull(selected);
            Dirty = false;
            ++_version;
        }
        #endregion
    }
}
