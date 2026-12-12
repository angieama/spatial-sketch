using System.Collections.Generic;
using SpatialSketch.Core;
using SpatialSketch.Drawing;
using SpatialSketch.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpatialSketch.UI
{
    /// <summary>
    /// Turn your left palm towards your face and a palette appears above it: colours, brush
    /// sizes, and actions. Press buttons by touching them with your right index fingertip.
    /// On desktop the palette is pinned to the left of the view and buttons are clicked.
    /// Built from primitives at runtime, so there is no UI framework between the hand and the buttons.
    /// </summary>
    public class PalmPalette : MonoBehaviour
    {
        [SerializeField] SketchCanvas canvas;
        [SerializeField] SketchDrawer drawer;
        [SerializeField] Material buttonMaterial;
        [SerializeField] Material panelMaterial;

        readonly List<PaletteButton> _colorButtons = new List<PaletteButton>();
        readonly List<PaletteButton> _sizeButtons = new List<PaletteButton>();
        readonly List<PaletteButton> _allButtons = new List<PaletteButton>();
        readonly FacingDetector _facing = new FacingDetector();
        Transform _panel;
        TextMesh _status;
        Camera _camera;
        IHandSource _hands;
        bool _desktop;
        float _statusClearTime;

        public bool Visible => _panel != null && _panel.gameObject.activeSelf;

        public void Configure(SketchCanvas sketchCanvas, SketchDrawer sketchDrawer, Material button, Material panel)
        {
            canvas = sketchCanvas;
            drawer = sketchDrawer;
            buttonMaterial = button;
            panelMaterial = panel;
        }

        public void Initialize(IHandSource hands, Camera camera, bool desktop)
        {
            _hands = hands;
            _camera = camera;
            _desktop = desktop;
            Build();
            canvas.Changed += Refresh;
            canvas.StatusMessage += ShowStatus;
            Refresh();

            if (desktop)
            {
                _panel.SetParent(camera.transform, false);
                _panel.localPosition = new Vector3(-0.3f, -0.05f, 0.62f);
                _panel.localRotation = Quaternion.Euler(0f, -20f, 0f);
                _panel.gameObject.SetActive(true);
            }
            else
            {
                _panel.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (canvas == null) return;
            canvas.Changed -= Refresh;
            canvas.StatusMessage -= ShowStatus;
        }

        // ---------- Layout ----------

        void Build()
        {
            _panel = new GameObject("Palm Palette").transform;
            _panel.SetParent(transform, false);

            var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backing.name = "Backing";
            Destroy(backing.GetComponent<Collider>());
            backing.transform.SetParent(_panel, false);
            backing.transform.localPosition = new Vector3(0f, 0.005f, 0.012f);
            backing.transform.localScale = new Vector3(0.2f, 0.17f, 0.004f);
            backing.GetComponent<Renderer>().sharedMaterial = panelMaterial;

            // Colours: two rows of four.
            for (var i = 0; i < canvas.Palette.Count; i++)
            {
                var index = i;
                var x = -0.06f + (i % 4) * 0.04f;
                var y = 0.06f - (i / 4) * 0.04f;
                var b = MakeButton(PrimitiveType.Sphere, $"Colour {i}", new Vector3(x, y, 0f), Vector3.one * 0.026f, () => canvas.SelectColor(index));
                b.SetColor(canvas.Palette[i]);
                _colorButtons.Add(b);
            }

            // Brush sizes.
            for (var i = 0; i < canvas.Radii.Count; i++)
            {
                var index = i;
                var size = 0.012f + i * 0.007f;
                var b = MakeButton(PrimitiveType.Sphere, $"Size {i}", new Vector3(-0.045f + i * 0.045f, -0.02f, 0f), Vector3.one * size, () => canvas.SelectRadius(index));
                b.SetColor(new Color(0.85f, 0.87f, 0.9f));
                _sizeButtons.Add(b);
            }

            // Actions: two rows of three.
            var actions = new (string label, System.Action action)[]
            {
                ("Undo", canvas.Undo), ("Redo", canvas.Redo), ("Clear", canvas.Clear),
                ("Save", () => canvas.Save()), ("Load", () => canvas.Load()), ("Export", () => canvas.ExportObj()),
            };
            for (var i = 0; i < actions.Length; i++)
            {
                var x = -0.06f + (i % 3) * 0.06f;
                var y = -0.052f - (i / 3) * 0.024f;
                var b = MakeButton(PrimitiveType.Cube, actions[i].label, new Vector3(x, y, 0f), new Vector3(0.052f, 0.019f, 0.008f), actions[i].action);
                b.SetColor(new Color(0.2f, 0.24f, 0.32f));
                b.Radius = 0.016f;
                Label(b.transform.parent, actions[i].label, new Vector3(x, y, -0.0045f), 0.0035f);
            }

            _status = Label(_panel, "", new Vector3(0f, 0.093f, 0f), 0.003f);
            _status.color = new Color(0.6f, 0.85f, 1f);
        }

        PaletteButton MakeButton(PrimitiveType type, string name, Vector3 localPosition, Vector3 scale, System.Action onPress)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(_panel, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = buttonMaterial;
            var button = go.AddComponent<PaletteButton>();
            button.OnPress = onPress;
            _allButtons.Add(button);
            return button;
        }

        static TextMesh Label(Transform parent, string text, Vector3 localPosition, float characterSize)
        {
            var go = new GameObject($"Label {text}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.fontSize = 48;
            tm.characterSize = characterSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            return tm;
        }

        // ---------- Per frame ----------

        void Update()
        {
            if (_panel == null || _hands == null) return;
            if (_desktop) UpdateDesktop();
            else UpdateHands();

            if (_statusClearTime > 0f && Time.unscaledTime > _statusClearTime)
            {
                _statusClearTime = 0f;
                _status.text = "";
            }
        }

        void UpdateHands()
        {
            var left = _hands.Left;
            var head = _camera.transform.position;
            var facing = _facing.Update(left.Tracked, left.PalmDirection, head - left.PalmPosition);
            if (_panel.gameObject.activeSelf != facing) _panel.gameObject.SetActive(facing);

            var right = _hands.Right;
            var nearPanel = facing && right.Tracked && Vector3.Distance(right.IndexTip, _panel.position) < 0.16f;
            drawer.Suppressed = nearPanel; // don't draw while operating the palette
            if (!facing) return;

            // Float the panel just above the palm, facing the head; smoothed so it feels attached but calm.
            var target = left.PalmPosition + left.PalmDirection * 0.03f + Vector3.up * 0.1f;
            var rotation = Quaternion.LookRotation(target - head, Vector3.up);
            var t = 1f - Mathf.Exp(-Time.deltaTime * 18f);
            _panel.SetPositionAndRotation(Vector3.Lerp(_panel.position, target, t), Quaternion.Slerp(_panel.rotation, rotation, t));

            foreach (var b in _allButtons) b.UpdateTouch(right.IndexTip, right.Tracked);
        }

        void UpdateDesktop()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return;

            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            var overButton = Physics.Raycast(ray, out var hit, 3f) && hit.collider.GetComponent<PaletteButton>() != null;
            // (DesktopHandSource ignores clicks that start on a button, so this never also draws.)
            if (mouse.leftButton.wasPressedThisFrame && overButton) hit.collider.GetComponent<PaletteButton>().Press();

            if (keyboard == null) return;
            for (var i = 0; i < Mathf.Min(8, canvas.Palette.Count); i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame) canvas.SelectColor(i);
            if (keyboard.leftBracketKey.wasPressedThisFrame) canvas.SelectRadius(canvas.RadiusIndex - 1);
            if (keyboard.rightBracketKey.wasPressedThisFrame) canvas.SelectRadius(canvas.RadiusIndex + 1);
            if (keyboard.zKey.wasPressedThisFrame) canvas.Undo();
            if (keyboard.yKey.wasPressedThisFrame) canvas.Redo();
        }

        void Refresh()
        {
            for (var i = 0; i < _colorButtons.Count; i++) _colorButtons[i].SetSelected(i == canvas.ColorIndex);
            for (var i = 0; i < _sizeButtons.Count; i++) _sizeButtons[i].SetSelected(i == canvas.RadiusIndex);
        }

        void ShowStatus(string message)
        {
            if (_status == null) return;
            _status.text = message;
            _statusClearTime = Time.unscaledTime + 3f;
        }
    }
}
