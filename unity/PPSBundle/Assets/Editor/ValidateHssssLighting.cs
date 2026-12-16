using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
public static class ValidateHssssLighting
{
    private static void ValidateProfiles()
    {
        string[] paths = {
            "Assets/HSSSS/Shaders/Hidden/InternalDeferredShading.shader",
            "Assets/HSSSS/Shaders/Hidden/InternalDeferredShadingStandard.shader",
            "Assets/HSSSS/NGSS/Shaders/Hidden/InternalDeferredShadingNGSS.shader"
        };
        foreach (string path in paths)
        {
            string file = path.Contains("Standard.shader") ? "hssss-deferredstandard.unity3d" : "hssss-deferred.unity3d";
            string location = System.IO.Path.Combine(Application.dataPath, "../../../src/HS2PostProcessing/Resources/Graphics", file);
            var bundle = AssetBundle.LoadFromFile(System.IO.Path.GetFullPath(location));
            if (bundle == null) throw new Exception("Cannot open embedded shader bundle: " + file);
            try
            {
                var shader = bundle.LoadAsset<Shader>(path);
                if (shader == null || !shader.isSupported) throw new Exception("Missing or unsupported bundled shader: " + path);
                foreach (var light in new[] { "DIRECTIONAL", "POINT", "SPOT" })
                foreach (var profile in new[] { "", "_FACEWORKS_TYPE1", "_FACEWORKS_TYPE2" })
                foreach (bool wet in new[] { false, true })
                {
                    var material = new Material(shader);
                    try
                    {
                        material.EnableKeyword(light);
                        material.EnableKeyword(light == "DIRECTIONAL" ? "SHADOWS_SCREEN" : light == "POINT" ? "SHADOWS_CUBE" : "SHADOWS_DEPTH");
                        material.EnableKeyword("UNITY_HDR_ON");
                        material.EnableKeyword("_SCREENSPACE_SSS");
                        material.EnableKeyword("_BAKED_THICKNESS");
                        if (wet) material.EnableKeyword("_RAINY_WETNESS");
                        if (profile.Length != 0) material.EnableKeyword(profile);
                        if (!material.SetPass(0))
                            throw new Exception("HSSSS bundled shader pass failed: " + path + " " + light + " " + profile);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(material); }
                }
            }
            finally { bundle.Unload(true); }
        }
        Debug.Log("HSSSS PROFILE TEST PASS: 54 bundled shadowed light/profile/wetness combinations.");
    }

    public static void Run()
    {
        ValidateProfiles();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/HSSSS/Shaders/PostFX/SSS/SSSMainPass.shader");
        var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/HSSSS/LightingTest.compute");
        var material = new Material(shader);
        var input = new RenderTexture(8,8,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var split = new RenderTexture(8,8,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var output = new RenderTexture(8,8,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var channels = new RenderTexture[3];
        var albedo = new Texture2D(8,8,TextureFormat.RGBAFloat,false,true);
        var mask = new Texture2D(8,8,TextureFormat.RGBAFloat,false,true);
        var readback = new Texture2D(8,8,TextureFormat.RGBAFloat,false,true);
        var previous = RenderTexture.active;
        try
        {
            input.Create(); split.Create(); output.Create();
            for(int y=0;y<8;y++) for(int x=0;x<8;x++) {
                float a=x<4?0.02f:0.6f;
                albedo.SetPixel(x,y,new Color(a,a,a,1)); mask.SetPixel(x,y,Color.clear);
            }
            albedo.Apply(); mask.Apply();
            Shader.SetGlobalTexture("_CameraGBufferTexture0",albedo);
            Shader.SetGlobalTexture("_HSSSSSkinMaskBuffer",mask);
            Shader.SetGlobalTexture("_CameraGBufferTexture3",input);
            Shader.SetGlobalTexture("_HSSSSBeforeBlur",input);
            RenderTexture.active=input;GL.Clear(false,true,new Color(0.8f,0.8f,0.8f,1));
            for(int i=0;i<3;i++){
                channels[i]=new RenderTexture(8,8,0,RenderTextureFormat.RInt,RenderTextureReadWrite.Linear){enableRandomWrite=true};
                channels[i].Create();compute.SetTexture(0,"Result",channels[i]);compute.Dispatch(0,1,1,1);
            }
            for (int blurAlbedo=0; blurAlbedo<=1; blurAlbedo++)
            {
            material.SetInt("_BlurAlbedoTexture", blurAlbedo);
            var commands=new CommandBuffer();
            for(int i=0;i<3;i++)commands.SetRandomWriteTarget(i+1,channels[i]);
            commands.Blit(input,split,material,0);
            commands.Blit(split,output,material,3);
            commands.ClearRandomWriteTargets();
            Graphics.ExecuteCommandBuffer(commands);commands.Release();
            RenderTexture.active=output;readback.ReadPixels(new Rect(0,0,8,8),0,0);readback.Apply();
            foreach(var c in readback.GetPixels()) if(Mathf.Abs(c.r-0.8f)>0.003f || float.IsNaN(c.r))
                throw new Exception("HSSSS zero-blur identity failed: "+c);
            // A known irradiance change must be multiplied by the original per-pixel albedo.
            RenderTexture.active=split;GL.Clear(false,true,new Color(2,2,2,1));
            commands=new CommandBuffer();
            for(int i=0;i<3;i++)commands.SetRandomWriteTarget(i+1,channels[i]);
            commands.Blit(split,output,material,3);commands.ClearRandomWriteTargets();
            Graphics.ExecuteCommandBuffer(commands);commands.Release();
            RenderTexture.active=output;readback.ReadPixels(new Rect(0,0,8,8),0,0);readback.Apply();
            for(int y=0;y<8;y++)for(int x=0;x<8;x++){
                float a=x<4?0.02f:0.6f;
                float expected=blurAlbedo==0 ? 0.8f+0.75f*a : 0.8f+2f-1.25f*a;
                if(Mathf.Abs(readback.GetPixel(x,y).r-expected)>0.004f)
                    throw new Exception("HSSSS albedo-detail preservation failed: "+readback.GetPixel(x,y)+" expected "+expected);
            }
            }
            Debug.Log("HSSSS GPU TEST PASS: zero-blur identity and albedo mode recombination, Blur Albedo off/on (256 pixels).");
        }
        finally
        {
            Graphics.ClearRandomWriteTargets();RenderTexture.active=previous;
            foreach(var t in channels) if(t!=null){t.Release();UnityEngine.Object.DestroyImmediate(t);}
            foreach(var t in new[]{input,split,output}){t.Release();UnityEngine.Object.DestroyImmediate(t);}
            UnityEngine.Object.DestroyImmediate(material);UnityEngine.Object.DestroyImmediate(albedo);
            UnityEngine.Object.DestroyImmediate(mask);UnityEngine.Object.DestroyImmediate(readback);
        }
    }
}
