using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2PostProcessing.Core;

var lights = new ObjectModule { Id = "Lights" };
var sky = new Module { Id = "Sky" };
var bloom = new Module { Id = "Bloom" };
var modules = new Module[] { lights, sky, bloom };
sky.Value.Value = "kept";
foreach (var filter in GraphicsPresets.Filters)
    Plugin.Instance.PresetFilters[filter.Key] = new Entry { Value = true };
Plugin.Instance.PresetFilters["Load Preset Skybox"].Value = false;
string current = Preset.Write(modules, includeObjects: false);
Check(lights.Writes == 0 && !current.Contains(" @ "), "look snapshot skips scene enumeration");
const string incoming = "[Bloom]\nValue = loaded\n[Lights @ existing]\nValue = changed\n[Lights @ new]\nValue = new\n[Sky]\nValue = replaced\n";
Preset.Read(GraphicsPresets.ApplyFilters(incoming, current), modules, includeObjects: false);
Check(bloom.Value.Value == "loaded" && sky.Value.Value == "kept", "preset filters and look values");
Check(lights.Begins == 0 && lights.Reads == 0 && lights.ObjectValue == "scene", "look preserves existing and pending objects");
Check(!Preset.Reading, "read state cleared");
Preset.Read(incoming, modules);
Check(lights.Begins == 1 && lights.Reads == 2 && lights.ObjectValue == "new", "scene load still reads objects");
Check(Preset.Write(modules).Contains("[Lights @ existing]") && lights.Writes == 1, "scene save still writes objects");
string before = bloom.Value.Value;
Preset.ReadObjects(incoming, modules, key => key == "existing" ? "mapped" : null);
Check(lights.Reads == 3 && lights.LastKey == "mapped" && bloom.Value.Value == before, "scene import rekeys objects without resetting look");
var camera = new Module { Id = "Camera" };
camera.Value.Key = "Fov";
camera.Value.Value = "47";
camera.Value.Mirror = true;
var cameras = new Module[] { camera };
Preset.Read("[Camera]\nSetFov = true\nFov = 23\n", cameras);
Check(camera.Value.Value == "47", "legacy scene FOV cannot override live camera mirror");
Check(!Preset.Write(cameras).Contains("Fov ="), "live camera FOV is not serialized into looks");
Preset.Read("", cameras);
Check(camera.Value.Value == "47", "default look reset preserves camera mirror");
Console.WriteLine("PASS: 10 preset regression checks");
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

namespace HS2PostProcessing.Core
{
    internal class Param
    {
        public string Key = "Value", Value = "default";
        public bool PerObject, Mirror, Stated;
        public string Write() => Value;
        public void Read(string value) => Value = value;
    }
    internal class Module
    {
        public string Id;
        public bool InConfig;
        public Param Value = new Param();
        public IEnumerable<Param> AllParams() { yield return Value; }
        public void ResetLook() { if (!Value.Mirror && !Value.PerObject) Value.Value = "default"; }
    }
    internal interface IObjectModule
    {
        void WriteObjects(StringBuilder text);
        void BeginRead();
        void ReadObject(string key, List<KeyValuePair<string, string>> values);
    }
    internal class ObjectModule : Module, IObjectModule
    {
        public int Writes, Begins, Reads;
        public string ObjectValue = "scene", LastKey;
        public void WriteObjects(StringBuilder text) { Writes++; text.AppendLine("[Lights @ existing]\nValue = " + ObjectValue); }
        public void BeginRead() { Begins++; }
        public void ReadObject(string key, List<KeyValuePair<string, string>> values) { Reads++; LastKey = key; ObjectValue = values.Single().Value; }
    }
    internal class Entry { public bool Value; }
    internal class Plugin
    {
        public static Plugin Instance = new Plugin();
        public static Log Logger = new Log();
        public Dictionary<string, Entry> PresetFilters = new Dictionary<string, Entry>();
    }
    internal class Log { public void LogWarning(string message) => Console.WriteLine(message); }
    internal static class GraphicsImport { public static string ToPreset(byte[] bytes) => throw new NotSupportedException(); }
}
