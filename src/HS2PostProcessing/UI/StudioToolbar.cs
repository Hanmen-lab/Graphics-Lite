using System;
using System.IO;
using System.Reflection;
using BepInEx;
using KKAPI.Studio.UI.Toolbars;
using UnityEngine;

namespace HS2PostProcessing.UI
{
    /// <summary>
    /// Studio's left toolbar: a button for the window and one for depth of field, as Graphics had.
    /// The buttons follow the hotkeys too. Their state lives in a UniRx BehaviorSubject, which this
    /// plugin does not reference, so it is pushed through reflection.
    /// </summary>
    internal sealed class StudioToolbar
    {
        private readonly SimpleToolbarToggle _window, _dof;

        public StudioToolbar(BaseUnityPlugin owner, string windowKey, string dofKey, bool windowOn, Action<bool> setWindow, bool dofOn, Action<bool> setDof, Func<bool> dofFocusOnObject, Action onDofRightClick)
        {
            _window = new SimpleToolbarToggle("HS2PostProcessing", "Graphics window. Hotkey: " + windowKey,
                () => Icon("toolbar_window.png"), windowOn, owner, setWindow);
            ToolbarManager.AddLeftToolbarControl(_window);
            // The button's own icon is limited to a hard-cropped 32x32 by KKAPI, so overlay a
            // separate high quality Image on top of it instead; it swaps between the off/on
            // sprites as the toggle is clicked.
            ToolbarIconOverlay.Attach(owner, _window, "toolbar_off.png", "toolbar_on.png");
            _dof = new SimpleToolbarToggle("HS2PostProcessingDoF", "Switch the scene's depth of field off and on; the window's switch follows. Hotkey: " + dofKey,
                () => Icon("toolbar_dof.png"), dofOn, owner, setDof);
            ToolbarManager.AddLeftToolbarControl(_dof);
            // Same overlay for depth of field; its icon follows the module's focus mode, so the
            // button shows the auto pair while Focus is on an object. A right click opens its menu.
            ToolbarIconOverlay.Attach(owner, _dof, "toolbar_dof_off.png", "toolbar_dof_on.png",
                "toolbar_dof_auto_off.png", "toolbar_dof_auto_on.png", dofFocusOnObject, onDofRightClick);
        }

        public void ShowWindow(bool on) => Push(_window, on);

        public void ShowDof(bool on) => Push(_dof, on);

        private static void Push(SimpleToolbarToggle toggle, bool on)
        {
            object subject = typeof(SimpleToolbarToggle).GetProperty("Toggled")?.GetValue(toggle, null);
            if (subject == null)
                return;
            Type type = subject.GetType();
            object current = type.GetProperty("Value")?.GetValue(subject, null);
            if (current is bool b && b == on)
                return;
            type.GetMethod("OnNext", new[] { typeof(bool) })?.Invoke(subject, new object[] { on });
        }

        private static Texture2D Icon(string file)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HS2PostProcessing.Graphics." + file))
            {
                if (stream == null)
                    return null;
                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                var tex = new Texture2D(2, 2) { name = file };
                return tex.LoadImage(bytes) ? tex : null;
            }
        }
    }
}
