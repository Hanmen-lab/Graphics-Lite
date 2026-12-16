"""Exercise production NGSS uninstall and Hanmen/HSSSS shader selection with API stubs."""
from pathlib import Path
import tempfile, subprocess, sys
root=Path(__file__).resolve().parents[2]
s=(root/"src/HS2PostProcessing/Modules/Ngss.cs").read_text(encoding="utf-8-sig")
def method(marker):
 start=s.index(marker); i=s.index("{",start)+1; depth=1
 while depth:
  depth+=(s[i]=="{")-(s[i]=="}"); i+=1
 return s[start:i]
source=r'''using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering; using HS2PostProcessing.Core;
namespace UnityEngine {
 public class Shader {
  public string name; public bool isSupported=true; public static bool Missing;
  public static HashSet<string> Keywords=new HashSet<string>(); public static Dictionary<string,int> Ints=new Dictionary<string,int>();
  public static Shader Find(string name)=>Missing?null:new Shader{name=name};
  public static void EnableKeyword(string n)=>Keywords.Add(n);public static void DisableKeyword(string n)=>Keywords.Remove(n);
  public static void SetGlobalInt(string n,int v)=>Ints[n]=v;public static void SetGlobalFloat(string n,float v){}
 }
 public enum LightShadows {None,Hard,Soft} public class Light {public LightShadows shadows;}
}
namespace UnityEngine.Rendering {
 public enum BuiltinShaderType {ScreenSpaceShadows,DeferredShading} public enum BuiltinShaderMode {UseBuiltin,UseCustom}
 public static class GraphicsSettings {
  public static Dictionary<BuiltinShaderType,Shader> Shaders=new Dictionary<BuiltinShaderType,Shader>();
  public static Dictionary<BuiltinShaderType,BuiltinShaderMode> Modes=new Dictionary<BuiltinShaderType,BuiltinShaderMode>();
  public static void SetCustomShader(BuiltinShaderType t,Shader s)=>Shaders[t]=s;
  public static void SetShaderMode(BuiltinShaderType t,BuiltinShaderMode m)=>Modes[t]=m;
 }
}
namespace HS2PostProcessing.Core {
 static class Bundles {public static T Load<T>(string b,string p,bool required=true) where T:class=>new Shader{name=p} as T;}
 static class Plugin {public static Log Logger=new Log();} class Log {public void LogWarning(string s){}}
}
class Program {
 bool _installed; readonly Dictionary<Light,LightShadows> _hardened=new Dictionary<Light,LightShadows>();
'''+method("private void Uninstall()")+method("private static void Keyword(")+r'''
 static int passed; static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;}
 static void Main(){
  HanmenSkin.Hssss=true; HanmenSkin.Ngss=true;
  Check(GraphicsSettings.Shaders[BuiltinShaderType.DeferredShading].name=="Assets/HSSSS/NGSS/Shaders/Hidden/InternalDeferredShadingNGSS.shader","HSSSS on selects NGSS variant");
  var p=new Program{_installed=true};var hard=new Light{shadows=LightShadows.Soft};var userChanged=new Light{shadows=LightShadows.None};
  p._hardened[hard]=LightShadows.Hard;p._hardened[userChanged]=LightShadows.Hard;
  foreach(var keyword in new[]{"NGSS_USE_RECEIVER_PLANE_BIAS","NGSS_PCSS_FILTER_DIR","NGSS_USE_CASCADE_BLENDING"})Shader.EnableKeyword(keyword);
  p.Uninstall();
  Check(GraphicsSettings.Shaders[BuiltinShaderType.ScreenSpaceShadows]==null && GraphicsSettings.Modes[BuiltinShaderType.ScreenSpaceShadows]==BuiltinShaderMode.UseBuiltin,"Unity shadow collector replaces NGSS");
  Check(Shader.Keywords.Count==0&&Shader.Ints["NGSS_DENOISER_ITERATIONS"]==0,"NGSS keywords and denoiser cleared");
  Check(GraphicsSettings.Shaders[BuiltinShaderType.DeferredShading].name.EndsWith("/InternalDeferredShading.shader"),"HSSSS retained without NGSS");
  Check(hard.shadows==LightShadows.Hard&&userChanged.shadows==LightShadows.None&&p._hardened.Count==0,"restore forced-soft lights, preserve user changes");
  p.Uninstall();Check(!p._installed,"repeated uninstall safe");
  HanmenSkin.Hssss=false;HanmenSkin.Ngss=true;
  Check(GraphicsSettings.Shaders[BuiltinShaderType.DeferredShading].name.EndsWith("NGSS_DeferredShading.shader"),"without HSSSS selects NGSS deferred");
  p._installed=true;Shader.Missing=true;p.Uninstall();
  Check(GraphicsSettings.Shaders[BuiltinShaderType.ScreenSpaceShadows]==null&&GraphicsSettings.Modes[BuiltinShaderType.ScreenSpaceShadows]==BuiltinShaderMode.UseBuiltin,"missing Unity shader clears custom slot and falls back");
  Check(GraphicsSettings.Shaders[BuiltinShaderType.DeferredShading].name.EndsWith("Hanmen_DeferredShading.shader"),"without HSSSS restores Hanmen non-NGSS deferred");
  Console.WriteLine("PASS: "+passed+" NGSS lifecycle checks");
 }
}
'''
with tempfile.TemporaryDirectory(prefix="ngss-check-") as folder:
 d=Path(folder);(d/"Program.cs").write_text(source,encoding="utf-8")
 (d/"HanmenSkin.cs").write_text((root/"src/HS2PostProcessing/Core/HanmenSkin.cs").read_text(encoding="utf-8-sig"),encoding="utf-8")
 (d/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
 subprocess.run([sys.argv[1] if len(sys.argv)>1 else "dotnet","run","--project",str(d/"Test.csproj"),"-c","Release"],check=True)
