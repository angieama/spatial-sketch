# Spatial Sketch

**Draw in the air with your bare hands — a hand-tracked 3D sketching app for Meta Quest.**
Pinch your thumb and index finger to paint glowing 3D tubes into your real room (passthrough mixed reality). Turn your other palm towards your face to summon a palette, poke it with your fingertip to change colour and brush, then export your sketch as a 3D model.

![Spatial Sketch — a bouquet drawn in 3D](Docs/preview.png)
*Strokes rendered by the app's own tube-mesh generator.*

**Built with:** Unity 6 · C# · OpenXR · XR Hands (Meta hand tracking) · AR Foundation 6 / Unity OpenXR: Meta (passthrough) · URP · Unity Test Framework

---

## Features

| | |
|---|---|
| 🤏 **Pinch to draw** | Right-hand pinch paints a stroke at your fingertips. Pinch detection uses **hysteresis** (start at 1.8 cm, release at 3.5 cm) plus a few frames of grace for tracking dropouts, so strokes don't break when your fingers wobble. |
| 〰️ **Smooth strokes** | Fingertip positions go through a **One Euro filter**, which smooths heavily when you move slowly (no jitter) and lightly when you move fast (no lag). Points are resampled by distance to keep meshes light. |
| 🧵 **Real 3D geometry** | Each stroke is a tube mesh built from scratch, with **parallel-transport frames** so it never twists or pinches (even on vertical lines), tapered ends, end caps, and correct normals and UVs. |
| ✋ **Palm palette** | Turn your left palm towards your face and a palette appears above it, with 8 colours, 3 brush sizes, and Undo / Redo / Clear / Save / Load / Export. Press buttons by touching them with your right index fingertip. There is no controller and no laser pointer. |
| 🧽 **Pinch to erase** | Left-hand pinch near a stroke deletes it. |
| ↩️ **Undo / redo** | Every change can be undone, including erasing, clearing and loading. |
| 💾 **Save & export** | Sketches save as versioned JSON. **Export to OBJ** with per-vertex colours opens in Blender, MeshLab and other 3D tools, with the axes converted to right-handed. |
| 🖥️ **Desktop mode** | No headset? Press Play: draw with the mouse at an adjustable depth, and use the palette with clicks. |

## Controls

| Action | Quest (hand tracking) | Desktop (Editor) |
|---|---|---|
| Draw | Pinch with your **right** hand and move | Hold left mouse button |
| Erase a stroke | Pinch with your **left** hand on the stroke | `Shift` + click |
| Palette | Turn your **left palm** towards your face, then touch buttons with your right index finger | Always visible on the left; click |
| Colour / size | Palette | `1`–`8` / `[` `]` |
| Undo / Redo | Palette | `Z` / `Y` |
| Drawing depth | Reach further | Mouse scroll |
| Move & look | Walk around | `WASD`, `Q`/`E`, hold right mouse |

## How it works

```mermaid
flowchart LR
    subgraph Input
        XH[XRHandsSource<br/>OpenXR hand joints] --> HS[HandState<br/>thumb · index · palm]
        DS[DesktopHandSource<br/>mouse at depth] --> HS
    end
    subgraph Core["Core (pure C#, unit-tested)"]
        PD[PinchDetector<br/>hysteresis + grace]
        OE[OneEuroFilter]
        TB[TubeMeshBuilder<br/>parallel transport]
        FD[FacingDetector]
        OBJ[ObjExporter]
        HI[SketchHistory]
    end
    HS --> DR[SketchDrawer]
    HS --> PP[PalmPalette]
    DR --> PD & OE
    PP --> FD
    DR --> CV[SketchCanvas<br/>strokes · undo · files]
    PP --> CV
    CV --> SV[StrokeView] --> TB
    CV --> OBJ & HI
```

- **One input abstraction.** Hand tracking and the desktop mouse both produce the same `HandState` (thumb tip, index tip, palm pose). The drawing, erasing and palette code doesn't know which one is in use.
- **Hand joints go into world space once.** OpenXR reports joints relative to the XR Origin's camera offset. `XRHandsSource` converts them once, so everything after it works in world space.
- **Testable core.** Pinch detection, filtering, tube geometry, OBJ export, serialisation and history are plain C# in `Runtime/Core`, with no scene objects. One test checks that every generated triangle faces outwards. It caught an inverted winding during development that would have made strokes invisible from outside.
- **Hands-only rig.** The XR rig is built in code (`XR Origin → Camera Offset → Main Camera` with a tracked pose driver). There is no controller rig, because the hands are the input.
- **Hand-tracking manifest.** Quest only offers hand tracking to apps that declare it, so a Gradle post-processor adds `com.oculus.permission.HAND_TRACKING` and `oculus.software.handtracking` to the Android manifest.

```
Assets/SpatialSketch/
├── Runtime/
│   ├── Core/      PinchDetector, OneEuroFilter, FacingDetector, Stroke, TubeMeshBuilder, ObjExporter, SketchHistory
│   ├── Input/     HandSources (XR Hands + desktop), DesktopCameraController
│   ├── Drawing/   SketchCanvas, SketchDrawer, StrokeView
│   ├── UI/        PalmPalette, PaletteButton
│   └── App/       SketchBootstrap
├── Editor/        Project setup, scene builder, manifest patch, README render
└── Tests/         EditMode (unit) + PlayMode (scene)
```

## Getting started

**Requirements:** Unity **6000.0.85f1** with **Android Build Support** (OpenJDK, Android SDK & NDK), and a Meta Quest 2, 3, 3S or Pro with hand tracking turned on (**Settings → Movement tracking → Hand and body tracking**).

1. Clone the repo and open it in Unity Hub.
2. Run **Spatial Sketch → 1. Configure Project for Quest**. This sets up URP, the Input System, OpenXR with hand tracking and passthrough, Vulkan, and IL2CPP/ARM64.
3. Run **Spatial Sketch → 2. Build Scene**, then open `Assets/SpatialSketch/Scenes/SpatialSketch.unity`.
4. **Without a headset:** press Play and draw with the mouse.
5. **On Quest:** switch the build profile to **Android**. In **XR Plug-in Management → Project Validation**, click **Fix All**. Then connect the headset and click **Build And Run**.

**Exported files** are saved on the headset at `Android/data/com.spatialportfolio.spatialsketch/files/exports/`. Copy them to your PC over USB, or with this command:

```bash
adb pull /sdcard/Android/data/com.spatialportfolio.spatialsketch/files/exports/
```

## Tests

```bash
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults editmode.xml
```

```bash
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults playmode.xml
```

| Suite | Tests | What it covers |
|---|---|---|
| EditMode | 37 | Pinch hysteresis and tracking-loss grace; One Euro jitter reduction (more than 50%) and lag (under 2 cm at 1 m/s); palm-facing hysteresis; tube vertex/triangle counts, index validity, outward-facing triangles (including vertical lines and dots), taper and no twisting; OBJ structure, vertex colours and locale-safe decimals; JSON round-trip and bad files; undo/redo; manifest patching |
| PlayMode | 5 | Loads the real scene in desktop mode; checks the palette; drawing creates a mesh; undo/redo and erasing; save → clear → load → export OBJ (to a temp folder) |

## Roadmap

- Grab and move or scale the whole sketch with two hands
- Mirror (symmetry) drawing mode
- Pressure from pinch strength, for variable line width
- Shared sketching in the same room using spatial anchors
- Export to glTF / USDZ

---

*Companion project: [Spatial Room Planner](https://github.com/angieama/spatial-room-planner), a mixed-reality interior planner for Quest.*
