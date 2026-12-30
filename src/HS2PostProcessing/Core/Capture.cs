using System;
using System.Collections.Generic;
using System.Globalization;

namespace HS2PostProcessing.Core
{
    /// <summary>Which of the slower, sharper settings a still capture may switch on (the Screenshot tab).</summary>
    internal sealed class CaptureQuality
    {
        public bool FullResGi = true;
        public bool FullResSss = true;
        public bool FullResTextures = true;
        public bool HiResProbes = true;
        public bool HiResSsr = true;
        public bool HiResVolumetrics = true;
        public bool CtaaSupersampling;
        public int VideoCtaaSubPasses = 4;
    }

    /// <summary>
    /// One capture - a still or a VideoExport recording - and everything changed for it.
    ///
    /// Before rendering, every module is told of the capture (<see cref="Module.Capture"/>) and raises
    /// its own quality here: a param set through <see cref="Set"/>, anything else with an
    /// <see cref="Undo"/>. When the capture ends <see cref="Restore"/> puts it all back, newest first,
    /// so nothing a capture does outlives it - which Graphics did by hand, setting by setting.
    /// </summary>
    internal sealed class CaptureScope
    {
        private readonly List<Action> _undo = new List<Action>();

        public CaptureScope(CaptureQuality quality, bool video, int width, int height, int screenWidth, bool disableAo)
        {
            Quality = quality;
            Video = video;
            Width = width;
            Height = height;
            ScreenWidth = screenWidth;
            DisableAo = disableAo;
        }

        public CaptureQuality Quality { get; }

        /// <summary>A VideoExport recording: frames must stay consistent and quick, so only anti-aliasing changes.</summary>
        public bool Video { get; }

        /// <summary>The size rendered, supersampling included.</summary>
        public int Width { get; }
        public int Height { get; }
        public int ScreenWidth { get; }

        /// <summary>Screencap's "Disable AO" asks for ambient occlusion off in this capture.</summary>
        public bool DisableAo { get; }

        /// <summary>Set by the anti-aliasing when its mode builds the picture over frames, so the capture warms it up first.</summary>
        public bool Temporal { get; set; }

        /// <summary>Frames the capture waits before the shot at least, for things that settle over a few (realtime probes).</summary>
        public int SettleFrames { get; set; }

        /// <summary>Sets a param for the capture; the value goes in as a preset would write it.</summary>
        public void Set(Param param, object value)
        {
            if (param == null)
                return;
            string was = param.Write();
            string now = Format(value);
            if (now == was)
                return;
            _undo.Add(() => param.Read(was));
            param.Read(now);
        }

        /// <summary>Something to put back when the capture ends.</summary>
        public void Undo(Action undo)
        {
            _undo.Add(undo);
        }

        public void Restore()
        {
            for (int i = _undo.Count - 1; i >= 0; --i)
            {
                try
                {
                    _undo[i]();
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("Could not undo a capture setting: " + e.Message);
                }
            }
            _undo.Clear();
        }

        private static string Format(object value)
        {
            if (value is bool)
                return (bool)value ? "true" : "false";
            if (value is float)
                return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            if (value is int)
                return ((int)value).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }
}
