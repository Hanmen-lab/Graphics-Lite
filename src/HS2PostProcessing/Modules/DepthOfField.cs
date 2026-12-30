using System;
using System.Collections.Generic;
using HS2PostProcessing.Core;
using HS2PostProcessing.Rendering;
using KKAPI.Studio;
using Studio;
using UnityEngine;
using DoF = HS2PostProcessing.Rendering.DepthOfField;

namespace HS2PostProcessing.Modules
{
    /// <summary>
    /// PPv2's depth of field with the HS2 shader and resolution fix (tools/patches.js), so a blur
    /// looks the same at 1080p and 4K.
    ///
    /// Focus is a fixed distance, or a Studio folder named "DOF Target" (or the camera's point of
    /// interest when there is no folder, as in Graphics' focus puller).
    /// </summary>
    internal sealed class DepthOfField : Module
    {
        public enum Focus { Manual, Target }

        private const string TargetName = "DOF Target";

        public override string Id => "DepthOfField";
        public override string Name => "Depth of Field";
        public override Tab Tab => Tab.PostProcessing;
        public override string Sub => "Depth of Field";

        private readonly ChoiceParam<Focus> _focus;
        private readonly FloatParam _distance, _speed, _aperture, _focalLength, _samples;
        private readonly ChoiceParam<KernelSize> _maxBlur;

        private Transform _target;
        private float _nextSearch;
        private float _focused = -1f;

        public DepthOfField()
        {
            Switch(false);
            _focus = Add(new ChoiceParam<Focus>("Focus", Focus.Manual, new[] { Focus.Manual, Focus.Target }, new[] { "Manual", "Target" },
                tooltip: "Manual: a fixed distance. Target: follows the \"DOF Target\" object, or the Studio camera's point of interest when there is no folder.\nAuto: focuses on whatever is under a point of the screen (Advanced engine)."));
            _distance = Add(new FloatParam("FocusDistance", 10f, 0.1f, 1000f, label: "Distance", tooltip: "Distance from the camera that is in focus.", softMax: 100f))
                .When(() => _focus.Value == Focus.Manual);
            _speed = Add(new FloatParam("FocusSpeed", 6f, 1f, 12f, "0.0", label: "Focus Speed", tooltip: "How quickly the focus catches up with the target."))
                .When(() => _focus.Value == Focus.Target);
            _aperture = Add(new FloatParam("Aperture", 5.6f, 1f, 200f, "0.0", tooltip: "f-stop. Lower is a shallower depth of field.", softMax: 22f)).Under("Lens");
            _focalLength = Add(new FloatParam("FocalLength", 50f, 10f, 1600f, "0", label: "Focal Length", tooltip: "In mm. Longer is a shallower depth of field.", softMax: 300f));
            _maxBlur = Add(new ChoiceParam<KernelSize>("MaxBlur", KernelSize.Medium,
                new[] { KernelSize.Small, KernelSize.Medium, KernelSize.Large, KernelSize.VeryLarge }, new[] { "S", "M", "L", "XL" },
                label: "Max Blur", tooltip: "The largest blur radius."));
            _samples = Add(new FloatParam("Samples", 400f, 4f, 2048f, "0",
                tooltip: "Bokeh taps per pixel. More removes the dotted look of a large blur, at a GPU cost."));
            Action("Focus on selected object", "Makes the object selected in the Workspace the focus target.",
                FocusOnSelectedObject, () => StudioAPI.InsideStudio);
        }

        /// <summary>Focus follows an object: the "DOF Target" folder, or the camera's point of interest.</summary>
        public bool FocusOnObject => _focus.Value == Focus.Target;

        /// <summary>The toolbar menu's entry: switch to Target focus and aim it at the selected object, as the window's button does.</summary>
        public void FocusOnSelectedObject()
        {
            if (StudioAPI.InsideStudio == false)
                return;
            if (_focus.Value != Focus.Target)
                _focus.Value = Focus.Target;
            FocusOnSelection();
        }

        /// <summary>
        /// The scene's characters for a picker (the toolbar menu, the window's list): names as the
        /// Workspace shows them, and the entry that focuses a face. Read once per opening.
        /// </summary>
        public List<KeyValuePair<string, Action>> CharacterFocusActions()
        {
            var list = new List<KeyValuePair<string, Action>>();
            foreach (KeyValuePair<string, OCIChar> c in Characters())
            {
                OCIChar character = c.Value;
                list.Add(new KeyValuePair<string, Action>(c.Key, () => FocusOnCharacter(character)));
            }
            return list;
        }

        /// <summary>The scene's characters, names as the Workspace shows them.</summary>
        private List<KeyValuePair<string, OCIChar>> Characters()
        {
            var list = new List<KeyValuePair<string, OCIChar>>();
            if (StudioAPI.InsideStudio == false || Studio.Studio.Instance == null)
                return list;
            foreach (ObjectCtrlInfo info in Studio.Studio.Instance.dicObjectCtrl.Values)
            {
                OCIChar c = info as OCIChar;
                if (c == null || c.charInfo == null || c.charInfo.gameObject == null || c.charInfo.gameObject.activeInHierarchy == false)
                    continue;
                string name = c.charInfo.chaFile != null ? c.charInfo.chaFile.parameter.fullname : null;
                if (string.IsNullOrEmpty(name) && c.treeNodeObject != null)
                    name = c.treeNodeObject.textName;
                if (string.IsNullOrEmpty(name))
                    name = c.charInfo.name;
                list.Add(new KeyValuePair<string, OCIChar>(name, c));
            }
            return list;
        }

        /// <summary>
        /// The toolbar menu's character entry: a fresh "DOF Target" folder attached to the character's
        /// face - the Workspace's Group: Head, Part: Face attach point - so it follows the head as the
        /// pose moves and is saved with the scene.
        /// </summary>
        public void FocusOnCharacter(OCIChar character)
        {
            if (StudioAPI.InsideStudio == false || character == null)
                return;
            TreeNodeCtrl tree = Studio.Studio.Instance.treeNodeCtrl;

            // The character's attach-point nodes map to accessory parent keys; Part "Face" is N_Face.
            const int face = (int)AIChara.ChaAccessoryDefine.AccessoryParentKey.N_Face;
            TreeNodeObject partNode = null;
            foreach (KeyValuePair<TreeNodeObject, int> pair in character.dicAccessoryPoint)
            {
                if (pair.Value == face)
                {
                    partNode = pair.Key;
                    break;
                }
            }
            if (partNode == null)
                return;

            OCIFolder folder = NewTarget(tree);
            if (folder == null)
                return;
            // Parenting under the part node runs OCIChar.OnAttach: the folder goes on the bone.
            tree.SetParent(folder.treeNodeObject, partNode);
            folder.objectInfo.changeAmount.pos = Vector3.zero;

            if (_focus.Value != Focus.Target)
                _focus.Value = Focus.Target;
            _target = folder.objectItem.transform;
            _focused = -1f;
        }

        /// <summary>The distance in focus now: typed in, or following the target.</summary>
        private float FocusDistance => _focus.Value == Focus.Target && _focused > 0f ? _focused : _distance.Value;

        public override void Apply(RenderContext context)
        {
            bool on = Enabled.Value && context.DepthOfFieldOff == false;
            DoF s = context.Get<DoF>();
            s.enabled.Override(on);
            s.aperture.Override(_aperture.Value);
            s.focalLength.Override(_focalLength.Value);
            s.kernelSize.Override(_maxBlur.Value);
            s.sampleCount.Override(_samples.Value);
            if (_focus.Value != Focus.Target)
                s.focusDistance.Override(_distance.Value);
            _focused = -1f;   // a target focus starts again from where the target is, without easing in
        }

        public override void Update(RenderContext context)
        {
            if (Enabled.Value == false || context.DepthOfFieldOff || _focus.Value != Focus.Target || context.Camera == null)
                return;
            Transform target = FindTarget();
            Studio.Studio studio = Studio.Studio.Instance;
            if (target == null && studio?.cameraCtrl == null)
                return;

            // Graphics' FocusPuller used cameraCtrl.targetPos when the scene had no DOF Target
            // folder. Legacy scenes can enable the puller without creating that folder.
            Vector3 focusPoint = target != null ? target.position : studio.cameraCtrl.targetPos;
            // Depth along the view, which is what the lens focuses on - not the straight-line distance.
            Transform cam = context.Camera.transform;
            float depth = Mathf.Max(0.1f, Vector3.Dot(focusPoint - cam.position, cam.forward));
            _focused = _focused < 0f ? depth : Mathf.Lerp(_focused, depth, 1f - Mathf.Exp(-_speed.Value * Time.unscaledDeltaTime));
            context.Get<DoF>().focusDistance.Override(_focused);
        }

        public override string Notice(RenderContext context)
        {
            if (Enabled.Value == false)
                return null;
            if (_focus.Value != Focus.Target)
                return null;
            if (StudioAPI.InsideStudio == false)
                return "Target focus needs Studio; the main game uses Manual.";
            return null;
        }

        /// <summary>The "DOF Target" folder's transform, searched for at most once a second while missing.</summary>
        private Transform FindTarget()
        {
            if (_target != null)
                return _target;
            if (StudioAPI.InsideStudio == false || Time.unscaledTime < _nextSearch)
                return null;
            _nextSearch = Time.unscaledTime + 1f;
            OCIFolder folder = FindTargetFolder();
            _target = folder != null ? folder.objectItem.transform : null;
            return _target;
        }

        private static OCIFolder FindTargetFolder()
        {
            foreach (ObjectCtrlInfo info in Studio.Studio.Instance.dicObjectCtrl.Values)
            {
                if (info is OCIFolder folder && folder.objectItem != null && folder.objectItem.activeInHierarchy
                    && (folder.name == TargetName || folder.objectItem.name == TargetName))
                    return folder;
            }
            return null;
        }

        /// <summary>Puts a fresh "DOF Target" folder under the selected object, at its origin; any older one goes.</summary>
        private void FocusOnSelection()
        {
            Studio.Studio studio = Studio.Studio.Instance;
            TreeNodeCtrl tree = studio.treeNodeCtrl;
            TreeNodeObject[] selected = tree.selectNodes;
            if (selected == null || selected.Length == 0)
            {
                Plugin.Logger.LogMessage("Select an object in the Workspace first.");
                return;
            }
            TreeNodeObject parent = selected[0];
            ObjectCtrlInfo picked;
            if (studio.dicInfo.TryGetValue(parent, out picked) && picked is OCIFolder pickedFolder && pickedFolder.objectItem.name == TargetName)
                return;   // already the target

            OCIFolder folder = NewTarget(tree);
            if (folder == null)
                return;
            tree.SetParent(folder.treeNodeObject, parent);
            folder.objectInfo.changeAmount.pos = Vector3.zero;

            _target = folder.objectItem.transform;
            _focused = -1f;
        }

        /// <summary>A fresh "DOF Target" folder, named, at the scene's root; any older one goes.</summary>
        private static OCIFolder NewTarget(TreeNodeCtrl tree)
        {
            var old = new List<TreeNodeObject>();
            foreach (KeyValuePair<TreeNodeObject, ObjectCtrlInfo> pair in Studio.Studio.Instance.dicInfo)
            {
                if (pair.Value is OCIFolder f && f.objectItem != null && f.objectItem.name == TargetName)
                    old.Add(pair.Key);
            }
            foreach (TreeNodeObject node in old)
                tree.DeleteNode(node);

            OCIFolder folder = AddObjectFolder.Add();
            if (folder == null)
                return null;
            folder.name = TargetName;
            folder.objectItem.name = TargetName;
            return folder;
        }
    }
}
