using HarmonyLib;
using Studio;
using UnityEngine;
using UnityEngine.UI;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// Studio's own light panel and the map's post-process volume, patched the way Graphics patched them
    /// (Shared/Patch/Studio.cs). Two things it does that this plugin cannot do from its own side:
    ///
    /// Its intensity slider is built for 0..8. Studio writes what the slider holds back into the light,
    /// so a light above 8 is quietly rewritten to the panel's range - and whether that happens before or
    /// after a scene's look is applied is the kind of ordering difference that makes one load look right
    /// and another not. It is the same clamped-copy bug this plugin's own Intensity parameter had, one
    /// layer further down, in the game.
    ///
    /// And while the panel is filling itself from the scene it has just loaded, it must not write
    /// anything back at all. That pass is what <c>isUpdateInfo</c> signals, and Graphics skips it for the
    /// same reason.
    ///
    /// Everything is looked up by name and guarded: a game build that renames a field costs a log line,
    /// not a broken panel.
    /// </summary>
    internal static class StudioPanelHook
    {
        /// <summary>The light's own range, matching the Lights module's intensity parameter.</summary>
        private const float Min = 0f;
        private const float Max = 1000f;
        private const float DefaultSliderMax = 8f;
        private static readonly System.Collections.Generic.HashSet<object> Syncing = new System.Collections.Generic.HashSet<object>();

        public static void Install(Harmony harmony)
        {
            System.Type panel = AccessTools.TypeByName("Studio.MPLightCtrl");
            if (panel == null)
            {
                Plugin.Logger.LogWarning("Studio.MPLightCtrl not found: Studio's panel can still clamp a light over 8.");
            }
            else
            {
                Patch(harmony, panel, "Awake", nameof(PanelAwake), prefix: false);
                Patch(harmony, panel, "UpdateInfo", nameof(SyncIntensitySlider), prefix: true);
                Patch(harmony, panel, "OnValueChangeIntensity", nameof(OnValueChangeIntensity), prefix: true);
                Patch(harmony, panel, "OnEndEditIntensity", nameof(OnEndEditIntensity), prefix: true);
            }
        }

        private static void Patch(Harmony harmony, System.Type type, string name, string ours, bool prefix)
        {
            System.Reflection.MethodBase target = AccessTools.Method(type, name);
            if (target == null)
            {
                Plugin.Logger.LogWarning("Studio." + type.Name + "." + name + " not found; that panel hook is not in.");
                return;
            }
            var method = new HarmonyMethod(AccessTools.Method(typeof(StudioPanelHook), ours));
            harmony.Patch(target, prefix: prefix ? method : null, postfix: prefix ? null : method);
        }

        /// <summary>Keep Studio's familiar range; expand only for the selected light's value.</summary>
        private static void PanelAwake(object __instance)
        {
            Slider slider = SliderOf(__instance);
            if (slider != null)
            {
                slider.minValue = Min;
                slider.maxValue = DefaultSliderMax;
            }
        }

        private static void SyncIntensitySlider(object __instance)
        {
            Slider slider = SliderOf(__instance);
            OCILight light = LightOf(__instance);
            if (slider == null || !Syncing.Add(__instance)) return;
            try
            {
                float value = light != null ? light.lightInfo.intensity : 0f;
                slider.maxValue = Mathf.Max(DefaultSliderMax, Mathf.Ceil(value));
                slider.value = value;
            }
            finally { Syncing.Remove(__instance); }
        }

        private static bool OnValueChangeIntensity(object __instance, float _value)
        {
            if (Syncing.Contains(__instance) || Updating(__instance))
                return false;
            OCILight light = LightOf(__instance);
            InputField field = FieldOf(__instance);
            if (light != null && light.SetIntensity(Mathf.Clamp(_value, Min, Max), false) && field != null)
                field.text = light.lightInfo.intensity.ToString("0.000");
            return false;
        }

        private static bool OnEndEditIntensity(object __instance, string _text)
        {
            if (Syncing.Contains(__instance) || Updating(__instance)) return false;
            OCILight light = LightOf(__instance);
            if (light == null)
                return false;
            float value;
            if (float.TryParse(_text, out value) == false)
                value = 0f;
            light.SetIntensity(Mathf.Clamp(value, Min, Max), false);
            InputField field = FieldOf(__instance);
            if (field != null)
                field.text = light.lightInfo.intensity.ToString("0.00");
            SyncIntensitySlider(__instance);
            return false;
        }

        /// <summary>
        /// Disable the map's own volume unconditionally, as Graphics does, before reapplying the look.
        /// </summary>
        internal static void DisableMapPostVolume()
        {
            GameObject volume = GameObject.Find("Map/PostVolume_map");
            if (volume == null || volume.activeSelf == false)
                return;
            volume.SetActive(false);
            Plugin.Logger.LogInfo("Map Post Process Volume detected. Disabled.");
        }

        private static object ValueInfo(object panel)
        {
            try
            {
                return Traverse.Create(panel).Field("viIntensity").GetValue();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Slider SliderOf(object panel)
        {
            object info = ValueInfo(panel);
            if (info == null)
                return null;
            try
            {
                return Traverse.Create(info).Field("slider").GetValue<Slider>();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static InputField FieldOf(object panel)
        {
            object info = ValueInfo(panel);
            if (info == null)
                return null;
            try
            {
                return Traverse.Create(info).Field("inputField").GetValue<InputField>();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static OCILight LightOf(object panel)
        {
            try
            {
                return Traverse.Create(panel).Field("m_OCILight").GetValue<OCILight>();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static bool Updating(object panel)
        {
            try
            {
                return Traverse.Create(panel).Field("isUpdateInfo").GetValue<bool>();
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
