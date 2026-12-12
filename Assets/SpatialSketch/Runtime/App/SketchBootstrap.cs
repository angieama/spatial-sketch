using SpatialSketch.Drawing;
using SpatialSketch.Input;
using SpatialSketch.UI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Management;

namespace SpatialSketch.App
{
    /// <summary>
    /// Chooses the input mode at startup:
    ///  * Headset (Quest): passthrough background, OpenXR hand tracking.
    ///  * Desktop (Editor, no headset): mouse draws at an adjustable depth, WASD/QE + right-drag to move.
    /// </summary>
    public class SketchBootstrap : MonoBehaviour
    {
        [SerializeField] SketchCanvas canvas;
        [SerializeField] SketchDrawer drawer;
        [SerializeField] PalmPalette palette;
        [SerializeField] XROrigin origin;
        [SerializeField] Camera mainCamera;
        [SerializeField] GameObject desktopEnvironment;
        [SerializeField] Color desktopBackground = new Color(0.12f, 0.13f, 0.16f, 1f);
        [SerializeField] bool forceDesktop;

        public bool IsHeadsetMode { get; private set; }
        public IHandSource Hands { get; private set; }

        public void Configure(SketchCanvas c, SketchDrawer d, PalmPalette p, XROrigin o, Camera cam, GameObject env)
        {
            canvas = c;
            drawer = d;
            palette = p;
            origin = o;
            mainCamera = cam;
            desktopEnvironment = env;
        }

        public static bool IsXRRunning()
        {
            var settings = XRGeneralSettings.Instance;
            if (settings == null) return false;
            var manager = settings.Manager;
            return manager != null && manager.activeLoader != null;
        }

        void Start()
        {
            IsHeadsetMode = !forceDesktop && IsXRRunning();

            if (IsHeadsetMode)
            {
                Hands = new XRHandsSource(origin);
                if (desktopEnvironment != null) desktopEnvironment.SetActive(false);
                // Passthrough is composited behind a fully transparent camera background.
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            else
            {
                Hands = new DesktopHandSource(mainCamera);
                if (desktopEnvironment != null) desktopEnvironment.SetActive(true);
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = desktopBackground;
                var tpd = mainCamera.GetComponent<TrackedPoseDriver>();
                if (tpd != null) tpd.enabled = false;
                if (mainCamera.GetComponent<DesktopCameraController>() == null)
                    mainCamera.gameObject.AddComponent<DesktopCameraController>();
            }

            drawer.SetSource(Hands);
            palette.Initialize(Hands, mainCamera, desktop: !IsHeadsetMode);
            canvas.Status(IsHeadsetMode ? "Pinch to draw. Palm up for the palette." : "Hold left mouse to draw. Scroll = depth.");
        }
    }
}
