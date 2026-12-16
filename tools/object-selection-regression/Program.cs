using System;
using System.Collections.Generic;
using HS2PostProcessing.Core;

var m = new TestModule();
m.Refresh();
int version = m.ListVersion;
m.Dirty = false;
m.SelectedIndex = 0;
Check(m.Reads == 1 && !m.Dirty && m.ListVersion == version, "selection reads without dirtying module or list structure");
m.SelectedIndex = 0;
Check(m.Reads == 1, "same selection is a no-op");
m.SelectedIndex = 1;
Check(m.Reads == 2 && !m.Dirty && m.SelectedIndex == 1, "switch selection");
m.Dirty = true;
m.SelectedIndex = 0;
Check(m.Dirty, "preserve existing pending module work");
m.SelectedIndex = -1;
Check(m.SelectedIndex == -1 && m.ListVersion == version, "clear selection without rebuilding list");
m.SetObjectOn(0, false);
Check(!m.ObjectOn(0) && m.ObjectOn(1) && m.ListVersion == version, "toggling one object keeps other rows valid");
m.Refresh();
Check(m.ListVersion == version && !m.ObjectOn(0), "refresh after toggle does not invalidate rows");
m.Off.Add("b"); m.Refresh();
Check(!m.ObjectOn(1) && m.ListVersion == version, "external on/off change keeps structure stable");
m.Items.RemoveAt(1);
m.Refresh();
Check(m.ListVersion > version, "structural list changes still invalidate");
m.Items.Clear();
m.Refresh();
Check(!m.ObjectOn(0) && !m.ObjectOn(-1) && m.ObjectName(0) == "", "stale/negative reads after removal");
int writes = m.Writes;
int removedVersion = m.ListVersion;
m.SetObjectOn(0, true);
m.SetObjectOn(-1, true);
Check(m.Writes == writes && m.ListVersion == removedVersion, "stale writes are ignored");
m.Items.Add("replacement");
m.Refresh();
Check(m.ListVersion != removedVersion && m.ObjectOn(0), "replacement invalidates old UI generation");
Console.WriteLine("PASS: 12 object selection regression checks");
static void Check(bool value, string message) { if (!value) throw new Exception(message); }
class TestModule : ObjectModule<string>
{
    public List<string> Items = new List<string> { "a", "b" };
    public int Reads, Writes;
    public HashSet<string> Off = new HashSet<string>();
    protected override IEnumerable<string> FindObjects() => Items;
    protected override string KeyOf(string obj) => obj;
    protected override string NameOf(string obj) => obj;
    protected override bool IsAlive(string obj) => true;
    protected override bool GetOn(string obj) => !Off.Contains(obj);
    protected override void SetOn(string obj, bool on) { Writes++; if (on) Off.Remove(obj); else Off.Add(obj); }
    protected override void Pull(string obj) { Reads++; Dirty = true; }
    protected override void Push(string obj) { }
}
namespace UnityEngine { public static class Time { public static float unscaledTime => 0; } }
namespace HS2PostProcessing.Core
{
    internal class RenderContext { }
    internal class ModuleAction { public string Label, Tooltip; public Action Run; }
    internal class Param
    {
        public bool PerObject = true;
        public string Key = "value";
        public string Write() => "1";
        public void Read(string value) { }
    }
    internal class Module
    {
        public string Id => "Test";
        public bool Dirty { get; set; }
        public List<Param> Params = new List<Param>();
        protected virtual void OnLookReset() { }
        public virtual void Apply(RenderContext context) { }
        public virtual void Update(RenderContext context) { }
    }
    internal class Plugin { public static Log Logger = new Log(); }
    internal class Log { public void LogDebug(string message) { } }
}

namespace HS2PostProcessing.Core
{
    internal static class TimelineValue
    {
        public static object Get(Param p) => p.Write();
        public static void Set(Param p, object value) => p.Read((string)value);
    }
}
