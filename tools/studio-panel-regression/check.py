from pathlib import Path
import tempfile, subprocess, sys
root=Path(__file__).resolve().parents[2]
s=(root/"src/HS2PostProcessing/Core/StudioPanelHook.cs").read_text(encoding="utf-8-sig")
def method(marker):
 start=s.index(marker); i=s.index("{",start)+1; depth=1
 while depth:
  depth+=(s[i]=="{")-(s[i]=="}");i+=1
 return s[start:i]
source=r'''using System; using System.Collections.Generic;
class Mathf {public static float Max(float a,float b)=>Math.Max(a,b);public static float Ceil(float v)=>(float)Math.Ceiling(v);public static float Clamp(float v,float a,float b)=>Math.Min(b,Math.Max(a,v));}
class InputField {public string text;}
class OCILight {public Info lightInfo=new Info();public int Writes;public bool SetIntensity(float v,bool unused){Writes++;lightInfo.intensity=v;return true;}} class Info {public float intensity;}
class Slider {
 float max=1000,v; public Action<float> Changed;
 public float maxValue {get=>max;set{max=value;this.value=v;}}
 public float value {get=>v;set{float n=Mathf.Clamp(value,0,max);if(n==v)return;v=n;Changed?.Invoke(n);}}
}
class Panel {public Slider Slider=new Slider();public OCILight Light=new OCILight();public InputField Field=new InputField();public bool Updating;}
class Program {
 const float Min=0,Max=1000,DefaultSliderMax=8;static readonly HashSet<object> Syncing=new HashSet<object>();
 static Slider SliderOf(object p)=>((Panel)p).Slider;static OCILight LightOf(object p)=>((Panel)p).Light;static InputField FieldOf(object p)=>((Panel)p).Field;static bool Updating(object p)=>((Panel)p).Updating;
'''+method("private static void SyncIntensitySlider(")+method("private static bool OnValueChangeIntensity(")+method("private static bool OnEndEditIntensity(")+r'''
 static int passed;static void Check(bool ok,string label){if(!ok)throw new Exception(label);passed++;}
 static void Main(){
 var p=new Panel();p.Slider.Changed=v=>OnValueChangeIntensity(p,v);
 p.Light.lightInfo.intensity=4;SyncIntensitySlider(p);
 Check(p.Slider.maxValue==8&&p.Slider.value==4&&p.Light.Writes==0,"normal light uses 0..8 without feedback writes");
 p.Light.lightInfo.intensity=600;SyncIntensitySlider(p);
 Check(p.Slider.maxValue==600&&p.Slider.value==600&&p.Light.Writes==0,"high scene intensity retained");
 p.Light.lightInfo.intensity=2;SyncIntensitySlider(p);
 Check(p.Slider.maxValue==8&&p.Slider.value==2&&p.Light.Writes==0,"selecting ordinary light restores 0..8 without clamping scene data");
 OnEndEditIntensity(p,"250");Check(p.Light.lightInfo.intensity==250&&p.Slider.maxValue==250&&p.Light.Writes==1,"typed high intensity writes once and expands");
 OnEndEditIntensity(p,"3");Check(p.Light.lightInfo.intensity==3&&p.Slider.maxValue==8&&p.Light.Writes==2,"typed ordinary intensity restores range");
 p.Updating=true;OnValueChangeIntensity(p,8);OnEndEditIntensity(p,"9");Check(p.Light.Writes==2,"panel readback cannot write intensity");
 p.Updating=false;p.Slider.value=5;Check(p.Light.lightInfo.intensity==5&&p.Light.Writes==3,"slider still edits light");
 Console.WriteLine("PASS: "+passed+" Studio intensity checks");}}
'''
with tempfile.TemporaryDirectory(prefix="studio-intensity-") as folder:
 d=Path(folder);(d/"Program.cs").write_text(source,encoding="utf-8")
 (d/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
 subprocess.run([sys.argv[1] if len(sys.argv)>1 else "dotnet","run","--project",str(d/"Test.csproj"),"-c","Release"],check=True)
