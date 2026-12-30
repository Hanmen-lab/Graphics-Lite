using HS2PostProcessing.Core;
using Knife.DeferredDecals;
using KKAPI.Studio;
using UnityEngine;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// Decal Master's deferred decals - the Hanmen and Conquestus decal items (blood, dirt, cracks)
    /// drawn into the G-buffer. The decal scripts (Decals/) keep Knife.DeferredDecals, and this
    /// assembly is named HS2Graphics, so those items' prefabs find them; this module keeps the system on the camera and its settings.
    /// On by default, as in Graphics, since decal items show nothing without it.
    /// </summary>
    internal sealed class DeferredDecals : Module
    {
        public override string Id => "DeferredDecals";
        public override string Name => "Deferred Decals";
        public override Tab Tab => Tab.Environment;
        public override string Sub => "Decals";

        private readonly FieldBinding<DeferredDecalsSystem> _fields = new FieldBinding<DeferredDecalsSystem>();
        private readonly CameraComponent<DeferredDecalsSystem> _system = new CameraComponent<DeferredDecalsSystem>();
        private bool _hooked;

        public DeferredDecals()
        {
            Switch(true);
            Bind(new BoolParam("DistanceCulling", true, "Distance Fade", "Fades decals out with distance."), "DistanceCulling");
            Bind(new FloatParam("StartFadeDistance", 50f, 0f, 500f, "0", "Fade Start", "Where decals begin to fade, in metres."), "StartFadeDistance");
            Bind(new FloatParam("FadeLength", 2f, 0f, 50f, "0.0", "Fade Length"), "FadeLength");
            Bind(new BoolParam("FrustumCulling", true, "Frustum Culling", "Skips decals out of view."), "FrustumCulling").Adv();
            BoolParam exclusion = Bind(new BoolParam("UseExclusionMask", false, "Exclusion Mask", "Keeps decals off the layers below."), "UseExclusionMask").Adv();
            Bind(new MaskParam("ExclusionMask", 0, "Excluded Layers"), "ExclusionMask").Adv().When(() => exclusion.Value);
            Bind(new BoolParam("LockRebuild", false, "Lock Rebuild", "Stops rebuilding the decal list each frame."), "LockRebuild").Adv();
        }

        private P Bind<P>(P param, string field) where P : Param
        {
            return Add(_fields.Bind(param, field));
        }

        public override void Apply(RenderContext context)
        {
            if (_hooked == false && StudioAPI.InsideStudio)
            {
                _hooked = true;
                try
                {
                    DecalHooks.Install(Plugin.GUID, Plugin.Instance);
                }
                catch (System.Exception e)
                {
                    // The hooks need Hooah's item panel; the decals themselves still draw without it.
                    Plugin.Logger.LogWarning("Decal item hooks not installed: " + e.Message);
                }
            }
            DeferredDecalsSystem system = _system.Sync(context, Enabled.Value);
            if (system == null)
                return;
            _fields.Push(system);
            system.enabled = true;
        }

        public override void Update(RenderContext context)
        {
            // Something else switching the system off (a scene's own copy, another plugin) is undone.
            if (_system.Stale(context, Enabled.Value) || Enabled.Value && _system.Component != null && _system.Component.enabled == false)
                Dirty = true;
        }
    }
}
