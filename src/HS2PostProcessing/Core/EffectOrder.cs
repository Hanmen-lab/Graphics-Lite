using System;
using System.Collections.Generic;
using HS2PostProcessing.Modules;
using HS2PostProcessing.Rendering;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Where this plugin's own passes run among the effects injected before and after the stack. The
    /// layer runs those in the order it found their types in the assembly - the order of the source
    /// files, which is nobody's choice - and for a few of them the place matters:
    ///
    ///  - CTAA before the stack is an anti-aliasing resolve: everything after it reads its frame.
    ///  - Show Clipping marks what the finished picture clips, so nothing comes after it.
    ///
    /// Every other pass keeps the place it had. The lists are the layer's own and survive it
    /// rebuilding its bundles, and putting them in order again when they already are costs a scan.
    /// </summary>
    internal static class EffectOrder
    {
        private static readonly Type[] FirstBeforeStack = { typeof(CtaaBeforeEffect) };
        private static readonly Type[] LastAfterStack = { typeof(ClippingEffect) };

        public static void Apply(PostProcessLayer layer)
        {
            if (layer == null || layer.sortedBundles == null)
                return;
            List<PostProcessLayer.SerializedBundleRef> list;
            if (layer.sortedBundles.TryGetValue(PostProcessEvent.BeforeStack, out list))
                for (int i = 0; i < FirstBeforeStack.Length; ++i)
                    Move(list, FirstBeforeStack[i], i);
            if (layer.sortedBundles.TryGetValue(PostProcessEvent.AfterStack, out list))
                // From the very last backwards, so each one lands behind those already placed.
                for (int i = LastAfterStack.Length - 1; i >= 0; --i)
                    Move(list, LastAfterStack[i], list.Count - LastAfterStack.Length + i);
        }

        private static void Move(List<PostProcessLayer.SerializedBundleRef> list, Type effect, int to)
        {
            string name = effect.AssemblyQualifiedName;
            int at = list.FindIndex(b => b.assemblyQualifiedName == name);
            if (at < 0 || at == to || to < 0 || to >= list.Count)
                return;
            PostProcessLayer.SerializedBundleRef pass = list[at];
            list.RemoveAt(at);
            list.Insert(to, pass);
        }
    }
}
