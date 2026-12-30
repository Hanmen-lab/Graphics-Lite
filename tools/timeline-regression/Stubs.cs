using System;
using System.Collections.Generic;
using System.Xml;
namespace UnityEngine {
 public static class Time { public static float unscaledTime; }
 public static class Mathf {
  public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
  public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
  public static float Clamp01(float v)=>Clamp(v,0,1);
  public static float LerpUnclamped(float a,float b,float t)=>a+(b-a)*t;
 }
 public struct Vector2 { public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;} public static bool operator==(Vector2 a,Vector2 b)=>a.x==b.x&&a.y==b.y; public static bool operator!=(Vector2 a,Vector2 b)=>!(a==b); }
 public struct Vector3 { public float x,y,z; public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;} public float this[int i] {get=>i==0?x:i==1?y:z;set{if(i==0)x=value;else if(i==1)y=value;else z=value;}} public static bool operator==(Vector3 a,Vector3 b)=>a.x==b.x&&a.y==b.y&&a.z==b.z; public static bool operator!=(Vector3 a,Vector3 b)=>!(a==b); public static Vector3 LerpUnclamped(Vector3 a,Vector3 b,float t)=>new Vector3(Mathf.LerpUnclamped(a.x,b.x,t),Mathf.LerpUnclamped(a.y,b.y,t),Mathf.LerpUnclamped(a.z,b.z,t)); }
 public struct Color {public float r,g,b,a;public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;} public static bool operator==(Color x,Color y)=>x.r==y.r&&x.g==y.g&&x.b==y.b&&x.a==y.a;public static bool operator!=(Color x,Color y)=>!(x==y);public static Color LerpUnclamped(Color x,Color y,float t)=>new Color(Mathf.LerpUnclamped(x.r,y.r,t),Mathf.LerpUnclamped(x.g,y.g,t),Mathf.LerpUnclamped(x.b,y.b,t));}
 public static class ColorUtility {public static string ToHtmlStringRGB(Color c)=>$"{(byte)(c.r*255):X2}{(byte)(c.g*255):X2}{(byte)(c.b*255):X2}";public static bool TryParseHtmlString(string s,out Color c){c=default;return false;}}
 public struct Keyframe {public Keyframe(float a,float b) {}}
 public class AnimationCurve {public AnimationCurve(Keyframe[] keys){}public void SmoothTangents(int i,float weight){}}
 public static class LayerMask {public static string LayerToName(int i)=>"layer"+i;}
}
namespace Studio { public class ObjectInfo {public int dicKey;} public class ObjectCtrlInfo {public ObjectInfo objectInfo=new ObjectInfo();} }
namespace KKAPI.Studio {public static class StudioAPI {public static bool InsideStudio=true;} }
namespace HS2PostProcessing.Core {internal class RenderContext{} internal class CaptureScope{} internal static class Plugin {public static Log Logger=new Log();}internal class Log{public void LogInfo(string s){} public void LogWarning(string s)=>Console.WriteLine(s);public void LogDebug(string s){}} }
namespace KKAPI.Utilities {
 public static class TimelineCompatibility {
  public static bool Installed;
  public static int Refreshes;
  public static bool IsTimelineAvailable()=>Installed;
  public static void RefreshInterpolablesList(){Refreshes++;}
  public class Model {
   public Func<global::Studio.ObjectCtrlInfo,bool> Compatible;
   public Func<global::Studio.ObjectCtrlInfo,object> Parameter;
   public Func<global::Studio.ObjectCtrlInfo,XmlNode,object> ReadParameter;
   public Action<global::Studio.ObjectCtrlInfo,XmlTextWriter,object> WriteParameter;
   public Action<object,object,object,float> Interpolate;
   public Func<object,object> Get;
   public Func<object,XmlNode,object> Read;
   public Action<object,XmlTextWriter,object> Write;
   public Func<object,object,object,bool> Valid;
   public bool Scoped;
  }
  public static Dictionary<string,Model> Models=new Dictionary<string,Model>();
  public delegate void InterpolableDelegate<V,P>(global::Studio.ObjectCtrlInfo oci,P parameter,V left,V right,float factor);
  public static void AddInterpolableModelDynamic<V,P>(string owner,string id,string name,InterpolableDelegate<V,P> interpolateBefore,InterpolableDelegate<V,P> interpolateAfter,Func<global::Studio.ObjectCtrlInfo,bool> isCompatibleWithTarget,Func<global::Studio.ObjectCtrlInfo,P,V> getValue,Func<P,XmlNode,V> readValueFromXml,Action<P,XmlTextWriter,V> writeValueToXml,Func<global::Studio.ObjectCtrlInfo,P> getParameter,Func<global::Studio.ObjectCtrlInfo,XmlNode,P> readParameterFromXml,Action<global::Studio.ObjectCtrlInfo,XmlTextWriter,P> writeParameterToXml,Func<global::Studio.ObjectCtrlInfo,P,V,V,bool> checkIntegrity,bool useOciInHash,Func<string,global::Studio.ObjectCtrlInfo,P,string> getFinalName,Func<global::Studio.ObjectCtrlInfo,P,bool> shouldShow) {
   Models.Add(id,new Model {Compatible=isCompatibleWithTarget,Parameter=o=>getParameter(o),ReadParameter=(o,n)=>readParameterFromXml(o,n),WriteParameter=(o,w,p)=>writeParameterToXml(o,w,(P)p),Interpolate=(p,a,b,t)=>interpolateBefore(null,(P)p,(V)a,(V)b,t),Get=p=>getValue(null,(P)p),Read=(p,n)=>readValueFromXml((P)p,n),Write=(p,w,v)=>writeValueToXml((P)p,w,(V)v),Valid=(p,a,b)=>checkIntegrity(null,(P)p,(V)a,(V)b),Scoped=useOciInHash});
  }
 }
}

namespace HS2PostProcessing.Core { internal interface IEnumParam { } }
