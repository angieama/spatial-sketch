using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;

namespace SpatialSketch.Input
{
    /// <summary>One hand, in world space.</summary>
    public struct HandState
    {
        public bool Tracked;
        public Vector3 ThumbTip;
        public Vector3 IndexTip;
        public Vector3 PalmPosition;
        /// <summary>Unit vector pointing out of the palm.</summary>
        public Vector3 PalmDirection;

        public Vector3 PinchPoint => (ThumbTip + IndexTip) * 0.5f;
        public float PinchDistance => Vector3.Distance(ThumbTip, IndexTip);
    }

    /// <summary>Where hand data comes from: real hand tracking or the desktop simulation.</summary>
    public interface IHandSource
    {
        HandState Left { get; }
        HandState Right { get; }
        void Tick();
    }

    /// <summary>
    /// Reads joints from the XR Hands subsystem (OpenXR hand tracking on Quest).
    /// Joint poses are in tracking space, i.e. relative to the XR Origin's camera offset,
    /// so they are transformed into world space here once, for everything downstream.
    /// </summary>
    public class XRHandsSource : IHandSource
    {
        readonly XROrigin _origin;
        readonly List<XRHandSubsystem> _subsystems = new List<XRHandSubsystem>();
        XRHandSubsystem _subsystem;

        public HandState Left { get; private set; }
        public HandState Right { get; private set; }

        public XRHandsSource(XROrigin origin) => _origin = origin;

        public void Tick()
        {
            if (_subsystem == null || !_subsystem.running)
            {
                _subsystem = null;
                SubsystemManager.GetSubsystems(_subsystems);
                foreach (var s in _subsystems)
                {
                    if (!s.running) continue;
                    _subsystem = s;
                    break;
                }
            }

            if (_subsystem == null)
            {
                Left = default;
                Right = default;
                return;
            }

            var space = _origin.CameraFloorOffsetObject != null ? _origin.CameraFloorOffsetObject.transform : _origin.transform;
            Left = Read(_subsystem.leftHand, space);
            Right = Read(_subsystem.rightHand, space);
        }

        static HandState Read(XRHand hand, Transform space)
        {
            if (!hand.isTracked) return default;
            if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb)) return default;
            if (!hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var index)) return default;
            if (!hand.GetJoint(XRHandJointID.Palm).TryGetPose(out var palm)) return default;

            return new HandState
            {
                Tracked = true,
                ThumbTip = space.TransformPoint(thumb.position),
                IndexTip = space.TransformPoint(index.position),
                PalmPosition = space.TransformPoint(palm.position),
                // XR Hands convention: the palm faces along the joint's -Y axis.
                PalmDirection = space.TransformDirection(palm.rotation * Vector3.down).normalized,
            };
        }
    }

    /// <summary>
    /// Desktop simulation: the "right hand" sits on the mouse ray at an adjustable depth
    /// (scroll wheel). Holding the left button pinches. Shift + left button pinches the left
    /// hand at the same point instead (erase).
    /// </summary>
    public class DesktopHandSource : IHandSource
    {
        readonly Camera _camera;
        float _depth = 1.0f;

        public HandState Left { get; private set; }
        public HandState Right { get; private set; }

        /// <summary>False while a click that started on a palette button is held.</summary>
        public bool PinchAllowed { get; private set; } = true;

        public float Depth => _depth;

        public DesktopHandSource(Camera camera) => _camera = camera;

        public void Tick()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null || _camera == null)
            {
                Left = default;
                Right = default;
                return;
            }

            var scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) _depth = Mathf.Clamp(_depth + Mathf.Sign(scroll) * 0.05f, 0.3f, 3f);

            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            var point = ray.GetPoint(_depth);

            // A click that starts on a palette button must not also start a stroke.
            if (mouse.leftButton.wasPressedThisFrame)
                PinchAllowed = !(Physics.Raycast(ray, out var hit, 3f) && hit.collider.GetComponent<UI.PaletteButton>() != null);
            else if (!mouse.leftButton.isPressed)
                PinchAllowed = true;

            var pressed = PinchAllowed && mouse.leftButton.isPressed;
            var shift = keyboard != null && keyboard.shiftKey.isPressed;

            Right = Make(point, pressed && !shift);
            Left = Make(point, pressed && shift);
        }

        static HandState Make(Vector3 point, bool pinching)
        {
            // Open fingers 6 cm apart, pinched fingers touching.
            var half = pinching ? 0f : 0.03f;
            return new HandState
            {
                Tracked = true,
                ThumbTip = point - Vector3.right * half,
                IndexTip = point + Vector3.right * half,
                PalmPosition = point,
                PalmDirection = Vector3.down,
            };
        }
    }
}
