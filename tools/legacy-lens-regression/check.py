"""Run the actual import readers and DOF FloatParam declarations without Unity."""
from pathlib import Path
import re, subprocess, tempfile, sys
root = Path(__file__).resolve().parents[2]
def read(name): return (root / name).read_text(encoding="utf-8-sig")
def block(source, marker):
    start = source.index(marker); opening = source.index("{", start); depth = 1; end = opening + 1
    while depth:
        if source[end] == "{": depth += 1
        elif source[end] == "}": depth -= 1
        end += 1
    return source[start:end]
imp = read("src/HS2PostProcessing/Core/GraphicsImport.cs")
dof = read("src/HS2PostProcessing/Modules/DepthOfField.cs")
param = read("src/HS2PostProcessing/Core/Param.cs")
rounded = re.search(r'b.Bool\("Rounded", (.*)\);', imp).group(1)
checks = []
for key, value in [("FocalLength",600), ("FocalLength",1600), ("Aperture",57.976257), ("FocusDistance",1000), ("Radius",0.8093525), ("Samples",4)]:
    expression = re.search(r'new FloatParam\("'+key+r'"(?:[^"()]|"(?:\\.|[^"\\])*")*\)', dof).group(0)
    checks.append('{ var p = '+expression+'; p.Read("'+str(value)+'"); Check(Math.Abs(p.Value - '+str(value)+'f) < 0.0001f, "'+key+' preserves '+str(value)+'"); }')
for filename, key, value in [("Skin.cs","SDitherScale",0.1), ("Bloom.cs","Threshold",10), ("Lens.cs","Intensity",5)]:
    module = read("src/HS2PostProcessing/Modules/" + filename)
    expression = re.search(r'new FloatParam\("'+key+r'"(?:[^"()]|"(?:\\.|[^"\\])*")*\)', module).group(0)
    checks.append('{ var p = '+expression+'; p.Read("'+str(value)+'"); Check(Math.Abs(p.Value - '+str(value)+'f) < 0.0001f, "'+filename+' '+key+' preserves '+str(value)+'"); }')
samples = re.search(r'b.Float\("Samples", (Get\(adv, "sampleCount"\)[^;]+)\);', imp).group(1)
checks.append('var adv = new Dictionary<object,object>(); _volume.Add(adv); Check(Convert.ToSingle('+samples+') == 128f, "Advanced DOF missing samples defaults 128");')
checks.append('adv["sampleCount"] = new Dictionary<object,object>{{"value",512},{"overrideState",false}}; Check(Convert.ToSingle('+samples+') == 128f, "Advanced DOF inactive override defaults 128");')
checks.append('((Dictionary<object,object>)adv["sampleCount"])["overrideState"] = true; Check(Convert.ToSingle('+samples+') == 512f, "Advanced DOF explicit samples retained");')
checks.append("""
var pp = new Dictionary<object,object>(); var effect = new Dictionary<object,object>();
_root = new Dictionary<object,object>{{"pp",pp}}; pp["Effect"] = effect;
Check(ReferenceEquals(Get(Get(_root,"pp"),"Effect"),effect),"nested PP map recognized");
var flag = new Dictionary<object,object>{{"value",true},{"overrideState",false}};
effect["flag"] = flag;
Check(Get(effect,"flag")==null,"stale true uses effect default");
flag["value"]=false;
Check(Get(effect,"flag")==null,"stale false uses effect default");
flag["overrideState"]=true;
Check((bool)Get(effect,"flag")==false,"explicit false retained");
flag["value"]=true;
Check((bool)Get(effect,"flag"),"explicit true retained");
flag["overrideState"]=false;
effect["enabled"]=flag;
Check((bool)Get(effect,"enabled")==false,"inactive enabled override stays off");
var custom = new Dictionary<object,object>{{"flag",flag}};
Check((bool)Get(custom,"flag"),"non-PP custom setting keeps raw value");
effect["raw"]=true;
Check((bool)Get(effect,"raw"),"unwrapped texture/state flag unchanged");
""")
source = """using System; using System.Collections.Generic; using System.Globalization; using UnityEngine;
namespace UnityEngine { public struct Color {} public static class Mathf { public static float Clamp(float v,float lo,float hi)=>Math.Min(hi,Math.Max(lo,v)); } }
abstract class Param { protected Param(string k,string l,string t){} protected void RaiseChanged(){} public abstract bool IsDefault {get;} public abstract void Reset(); public abstract string Write(); public abstract void Read(string s); }
""" + block(param, "internal sealed class FloatParam") + """
class Program {
static HashSet<object> _volume = new HashSet<object>(); static object _root;
static int passed; static void Check(bool ok,string label){if(!ok)throw new Exception(label);passed++;}
""" + block(imp,"private static object Get(") + block(imp,"private static object Set(") + """
static void Main() {
var vig = new Dictionary<object,object>(); _volume.Add(vig);
var wrapped = new Dictionary<object,object>{{"value",true},{"overrideState",false}}; vig["rounded"]=wrapped;
""" + 'Check((bool)('+rounded+') == false, "scene stale Rounded true ignored");' + """
wrapped["overrideState"]=true;
""" + 'Check((bool)('+rounded+') == true, "explicit Rounded true retained");' + """
wrapped["value"]=false;
""" + 'Check((bool)('+rounded+') == false, "explicit Rounded false retained");' + """
vig.Clear();
""" + 'Check((bool)('+rounded+') == false, "missing Rounded defaults false");' + "\n".join(checks) + """
Console.WriteLine("PASS: "+passed+" legacy import checks"); }}
"""
with tempfile.TemporaryDirectory(prefix="graphics-lens-") as folder:
    directory=Path(folder)
    (directory/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>')
    (directory/"Program.cs").write_text(source,encoding="utf-8")
    subprocess.run([sys.argv[1] if len(sys.argv)>1 else "dotnet","run","--project",str(directory/"Test.csproj"),"-c","Release"],check=True)
