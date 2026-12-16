"""Run the production fog blits against a model of the bundled shader blend state.
No GPU/Unity runtime: verifies destination lifetime, HDR and alpha preservation.
"""
from pathlib import Path
import hashlib, subprocess, sys, tempfile
root = Path(__file__).resolve().parents[2]
bundle = root / "src/HS2PostProcessing/Resources/Graphics/ultrafog.unity3d"
# Inspected compiled pass: RGB One/SrcAlpha, alpha Zero/One.
assert hashlib.sha256(bundle.read_bytes()).hexdigest() == "1224e1a7e58a5ca6f29c39f1f256b66ace7b6b1dd35881b7b1e974beee329ba6", "Reinspect blend state if the fog bundle changes"
s = (root / "src/HS2PostProcessing/Modules/AtmosphericFog.cs").read_text(encoding="utf-8-sig")
start = s.index("            context.command.BlitFullscreenTriangle(")
blits = s[start:s.index("\n        }", start)]
source = r'''using System;
namespace UnityEngine.Rendering { enum RenderBufferLoadAction { DontCare, Load } }
class SheetFactory { public object Get(object shader) => shader; }
class Context {
 public int source=0, destination=1;
 public SheetFactory propertySheets = new SheetFactory();
 public Commands command = new Commands();
}
class Commands {
 public double[][] targets = { new double[4], new double[4] };
 public double[] fog; public int copies, blends;
 public void BlitFullscreenTriangle(int source, int destination) {
  copies++; targets[destination]=(double[])targets[source].Clone();
 }
 public void BlitFullscreenTriangle(int source, int destination, object sheet, int pass,
  UnityEngine.Rendering.RenderBufferLoadAction load=UnityEngine.Rendering.RenderBufferLoadAction.DontCare) {
  blends++;
  if(load != UnityEngine.Rendering.RenderBufferLoadAction.Load) targets[destination]=new[]{double.NaN,double.NaN,double.NaN,double.NaN};
  for(int i=0;i<3;i++) targets[destination][i]=fog[i]+targets[destination][i]*fog[3];
 }
}
class Program {
 static void Render(Context context) { object shader=new object();
''' + blits + r'''
 }
 static void Main() {
  int checks=0;
  // Standard/Stochastic/HDR reflection outputs, with unrelated destination contents.
  foreach(var scene in new[]{new[]{0.2,0.6,0.9,0.4},new[]{16.0,2.0,8.0,1.0}})
  foreach(var fog in new[]{new[]{0.0,0.0,0.0,1.0},new[]{0.1,0.2,0.3,0.5},new[]{1.0,2.0,3.0,0.0}})
  foreach(var stale in new[]{new[]{90.0,0.0,75.0,0.0},new[]{double.NaN,double.NaN,double.NaN,double.NaN}}) {
   var c=new Context();c.command.targets[0]=(double[])scene.Clone();c.command.targets[1]=stale;c.command.fog=fog;
   Render(c);
   for(int i=0;i<4;i++) {
    double expected=i==3?scene[i]:fog[i]+scene[i]*fog[3];
    double actual=c.command.targets[1][i];
    if(double.IsNaN(actual)||Math.Abs(actual-expected)>1e-9) throw new Exception("Fog lost current scene/HDR/alpha");
    if(c.command.targets[0][i]!=scene[i]) throw new Exception("Modified input");
   }
   if(c.command.copies!=1||c.command.blends!=1) throw new Exception("Unexpected passes");
   checks++;
  }
  Console.WriteLine("PASS: "+checks+" fog compositing cases (command/blend model, not GPU)");
 }
}
'''
with tempfile.TemporaryDirectory(prefix="fog-check-") as folder:
 d=Path(folder)
 (d/"Program.cs").write_text(source,encoding="utf-8")
 (d/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
 subprocess.run([sys.argv[1] if len(sys.argv)>1 else "dotnet","run","--project",str(d/"Test.csproj"),"-c","Release","-p:UseSharedCompilation=false"],check=True)
