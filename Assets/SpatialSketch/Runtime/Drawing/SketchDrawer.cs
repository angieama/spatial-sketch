using SpatialSketch.Core;
using SpatialSketch.Input;
using UnityEngine;

namespace SpatialSketch.Drawing
{
    /// <summary>
    /// Right hand: pinch to draw. Left hand: pinch on a stroke to erase it.
    /// The pinch point is smoothed with a One Euro filter before it reaches the canvas,
    /// and a small sphere shows the brush colour and size at the fingertips.
    /// </summary>
    public class SketchDrawer : MonoBehaviour
    {
        [SerializeField] SketchCanvas canvas;
        [SerializeField] Material cursorMaterial;
        [SerializeField] float eraseRadius = 0.03f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        IHandSource _hands;
        readonly PinchDetector _drawPinch = new PinchDetector();
        readonly PinchDetector _erasePinch = new PinchDetector();
        readonly OneEuroFilter _filter = new OneEuroFilter();
        Transform _cursor;
        Renderer _cursorRenderer;
        MaterialPropertyBlock _block;

        /// <summary>Set by the palette while the drawing hand is busy pressing buttons.</summary>
        public bool Suppressed { get; set; }

        public void Configure(SketchCanvas sketchCanvas, Material cursor)
        {
            canvas = sketchCanvas;
            cursorMaterial = cursor;
        }

        public void SetSource(IHandSource hands) => _hands = hands;

        void Awake()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Brush Cursor";
            Destroy(go.GetComponent<Collider>());
            _cursor = go.transform;
            _cursorRenderer = go.GetComponent<Renderer>();
            if (cursorMaterial != null) _cursorRenderer.sharedMaterial = cursorMaterial;
            _cursorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _block = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (_hands == null || canvas == null) return;
            _hands.Tick();
            UpdateDrawing(_hands.Right);
            UpdateErasing(_hands.Left);
        }

        void UpdateDrawing(HandState hand)
        {
            var tracked = hand.Tracked && !Suppressed;
            var evt = _drawPinch.Update(tracked, hand.PinchDistance);

            if (!hand.Tracked)
            {
                _cursor.gameObject.SetActive(false);
                if (evt == PinchEvent.Ended) canvas.EndStroke();
                return;
            }

            var point = _filter.Filter(hand.PinchPoint, Time.deltaTime);

            switch (evt)
            {
                case PinchEvent.Started:
                    canvas.BeginStroke(point);
                    break;
                case PinchEvent.Ended:
                    canvas.EndStroke();
                    break;
                default:
                    if (_drawPinch.IsPinching) canvas.ExtendStroke(point);
                    break;
            }

            _cursor.gameObject.SetActive(!Suppressed);
            _cursor.position = point;
            _cursor.localScale = Vector3.one * Mathf.Max(0.006f, canvas.CurrentRadius * 2.2f);
            var c = canvas.CurrentColor;
            c.a = _drawPinch.IsPinching ? 1f : 0.55f;
            _block.SetColor(BaseColorId, c);
            _cursorRenderer.SetPropertyBlock(_block);
        }

        void UpdateErasing(HandState hand)
        {
            if (_erasePinch.Update(hand.Tracked, hand.PinchDistance) != PinchEvent.Started) return;
            if (canvas.EraseNearest(hand.PinchPoint, eraseRadius)) canvas.Status("Erased a stroke");
        }
    }
}
