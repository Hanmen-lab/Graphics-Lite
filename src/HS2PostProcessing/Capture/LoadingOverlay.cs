using System.Collections.Generic;
using HS2PostProcessing.Core;
using UnityEngine;
using UnityEngine.UI;

namespace HS2PostProcessing.Capture
{
    /// <summary>
    /// What the screen shows while a capture renders off screen: Graphics' progress ring over a dimmed
    /// screen, with every other canvas hidden.
    /// </summary>
    internal sealed class LoadingOverlay
    {
        private GameObject _root;
        private Material _ring;
        private static Sprite _white;

        private static Sprite WhiteSprite()
        {
            if (_white == null)
            {
                Texture2D texture = Texture2D.whiteTexture;
                _white = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            return _white;
        }
        private Text _text;
        private readonly List<Canvas> _hidden = new List<Canvas>();

        public void Show()
        {
            if (_root == null)
                Build();
            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>())
            {
                if (canvas.enabled && canvas.gameObject != _root && canvas.isRootCanvas)
                {
                    canvas.enabled = false;
                    _hidden.Add(canvas);
                }
            }
            Progress(0, 1, "Preparing");
            _root.SetActive(true);
        }

        public void Hide()
        {
            if (_root != null)
                _root.SetActive(false);
            foreach (Canvas canvas in _hidden)
                if (canvas != null)
                    canvas.enabled = true;
            _hidden.Clear();
        }

        public void Progress(int current, int total, string what)
        {
            if (_ring != null)
                _ring.SetFloat("_Progress", (float)current / Mathf.Max(1, total));
            if (_text != null)
                what = Lang.T(what);
                _text.text = total > 1 ? what + "...\n" + current + "/" + total + " (" + Mathf.RoundToInt(100f * current / total) + "%)" : what + "...";
        }

        private void Build()
        {
            _root = new GameObject("HS2PostProcessing Capture");
            Object.DontDestroyOnLoad(_root);
            Canvas canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;
            _root.AddComponent<CanvasScaler>();

            Image dim = new GameObject("Dim").AddComponent<Image>();
            dim.transform.SetParent(_root.transform, false);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.sizeDelta = Vector2.zero;

            Shader shader = Bundles.Load<Shader>("loading.unity3d", "Assets/LoadingShader/LoadingShader.shader");
            if (shader != null)
            {
                Image ring = new GameObject("Ring").AddComponent<Image>();
                ring.transform.SetParent(_root.transform, false);
                // A sprite, though the shader draws without one: an Image without a sprite answers
                // mainTexture from its material, and the loading shader has no _MainTex - Unity's
                // canvas rebuild and XUnity.AutoTranslator's image hooks then log "Material doesn't
                // have a texture property '_MainTex'" on every capture. With a sprite the Image
                // answers with the sprite's texture, which this shader never reads.
                ring.sprite = WhiteSprite();
                _ring = new Material(shader);
                _ring.SetFloat("_Smoothness", 0.005f);
                ring.material = _ring;
                ring.rectTransform.anchoredPosition = new Vector2(0f, 50f);
                ring.rectTransform.sizeDelta = new Vector2(200f, 200f);
            }

            _text = new GameObject("Text" + UI.Kit.XuaIgnore).AddComponent<Text>();
            _text.transform.SetParent(_root.transform, false);
            _text.font = Font.CreateDynamicFontFromOSFont("Segoe UI", 24);
            _text.fontSize = 24;
            _text.color = Color.white;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            _text.rectTransform.sizeDelta = new Vector2(400f, 60f);

            _root.SetActive(false);
        }
    }
}
