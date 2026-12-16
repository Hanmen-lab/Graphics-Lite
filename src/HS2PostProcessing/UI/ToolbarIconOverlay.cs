using System;
using System.Collections;
using System.IO;
using System.Reflection;
using KKAPI.Studio.UI.Toolbars;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HS2PostProcessing.UI
{
    /// <summary>
    /// KKAPI's ToolbarControlBase always crops the icon texture to a hard-coded
    /// Rect(0, 0, 32, 32) (top-left corner) when it builds its own button Sprite -
    /// it never resizes or scales it. Passing a texture larger than 32x32 to
    /// SimpleToolbarToggle therefore results in a cropped icon instead of a
    /// nicely scaled one.
    ///
    /// This works around it by leaving the toolbar button's own (invisible) icon
    /// alone and instead adding a separate child UI.Image on top of the button,
    /// with its own high-resolution Sprite and no Rect clipping. Since that
    /// overlay Image is not managed by ToolbarControlBase, it is free to be
    /// scaled however we like and is rendered above the button. It also swaps
    /// between an "off" and an "on" sprite as the toggle state changes.
    ///
    /// The toggle's state lives in a UniRx BehaviorSubject, which this plugin
    /// does not reference, so it is read through reflection (see StudioToolbar).
    /// </summary>
    internal static class ToolbarIconOverlay
    {
        /// <summary>
        /// Starts a coroutine that waits for the toolbar toggle's button GameObject
        /// to be created, then attaches a high quality icon overlay on top of it
        /// that swaps its sprite based on the toggle's on/off state.
        /// </summary>
        /// <param name="owner">MonoBehaviour used to run the waiting coroutine.</param>
        /// <param name="toggle">The toolbar toggle control to attach the overlay to.</param>
        /// <param name="offFile">Embedded PNG name under HS2PostProcessing.Graphics for the "off" state (any resolution).</param>
        /// <param name="onFile">Embedded PNG name under HS2PostProcessing.Graphics for the "on" state (any resolution).</param>
        /// <param name="displaySize">Visual size (in toolbar pixels) the icon should be drawn at.</param>
        public static void Attach(MonoBehaviour owner, SimpleToolbarToggle toggle, string offFile, string onFile, float displaySize = 32f)
        {
            owner.StartCoroutine(AttachRoutine(toggle, offFile, onFile, null, null, null, null, displaySize));
        }

        /// <summary>
        /// As above, but the overlay carries a second pair of sprites, picked while
        /// <paramref name="switched"/> is true (checked every frame).
        /// </summary>
        /// <param name="switchedOffFile">Embedded PNG for the "off" state while switched.</param>
        /// <param name="switchedOnFile">Embedded PNG for the "on" state while switched.</param>
        /// <param name="switched">Which pair of sprites the icon comes from.</param>
        /// <param name="onRightClick">Run on a right click on the button (left click still toggles), or null.</param>
        public static void Attach(MonoBehaviour owner, SimpleToolbarToggle toggle, string offFile, string onFile,
            string switchedOffFile, string switchedOnFile, Func<bool> switched, Action onRightClick, float displaySize = 32f)
        {
            owner.StartCoroutine(AttachRoutine(toggle, offFile, onFile, switchedOffFile, switchedOnFile, switched, onRightClick, displaySize));
        }

        private static IEnumerator AttachRoutine(SimpleToolbarToggle toggle, string offFile, string onFile,
            string switchedOffFile, string switchedOnFile, Func<bool> switched, Action onRightClick, float displaySize)
        {
            // The button GameObject is created lazily by KKAPI, so wait until it exists.
            while (toggle == null || toggle.ButtonObject == null)
                yield return null;

            var button = toggle.ButtonObject;

            if (onRightClick != null)
            {
                // A second handler next to the Button: it answers the left click, we answer the right.
                var trigger = button.gameObject.AddComponent<EventTrigger>();
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                entry.callback.AddListener(data =>
                {
                    if (((PointerEventData)data).button == PointerEventData.InputButton.Right)
                        onRightClick();
                });
                trigger.triggers.Add(entry);
            }

            var offSprite = LoadSprite(offFile);
            var onSprite = LoadSprite(onFile) ?? offSprite;
            var switchedOffSprite = switched == null ? null : LoadSprite(switchedOffFile) ?? offSprite;
            var switchedOnSprite = switched == null ? null : LoadSprite(switchedOnFile) ?? onSprite;
            if (offSprite == null && onSprite == null)
                yield break;

            // Hide the original (low quality, hard-clipped) icon image so only
            // our overlay is visible, but keep the Button/Image for click handling.
            var baseImage = button.GetComponent<Image>();
            if (baseImage != null)
                baseImage.color = new Color(1f, 1f, 1f, 0f);

            var overlayGo = new GameObject("HS2PostProcessing_ToolbarIconOverlay");
            overlayGo.transform.SetParent(button.transform, false);

            var image = overlayGo.AddComponent<Image>();
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false; // clicks pass through to the button underneath
            image.color = Color.white;

            var rt = overlayGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(displaySize, displaySize);

            bool lastOn = !Toggled(toggle), lastSwitched = switched != null && !switched(); // force the first Apply
            while (overlayGo != null && toggle.ButtonObject != null)
            {
                bool on = Toggled(toggle);
                bool nowSwitched = switched != null && switched();
                if (on != lastOn || nowSwitched != lastSwitched)
                {
                    lastOn = on;
                    lastSwitched = nowSwitched;
                    image.sprite = on ? (nowSwitched ? switchedOnSprite : onSprite) : (nowSwitched ? switchedOffSprite : offSprite);
                }
                yield return null;
            }
        }

        private static bool Toggled(SimpleToolbarToggle toggle)
        {
            object subject = typeof(SimpleToolbarToggle).GetProperty("Toggled")?.GetValue(toggle, null);
            if (subject == null)
                return false;
            return subject.GetType().GetProperty("Value")?.GetValue(subject, null) is bool on && on;
        }

        private static Sprite LoadSprite(string file)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HS2PostProcessing.Graphics." + file))
            {
                if (stream == null)
                    return null;
                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = file };
                if (!texture.LoadImage(bytes))
                    return null;
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                return Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
            }
        }
    }
}
