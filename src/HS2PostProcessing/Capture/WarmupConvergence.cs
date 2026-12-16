using UnityEngine;
using UnityEngine.Rendering;

namespace HS2PostProcessing.Capture
{
    /// <summary>
    /// Tells a still's warmup when the picture has stopped changing. Each sample shrinks the capture
    /// target to a thumbnail on the GPU and reads it back asynchronously; the mean change from the
    /// previous sample is what is compared. Settled is two results in a row below the threshold, so
    /// one quiet frame in the jitter cycle does not end the warmup early - or one result below a
    /// quarter of it, which no unsettled picture measured came near (settling captures read 0.0001 to
    /// 0.0005 against a threshold of 0.001).
    ///
    /// The thumbnail sees whatever the target holds at the end of a frame: with Fast Warmup the
    /// anti-aliased picture before the rest of the stack, otherwise the finished one. Either way it
    /// is the accumulation that settles - CTAA's or FSR3's history and the temporal filters before
    /// them (SEGI, SSR, AO) - so it is the right thing to watch.
    ///
    /// A sample is not free: measured at 8K, sampling every frame added about 32 ms to each (83 ms
    /// a frame became 115), as much as Fast Warmup saved. So the caller samples every few frames, and
    /// the change is divided by the frames between two samples to stay a per-frame figure.
    /// </summary>
    internal sealed class WarmupConvergence
    {
        private const int Width = 160;

        private readonly float _threshold;
        private float[] _previous;
        private int _previousFrame;
        private bool _pending;
        private int _quiet;

        public float LastChange { get; private set; } = float.NaN;
        public int Samples { get; private set; }
        public bool Settled => _quiet >= 2;

        public WarmupConvergence(float threshold)
        {
            _threshold = threshold;
        }

        /// <summary>Samples the target as frame <paramref name="frame"/> left it; skipped while a readback is still on its way.</summary>
        public void Sample(RenderTexture target, int frame)
        {
            if (_pending || target == null || target.IsCreated() == false || SystemInfo.supportsAsyncGPUReadback == false)
                return;
            int height = Mathf.Max(1, Mathf.RoundToInt(Width * (float)target.height / target.width));
            RenderTexture small = Shrink(target, Width, height);
            _pending = true;
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBAFloat, request =>
            {
                RenderTexture.ReleaseTemporary(small);
                _pending = false;
                if (request.hasError)
                    return;
                var data = request.GetData<Color>();
                var current = new float[data.Length * 3];
                for (int i = 0; i < data.Length; ++i)
                {
                    Color c = data[i];
                    current[i * 3] = c.r;
                    current[i * 3 + 1] = c.g;
                    current[i * 3 + 2] = c.b;
                }
                if (_previous != null && _previous.Length == current.Length && frame > _previousFrame)
                {
                    double sum = 0;
                    for (int i = 0; i < current.Length; ++i)
                        sum += System.Math.Abs(current[i] - _previous[i]);
                    LastChange = (float)(sum / current.Length / (frame - _previousFrame));
                    Samples++;
                    _quiet = LastChange < _threshold * 0.25f ? 2 : LastChange < _threshold ? _quiet + 1 : 0;
                }
                _previous = current;
                _previousFrame = frame;
            });
        }

        /// <summary>Halving blits down to the thumbnail, so every source pixel counts, into a temporary the caller releases.</summary>
        private static RenderTexture Shrink(RenderTexture source, int width, int height)
        {
            RenderTexture current = source;
            do
            {
                int w = current.width > width * 2 ? current.width / 2 : width;
                int h = current.height > height * 2 ? current.height / 2 : height;
                RenderTexture next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                UnityEngine.Graphics.Blit(current, next);
                if (current != source)
                    RenderTexture.ReleaseTemporary(current);
                current = next;
            }
            while (current.width != width || current.height != height);
            return current;
        }
    }
}
