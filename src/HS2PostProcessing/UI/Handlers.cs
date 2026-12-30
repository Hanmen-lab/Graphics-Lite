using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HS2PostProcessing.UI
{
    /// <summary>Drag callbacks for a uGUI element (what Timeline gets from UILib's DragHandler).</summary>
    internal class DragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<PointerEventData> onBeginDrag;
        public Action<PointerEventData> onDrag;
        public Action<PointerEventData> onEndDrag;

        public void OnBeginDrag(PointerEventData e) { onBeginDrag?.Invoke(e); }
        public void OnDrag(PointerEventData e) { onDrag?.Invoke(e); }
        public void OnEndDrag(PointerEventData e) { onEndDrag?.Invoke(e); }
    }

    internal class PointerDownHandler : MonoBehaviour, IPointerDownHandler
    {
        public Action<PointerEventData> onPointerDown;

        public void OnPointerDown(PointerEventData e) { onPointerDown?.Invoke(e); }
    }

    internal class PointerUpHandler : MonoBehaviour, IPointerUpHandler
    {
        public Action<PointerEventData> onPointerUp;

        public void OnPointerUp(PointerEventData e) { onPointerUp?.Invoke(e); }
    }

    /// <summary>
    /// Turns a number box into a scrubber: drag across it to change the value, click it to type.
    /// An invisible layer over the box always takes the pointer, so the box's own text-selection
    /// drag never starts. A drag that begins while the box is being typed in ends the typing first
    /// (keeping what was typed), so the box shows the value as it moves.
    /// </summary>
    internal class Scrubber : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action onBegin;
        /// <summary>Horizontal movement in screen pixels, and whether Shift (fine steps) is held.</summary>
        public Action<float, bool> onScrub;

        private InputField _field;
        private bool _dragging;

        public static Scrubber Over(InputField field)
        {
            var node = new GameObject("Scrub", typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(field.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var layer = node.AddComponent<Image>();
            layer.color = Color.clear;
            layer.raycastTarget = true;
            var scrub = node.AddComponent<Scrubber>();
            scrub._field = field;
            return scrub;
        }

        public void OnPointerDown(PointerEventData e) { _dragging = false; }

        // uGUI sends the click on release before the end of the drag, so a drag's own release is
        // still marked as dragging here and does not open the box for typing.
        public void OnPointerClick(PointerEventData e)
        {
            if (_dragging || e.button != PointerEventData.InputButton.Left || _field == null || _field.isFocused)
                return;
            _field.Select();
            _field.ActivateInputField();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
                return;
            if (_field != null && _field.isFocused)
                _field.DeactivateInputField();
            _dragging = true;
            onBegin?.Invoke();
        }

        public void OnDrag(PointerEventData e)
        {
            if (_dragging && e.button == PointerEventData.InputButton.Left)
                onScrub?.Invoke(e.delta.x, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }

        public void OnEndDrag(PointerEventData e) { }
    }

    internal class HoverHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<bool> onHover;

        public void OnPointerEnter(PointerEventData e) { onHover?.Invoke(true); }
        public void OnPointerExit(PointerEventData e) { onHover?.Invoke(false); }
    }
}
