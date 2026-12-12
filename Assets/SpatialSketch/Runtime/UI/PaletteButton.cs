using System;
using UnityEngine;

namespace SpatialSketch.UI
{
    /// <summary>
    /// A 3D button pressed by touching it with the index fingertip (or clicking it on desktop).
    /// Fires once on entry and re-arms only after the finger has clearly moved away,
    /// so a finger resting on the edge can't trigger it repeatedly.
    /// </summary>
    public class PaletteButton : MonoBehaviour
    {
        public float Radius = 0.015f;
        public Action OnPress;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Renderer _renderer;
        MaterialPropertyBlock _block;
        Color _color = Color.white;
        Vector3 _baseScale;
        bool _armed = true;
        bool _selected;
        float _pulse;

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            _baseScale = transform.localScale;
        }

        public void SetColor(Color color)
        {
            _color = color;
            ApplyColor();
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplyColor();
        }

        void ApplyColor()
        {
            if (_renderer == null) return;
            var c = _selected ? Color.Lerp(_color, Color.white, 0.25f) : _color;
            _block.SetColor(BaseColorId, c);
            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>Checks a fingertip against the button. Returns true on the frame it is pressed.</summary>
        public bool UpdateTouch(Vector3 fingertip, bool tracked)
        {
            if (!tracked)
            {
                _armed = true;
                return false;
            }
            var distance = Vector3.Distance(fingertip, transform.position);
            if (_armed && distance <= Radius)
            {
                _armed = false;
                Press();
                return true;
            }
            if (!_armed && distance > Radius + 0.02f) _armed = true;
            return false;
        }

        public void Press()
        {
            _pulse = 1f;
            OnPress?.Invoke();
        }

        void Update()
        {
            var scale = _selected ? 1.25f : 1f;
            if (_pulse > 0f)
            {
                _pulse = Mathf.Max(0f, _pulse - Time.deltaTime * 6f);
                scale *= 1f - 0.2f * _pulse;
            }
            transform.localScale = _baseScale * scale;
        }
    }
}
