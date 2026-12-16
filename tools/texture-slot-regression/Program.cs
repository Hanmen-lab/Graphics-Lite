using System;
using System.IO;
using HS2PostProcessing.Core;
using UnityEngine;
string dir = Path.Combine(Path.GetTempPath(), "graphics-texture-test-" + Guid.NewGuid());
Directory.CreateDirectory(dir);
try {
 string a = Path.Combine(dir, "a"), b = Path.Combine(dir, "b");
 File.WriteAllBytes(a, new byte[] { 1 }); File.WriteAllBytes(b, new byte[] { 0 });
 var slot = new TextureSlot(); var first = slot.Load(a);
 Check(first != null && first.Unreadable, "loaded texture releases CPU pixels");
 Check(ReferenceEquals(first, slot.Load(a)), "same path reuses active texture");
 Check(slot.Load(b) == null && first.Destroyed && Texture2D.Last.Destroyed, "replacement and decode failure release textures");
 File.WriteAllBytes(b, new byte[] { 1 });
 slot.Load(null); var next = slot.Load(b); slot.Load(null);
 Check(next.Destroyed && slot.Current == null, "disable releases active texture");
 var old = slot.Load(a); var linear = slot.Load(a, true);
 Check(old.Destroyed && linear != old, "color-space change replaces texture");
 slot.Load(null); File.WriteAllBytes(b, new byte[] { 2 });
 try { slot.Load(b); throw new Exception("expected decoder exception"); } catch (InvalidOperationException) { }
 Check(Texture2D.Last.Destroyed && slot.Current == null, "unexpected decoder exception releases allocation");
 Console.WriteLine("PASS: 6 texture ownership checks");
} finally { Directory.Delete(dir, true); }
static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
namespace UnityEngine {
 public class Object { public bool Destroyed; public static void Destroy(Object obj) { obj.Destroyed = true; } }
 public enum TextureFormat { RGBA32 }
 public enum TextureWrapMode { Clamp }
 public class Texture2D : Object {
  public static Texture2D Last; public string name; public TextureWrapMode wrapMode; public bool Unreadable;
  public Texture2D(int w,int h,TextureFormat f,bool mip,bool linear) { Last = this; }
  public bool LoadImage(byte[] bytes,bool unreadable) { if(bytes[0]==2) throw new InvalidOperationException(); Unreadable=unreadable; return bytes[0]==1; }
 }
}
namespace HS2PostProcessing.Core { public static class Plugin { public static Log Logger = new Log(); } public class Log { public void LogWarning(string s) {} } }
