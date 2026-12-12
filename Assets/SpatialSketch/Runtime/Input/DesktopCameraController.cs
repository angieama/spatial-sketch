using UnityEngine;
using UnityEngine.InputSystem;

namespace SpatialSketch.Input
{
    /// <summary>Desktop fallback: WASD to move, hold right mouse to look. Enabled only without a headset.</summary>
    public class DesktopCameraController : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 1.5f;
        [SerializeField] float lookSpeed = 0.15f;

        float _yaw;
        float _pitch;

        void OnEnable()
        {
            var e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
        }

        void LateUpdate()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;

            if (mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * lookSpeed;
                _pitch = Mathf.Clamp(_pitch - delta.y * lookSpeed, -80f, 80f);
            }

            var input = Vector3.zero;
            if (keyboard.wKey.isPressed) input.z += 1;
            if (keyboard.sKey.isPressed) input.z -= 1;
            if (keyboard.dKey.isPressed) input.x += 1;
            if (keyboard.aKey.isPressed) input.x -= 1;
            if (keyboard.eKey.isPressed) input.y += 1;
            if (keyboard.qKey.isPressed) input.y -= 1;

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var flat = Quaternion.Euler(0f, _yaw, 0f);
            var move = flat * new Vector3(input.x, 0f, input.z) + Vector3.up * input.y;
            var pos = transform.position + Vector3.ClampMagnitude(move, 1f) * (moveSpeed * Time.deltaTime);
            // Written in LateUpdate so it wins over a TrackedPoseDriver that has no device data.
            transform.SetPositionAndRotation(pos, rotation);
        }
    }
}
