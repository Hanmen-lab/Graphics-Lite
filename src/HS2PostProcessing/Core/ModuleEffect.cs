using System;
using System.Collections.Generic;
using HS2PostProcessing.Rendering;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// A pass of a module's own inside the PPv2 stack.
    ///
    /// PPv2 places a custom effect by its settings type and the [PostProcess] attribute on it, and
    /// builds the effect's renderer itself. Graphics gave every effect a settings class that copied
    /// its values into PPv2 parameters, which the window then had to copy again. Here the settings
    /// type is an empty marker: the module declares its values once, as params, and draws the pass
    /// itself; the renderer below only hands PPv2's calls to it.
    ///
    ///   [Serializable, PostProcess(typeof(ModuleEffectRenderer&lt;CrtEffect&gt;), PostProcessEvent.AfterStack, "HS2/CRT")]
    ///   internal sealed class CrtEffect : ModuleEffect { }
    ///
    /// and in the module: <c>ModuleEffects.Register&lt;CrtEffect&gt;(Render)</c>, then
    /// <c>context.Get&lt;CrtEffect&gt;().enabled.Override(on)</c> in Apply.
    /// </summary>
    internal abstract class ModuleEffect : PostProcessEffectSettings
    {
    }

    internal static class ModuleEffects
    {
        internal sealed class Entry
        {
            public Action<PostProcessRenderContext> Render;
            public Func<DepthTextureMode> CameraFlags;
        }

        private static readonly Dictionary<Type, Entry> _entries = new Dictionary<Type, Entry>();

        public static void Register<T>(Action<PostProcessRenderContext> render, Func<DepthTextureMode> cameraFlags = null) where T : ModuleEffect
        {
            _entries[typeof(T)] = new Entry { Render = render, CameraFlags = cameraFlags };
        }

        internal static Entry Get(Type type)
        {
            Entry e;
            return _entries.TryGetValue(type, out e) ? e : null;
        }

        /// <summary>Hands the image on unchanged, for a pass whose shader failed to load.</summary>
        public static void PassThrough(PostProcessRenderContext context)
        {
            context.command.BlitFullscreenTriangle(context.source, context.destination);
        }
    }

    internal sealed class ModuleEffectRenderer<T> : PostProcessEffectRenderer<T> where T : ModuleEffect
    {
        public override DepthTextureMode GetCameraFlags()
        {
            ModuleEffects.Entry e = ModuleEffects.Get(typeof(T));
            return e != null && e.CameraFlags != null ? e.CameraFlags() : DepthTextureMode.None;
        }

        public override void Render(PostProcessRenderContext context)
        {
            ModuleEffects.Entry e = ModuleEffects.Get(typeof(T));
            if (e != null)
                e.Render(context);
            else
                ModuleEffects.PassThrough(context);
        }
    }
}
