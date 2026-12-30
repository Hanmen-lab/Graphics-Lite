using System.Reflection;
using UnityEngine;
using GamePP = UnityEngine.Rendering.PostProcessing;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// The game's own post-processing profile, which Graphics copied at startup and laid its look over.
    ///
    /// Graphics' profile was a clone of the profile on the game's "PostProcessVolume3D" or
    /// "PostProcessVolume" object, so whatever that profile overrode and Graphics never touched -
    /// in Studio, the colour grading's master and luminance-vs-saturation curves - went into every
    /// Graphics look without being saved with it. The game's volumes themselves are switched off
    /// (by Graphics and by this plugin alike); only their profile is read.
    /// </summary>
    internal static class GameProfile
    {
        /// <summary>
        /// The game's profile, looked up on every access rather than cached. A scene brings its map's
        /// own and Studio loads the map after the scene, so the first one found is often not the one
        /// that lasts - with a cache, a scene kept the previous map's curves until it was loaded a
        /// second time. A volume in the scene being looked at wins over any other.
        /// </summary>
        public static GamePP.PostProcessProfile Profile
        {
            get
            {
                GamePP.PostProcessProfile found = null;
                UnityEngine.SceneManagement.Scene active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                foreach (GamePP.PostProcessVolume volume in Resources.FindObjectsOfTypeAll<GamePP.PostProcessVolume>())
                {
                    if (volume.gameObject.scene.IsValid() == false || volume.sharedProfile == null)
                        continue;
                    if (volume.name != "PostProcessVolume3D" && volume.name != "PostProcessVolume")
                        continue;
                    if (volume.gameObject.scene == active)
                        return volume.sharedProfile;
                    if (found == null)
                        found = volume.sharedProfile;
                }
                return found;
            }
        }

        /// <summary>One effect of the game's profile, or null.</summary>
        public static T Settings<T>() where T : GamePP.PostProcessEffectSettings
        {
            T settings = null;
            GamePP.PostProcessProfile profile = Profile;
            return profile != null && profile.TryGetSettings(out settings) ? settings : null;
        }

        public static GamePP.ColorGrading ColorGrading
        {
            get
            {
                GamePP.ColorGrading grading = null;
                GamePP.PostProcessProfile profile = Profile;
                return profile != null && profile.TryGetSettings(out grading) ? grading : null;
            }
        }

        private static readonly FieldInfo Loop = typeof(GamePP.Spline).GetField("m_Loop", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo Zero = typeof(GamePP.Spline).GetField("m_ZeroValue", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo Range = typeof(GamePP.Spline).GetField("m_Range", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>A curve of the game's PPv2 as one of this plugin's.</summary>
        public static Rendering.Spline Copy(GamePP.Spline spline)
        {
            float range = Range != null ? (float)Range.GetValue(spline) : 1f;
            return new Rendering.Spline(new AnimationCurve(spline.curve.keys),
                Zero != null ? (float)Zero.GetValue(spline) : 0f,
                Loop != null && (bool)Loop.GetValue(spline),
                new Vector2(0f, range));   // stored as the bounds' length
        }
    }
}
