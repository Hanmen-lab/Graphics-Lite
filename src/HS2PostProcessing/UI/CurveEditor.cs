using System;
using HS2PostProcessing.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HS2PostProcessing.UI
{
    /// <summary>Small editable PPv2 grading curve in the window's popup.</summary>
    internal class CurveEditor : MonoBehaviour
    {
        public Action onChanged;
        private CurveParam _param;
        private PaintArea _area;
        private int _selected = -1;

        public static CurveEditor Build(RectTransform parent, CurveParam param)
        {
            RectTransform rect = Kit.Node("CurveGraph", parent);
            Kit.Size(rect.gameObject, -1f, 156f);
            CurveEditor editor = rect.gameObject.AddComponent<CurveEditor>();
            editor._param = param;
            editor._area = rect.gameObject.AddComponent<PaintArea>();
            editor._area.raycastTarget = true;
            editor._area.draw = editor.Draw;
            rect.gameObject.AddComponent<PointerDownHandler>().onPointerDown = editor.Down;
            rect.gameObject.AddComponent<DragHandler>().onDrag = editor.Drag;
            return editor;
        }

        public void Sync() { _area.Redraw(); }

        public void SetParam(CurveParam param)
        {
            _param = param;
            _selected = -1;
            Sync();
        }

        private Rect Plot => new Rect(9f, 8f, Mathf.Max(1f, _area.width - 18f), 128f);

        private Vector2 Point(PointerEventData e)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out local);
            Rect r = ((RectTransform)transform).rect;
            Rect plot = Plot;
            return new Vector2(Mathf.Clamp01((local.x - r.xMin - plot.x) / plot.width),
                Mathf.Clamp01(1f - (r.yMax - local.y - plot.y) / plot.height));
        }

        private void Down(PointerEventData e)
        {
            Vector2 p = Point(e);
            float closest = 0.045f * 0.045f;
            _selected = -1;
            for (int i = 0; i < _param.Count; ++i)
            {
                Vector2 delta = _param[i] - p;
                float d = delta.x * delta.x + delta.y * delta.y;
                if (d >= closest) continue;
                closest = d;
                _selected = i;
            }
            if (e.button == PointerEventData.InputButton.Right)
            {
                _param.Remove(_selected);
                _selected = -1;
            }
            else if (_selected < 0)
                _selected = _param.Add(p);
            else
                _param.Set(_selected, p);
            Changed();
        }

        private void Drag(PointerEventData e)
        {
            if (_selected < 0 || e.button != PointerEventData.InputButton.Left) return;
            _param.Set(_selected, Point(e));
            Changed();
        }

        private void Changed()
        {
            _area.Redraw();
            onChanged?.Invoke();
        }

        private void Draw(PaintArea p)
        {
            Rect r = Plot;
            p.RoundRect(0f, 0f, p.width, p.height, 4f, Pal.C(0x17191D));
            for (int i = 1; i < 4; ++i)
            {
                float x = r.x + r.width * i / 4f, y = r.y + r.height * i / 4f;
                p.Line(x, r.y, x, r.yMax, 1f, Pal.C(0x34373E));
                p.Line(r.x, y, r.xMax, y, 1f, Pal.C(0x34373E));
            }
            if (_param.HueAxis)
            {
                // Six HSV sectors are linear in RGB. Give each end its vertex colour so the GPU
                // interpolates across the whole sector instead of showing individual solid tiles.
                for (int i = 0; i < 6; ++i)
                {
                    Color left = Color.HSVToRGB(i / 6f, 1f, 1f);
                    Color right = Color.HSVToRGB((i + 1) / 6f, 1f, 1f);
                    p.Gradient(r.x + r.width * i / 6f, r.yMax + 5f, r.width / 6f, 6f,
                        left, right, right, left);
                }
            }
            else
                p.Gradient(r.x, r.yMax + 5f, r.width, 6f, Pal.C(0x4B4E54), Pal.C(0xDDDEE0), Pal.C(0xDDDEE0), Pal.C(0x4B4E54));

            AnimationCurve curve = _param.ToAnimationCurve();
            Color ink = _param.HueAxis ? Pal.C(0xE2D68B) : Pal.C(0xDCE3EB);
            float lastX = r.x, lastY = r.y + (1f - Mathf.Clamp01(curve.Evaluate(0f))) * r.height;
            for (int i = 1; i <= 96; ++i)
            {
                float t = i / 96f;
                float x = r.x + t * r.width, y = r.y + (1f - Mathf.Clamp01(curve.Evaluate(t))) * r.height;
                p.Line(lastX, lastY, x, y, 2f, ink);
                lastX = x; lastY = y;
            }
            for (int i = 0; i < _param.Count; ++i)
            {
                Vector2 v = _param[i];
                float x = r.x + v.x * r.width, y = r.y + (1f - v.y) * r.height;
                p.Circle(x, y, i == _selected ? 5.5f : 4.5f, Pal.C(0x17191D));
                p.Circle(x, y, i == _selected ? 3.8f : 3f, Color.white);
            }
        }
    }
}
