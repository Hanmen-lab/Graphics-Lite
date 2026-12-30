using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using HS2PostProcessing.Core;
using KKAPI.Utilities;
using UnityEngine;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;}
XmlNode Node(string text){var doc=new XmlDocument();doc.LoadXml(text);return doc.DocumentElement;}
string Xml(Action<XmlTextWriter> action){var sw=new StringWriter();using(var writer=new XmlTextWriter(sw)){writer.WriteStartElement("key");action(writer);writer.WriteEndElement();}return sw.ToString();}
var global=new GlobalModule();var objects=new LightsModule();var config=new GlobalModule(true);
TimelineIntegration.Initialize(new Module[]{global,objects,config});
Check(!TimelineIntegration.Available&&TimelineCompatibility.Models.Count==0,"optional Timeline absent");
TimelineCompatibility.Installed=true;Time.unscaledTime=3;TimelineIntegration.Tick();
Check(TimelineIntegration.Available&&!TimelineIntegration.Supports(config.F),"config excluded and registry available");
TimelineIntegration.Select(global.F);
var f=TimelineCompatibility.Models["v1.Test.Float"];var fb=f.Parameter(null);
Check(f.Compatible(null),"T selects correct model");
f.Interpolate(fb,0f,10f,.25f);
TimelineIntegration.Select(global.Other);
var other=TimelineCompatibility.Models["v1.Test.Other"];other.Interpolate(other.Parameter(null),0f,10f,.5f);
Check(global.F.Value==0,"playback queued before flush");
TimelineIntegration.Flush(new RenderContext());
Check(global.F.Value==2.5f&&global.Other.Value==5&&global.Applies==1,"batch global writes once");
f.Interpolate(fb,2.5f,2.5f,.5f);TimelineIntegration.Flush(new RenderContext());
Check(global.Applies==1,"unchanged values do not reapply");
CultureInfo.CurrentCulture=new CultureInfo("fr-FR");
var color=new Color(.1234567f,.2345678f,1.234567f);
var encoded=TimelineValue.Encode(global.Color,color);
Check((Color)TimelineValue.Decode(global.Color,encoded)==color,"HDR color roundtrip without hex quantization");
Check((string)TimelineValue.Blend(global.Toggle,"false","true",.99f)=="false","bool holds left key");
Check((string)TimelineValue.Blend(global.Curve,"0:0;1:1","0:1;1:0",.5f)=="0:0;1:1","curve steps whole value");
var vector=new Vector3(.12345f,-2,50);
Check((Vector3)TimelineValue.Decode(global.Vector,TimelineValue.Encode(global.Vector,vector))==vector,"vector invariant roundtrip");
string saved=Xml(w=>f.Write(fb,w,2.345678f));Check((float)f.Read(fb,Node(saved))==2.345678f,"model XML roundtrip");
try {TimelineValue.Decode(global.F,"NaN");throw new Exception("NaN accepted");}catch(FormatException){passed++;}
objects.Refresh();objects.SelectedIndex=0;objects.Dirty=false;
TimelineIntegration.Select(objects.Level);
var model=TimelineCompatibility.Models["v1.Lights.Level.studio"];
var oci=new Studio.ObjectCtrlInfo();oci.objectInfo.dicKey=1;
Check(model.Scoped&&model.Compatible(oci),"Studio identity model");
var binding=model.Parameter(oci);
objects.SelectedIndex=1;float displayed=objects.Level.Value;
Check((float)model.Get(binding)==1&&objects.Level.Value==displayed&&objects.SelectedIndex==1&&!objects.Dirty,"capture A while B selected preserves UI and dirty state");
model.Interpolate(binding,1f,9f,.5f);TimelineIntegration.Flush(new RenderContext());
Check(objects.Items[0].Level==5&&objects.Items[1].Level==2&&objects.SelectedIndex==1&&objects.Level.Value==2,"track remains bound to A after selecting B");
int pushes=objects.Pushes;model.Interpolate(binding,5f,5f,.5f);TimelineIntegration.Flush(new RenderContext());Check(objects.Pushes==pushes,"held object key avoids Push");
var copy=new Light {Key="studio 7",Level=3};objects.Items.Add(copy);Time.unscaledTime=4;
var newOci=new Studio.ObjectCtrlInfo();newOci.objectInfo.dicKey=7;
string parameterXml=Xml(w=>model.WriteParameter(oci,w,binding));var imported=model.ReadParameter(newOci,Node(parameterXml));
Check(model.Valid(imported,0f,1f),"import resolves remapped Studio identity");
model.Interpolate(imported,8f,8f,0);TimelineIntegration.Flush(new RenderContext());Check(copy.Level==8&&objects.Items[0].Level==5,"import/copy targets remapped light");
objects.Items[0].Alive=false;Check(model.Valid(binding,0f,1f),"missing target keeps track instead of Timeline deleting it");
int beforeMissing=objects.Pushes;model.Interpolate(binding,1f,1f,0);TimelineIntegration.Flush(new RenderContext());Check(objects.Pushes==beforeMissing,"missing light skips writes");
try {model.Get(binding);throw new Exception("captured a different selected object");}catch(InvalidOperationException){passed++;}
objects.Items[0].Alive=true;Time.unscaledTime=6;model.Interpolate(binding,4f,4f,0);TimelineIntegration.Flush(new RenderContext());Check(objects.Items[0].Level==4,"late target resumes existing track");
TimelineIntegration.SelectOn(objects,1);var on=TimelineCompatibility.Models["v1.Lights.ObjectOn.studio"];var onBinding=on.Parameter(null);on.Interpolate(onBinding,"false","true",.75f);TimelineIntegration.Flush(new RenderContext());Check(!objects.Items[1].On,"object On is step track");
f.Interpolate(fb,9f,9f,0);TimelineIntegration.SceneChanging();TimelineIntegration.Flush(new RenderContext());Check(global.F.Value==2.5f,"scene change clears pending writes");
var mask=new MaskParam("Mask",-1);
Check((string)TimelineValue.Blend(mask,"1","8",.75f)=="1","bitmask is held, not interpolated");
var mode=new ChoiceParam<TestMode>("Mode",TestMode.A,new[]{TestMode.A,TestMode.B},new[]{"A","B"});
Check((string)TimelineValue.Blend(mode,"A","B",.75f)=="A","enum stored by name and held");
var curveText="0:0;0.25:0.1234567;1:1";
TimelineValue.Set(global.Curve,curveText);Check((string)TimelineValue.Decode(global.Curve,TimelineValue.Encode(global.Curve,TimelineValue.Get(global.Curve)))==global.Curve.Write(),"curve XML payload retains point precision");
objects.SelectedIndex=1;
TimelineIntegration.Select(objects.Level);var b2=model.Parameter(null);
TimelineIntegration.Select(objects.Second);var second=TimelineCompatibility.Models["v1.Lights.Second.studio"];var bSecond=second.Parameter(null);
int batchBefore=objects.Pushes;model.Interpolate(b2,6f,6f,0);second.Interpolate(bSecond,7f,7f,0);TimelineIntegration.Flush(new RenderContext());
Check(objects.Pushes==batchBefore+1&&objects.Items[1].Level==6&&objects.Items[1].Second==7,"two tracks on one object push once");
TimelineIntegration.Flush(new RenderContext());Check(objects.Pushes==batchBefore+1&&objects.Items[1].Level==6,"stopping playback holds last value without extra pushes");
var counted=new CountingParam();TimelineValue.Get(counted);TimelineValue.Get(counted);Check(counted.Writes==1,"held step value serializes once");counted.Change();Check((string)TimelineValue.Get(counted)=="changed"&&counted.Writes==2,"external edit invalidates step cache");
var batches=(System.Collections.IDictionary)typeof(TimelineIntegration).GetField("_objects",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
Check(batches.Count==0,"idle playback releases object batches");
model.Interpolate(b2,8f,8f,0);TimelineIntegration.Flush(new RenderContext());
Check(batches.Count==1&&objects.Items[1].Level==8,"playback resumes after batch cleanup");
object activeBatch=batches.Values.Cast<object>().Single();
model.Interpolate(b2,9f,9f,0);TimelineIntegration.Flush(new RenderContext());
Check(ReferenceEquals(activeBatch,batches.Values.Cast<object>().Single()),"continuous playback reuses batch");
TimelineIntegration.Flush(new RenderContext());
Check(batches.Count==0,"resumed batch released on first idle frame");
Console.WriteLine($"PASS: {passed} Timeline integration checks");

enum TestMode { A,B }
class GlobalModule:Module {
 readonly bool config;
 public override string Id=>config?"Config":"Test";public override string Name=>Id;public override Tab Tab=>Tab.PostProcessing;public override bool InConfig=>config;
 public FloatParam F,Other;public ColorParam Color;public VectorParam Vector;public BoolParam Toggle;public CurveParam Curve;public int Applies;
 public GlobalModule(bool config=false){this.config=config;F=Add(new FloatParam("Float",0,0,10));Other=Add(new FloatParam("Other",0,0,10));Color=Add(new ColorParam("Color",new Color()));Vector=Add(new VectorParam("Vector",new Vector3()));Toggle=Add(new BoolParam("Toggle",false));Curve=Add(new CurveParam("Curve","Curve",true,false));}
 public override void Apply(RenderContext c){Applies++;}
}
class Light {public string Key;public bool Alive=true,On=true;public float Level,Second;}
class LightsModule:ObjectModule<Light>{
 public override string Id=>"Lights";public override string Name=>Id;public override Tab Tab=>Tab.Lights;
 public List<Light> Items=new List<Light>{new Light{Key="studio 1",Level=1},new Light{Key="studio 2",Level=2}};
 public FloatParam Level,Second;public int Pushes;
 public LightsModule(){Level=Add(new FloatParam("Level",0,0,10)).Each();Second=Add(new FloatParam("Second",0,0,10)).Each();}
 protected override IEnumerable<Light> FindObjects()=>Items;
 protected override string KeyOf(Light l)=>l.Key;protected override string NameOf(Light l)=>l.Key;protected override bool IsAlive(Light l)=>l.Alive;protected override bool GetOn(Light l)=>l.On;protected override void SetOn(Light l,bool on){l.On=on;}
 protected override void Pull(Light l){Level.Value=l.Level;Second.Value=l.Second;}protected override void Push(Light l){Pushes++;l.Level=Level.Value;l.Second=Second.Value;}
}

class CountingParam:Param {
 public int Writes;string value="original";
 public CountingParam():base("Count","Count",null){}
 public void Change(){value="changed";RaiseChanged();}
 public override string Write(){Writes++;return value;}
 public override void Read(string v){value=v;RaiseChanged();}
 public override bool IsDefault=>false;public override void Reset(){}
}
