using System.Collections;
using HS2PostProcessing.Capture;
using HS2PostProcessing.Effects.CTAA;
using UnityEngine;

namespace HS2PostProcessing.Rendering
{
    // Screen-space effects render a complete image. Keep the scene camera's viewport for
    // picking between frames, but render its effects into a complete, viewport-sized target.
    //
    // Late in LateUpdate (still before Unity renders): every other script's LateUpdate - Studio's
    // camera, gizmos, other plugins asking the camera about the mouse - sees the docked viewport, not
    // the borrowed full-rect target. CtaaSupersampling runs right after this, since it backs off
    // from a camera whose target is already taken.
    [DefaultExecutionOrder(10000)]
    internal sealed class ViewportOutput : MonoBehaviour
    {
        private Camera _camera, _presenter;
        private PostProcessLayer _layer;
        private RenderTexture _target;
        private Rect _rect;
        private bool _leased, _supersampling;
        private int _targetScale;
        private static readonly WaitForEndOfFrame EndOfFrame = new WaitForEndOfFrame();

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _layer = GetComponent<PostProcessLayer>();
            StartCoroutine(RestoreAfterFrame());
        }

        private IEnumerator RestoreAfterFrame()
        {
            while (true)
            {
                yield return EndOfFrame;
                RestoreFrame();
            }
        }

        private void LateUpdate()
        {
            RestoreFrame();
            if (_presenter != null)
                _presenter.enabled = false;
            if (_camera == null || _layer == null || !_layer.enabled || CaptureEngine.CaptureTarget ||
                _layer.antialiasingMode == PostProcessLayer.Antialiasing.AdvancedUpscaling ||
                _camera.targetTexture != null || _camera.rect == new Rect(0f, 0f, 1f, 1f))
                return;

            _rect = _camera.rect;
            int width = Mathf.Max(1, _camera.pixelWidth);
            int height = Mathf.Max(1, _camera.pixelHeight);
            var ctaa = GetComponent<CtaaSupersampling>();
            _supersampling = ctaa != null && ctaa.isActiveAndEnabled;
            int scale = _supersampling ? 2 : 1;
            RenderTextureFormat format = _supersampling ? RenderTextureFormat.ARGB32 :
                _camera.allowHDR ? RuntimeUtilities.defaultHDRRenderTextureFormat : RenderTextureFormat.ARGB32;
            // Deferred cannot render into a multisampled target, so MSAA only for a forward camera.
            int msaa = _camera.allowMSAA && _camera.actualRenderingPath == RenderingPath.Forward ? Mathf.Max(1, QualitySettings.antiAliasing) : 1;

            // Keep render resolution stable during a dock drag. The presenter follows the
            // rectangle live, and buffers resize once the mouse is released.
            if (_target == null || _targetScale != scale || _target.format != format || _target.antiAliasing != msaa ||
                (!Input.GetMouseButton(0) && (_target.width != width * scale || _target.height != height * scale)))
            {
                ReleaseTarget();
                _target = new RenderTexture(width * scale, height * scale, 24, format)
                {
                    name = "HS2PostProcessing viewport",
                    filterMode = FilterMode.Bilinear,
                    antiAliasing = msaa,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _target.Create();
                _targetScale = scale;
            }

            _leased = true;
            _camera.targetTexture = _target;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.aspect = (float)width / height;
            if (_supersampling)
            {
                Ctaa.Supersampling = true;
                Ctaa.BufferScale = Ctaa.Instance.LookMode == CtaaMode.Ultra ? 1 : 2;
                Ctaa.OutputWidth = width;
            }
            Show();
        }

        private void Show()
        {
            if (_presenter == null)
            {
                var go = new GameObject("HS2PostProcessing viewport presenter");
                _presenter = go.AddComponent<Camera>();
                _presenter.cullingMask = 0;
                _presenter.clearFlags = CameraClearFlags.Depth;
                _presenter.renderingPath = RenderingPath.Forward;
                _presenter.allowHDR = false;
                _presenter.allowMSAA = false;
                _presenter.useOcclusionCulling = false;
                go.AddComponent<ViewportPresenter>().owner = this;
            }
            _presenter.rect = _rect;
            _presenter.depth = _camera.depth + 0.1f;
            _presenter.enabled = true;
        }

        private void RestoreFrame()
        {
            if (!_leased)
                return;
            if (_camera != null && _camera.targetTexture == _target)
            {
                _camera.targetTexture = null;
                _camera.rect = _rect;
                _camera.ResetAspect();
            }
            if (_supersampling && !CaptureEngine.CaptureTarget)
            {
                Ctaa.Supersampling = false;
                Ctaa.BufferScale = 1;
            }
            _leased = false;
        }

        private void ReleaseTarget()
        {
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
                _target = null;
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            RestoreFrame();
            if (_presenter != null)
            {
                _presenter.enabled = false;
                Destroy(_presenter.gameObject);
            }
            _presenter = null;
            ReleaseTarget();
        }

        private sealed class ViewportPresenter : MonoBehaviour
        {
            public ViewportOutput owner;

            private void OnRenderImage(RenderTexture source, RenderTexture destination)
            {
                if (owner == null || owner._target == null)
                    Graphics.Blit(source, destination);
                else if (owner._supersampling)
                    CtaaSupersampling.Present(owner._target, destination);
                else
                    Graphics.Blit(owner._target, destination);
            }
        }
    }
}
