using System;
using System.Collections.Generic;
using System.IO;
using SpatialSketch.Core;
using UnityEngine;

namespace SpatialSketch.Drawing
{
    /// <summary>
    /// Owns the sketch: the list of strokes, their views, the brush settings, undo/redo,
    /// and saving / loading / exporting. Input components only call this class.
    /// Stroke points are stored relative to <see cref="Root"/>, so the whole sketch can be moved.
    /// </summary>
    public class SketchCanvas : MonoBehaviour
    {
        [SerializeField] Transform root;
        [SerializeField] Material brushMaterial;

        [SerializeField] Color[] palette =
        {
            new Color(0.98f, 0.98f, 0.98f),
            new Color(0.10f, 0.10f, 0.12f),
            new Color(0.95f, 0.26f, 0.26f),
            new Color(1.00f, 0.62f, 0.15f),
            new Color(1.00f, 0.88f, 0.25f),
            new Color(0.30f, 0.82f, 0.45f),
            new Color(0.22f, 0.62f, 1.00f),
            new Color(0.70f, 0.40f, 0.95f),
        };

        [SerializeField] float[] radii = { 0.002f, 0.005f, 0.010f };

        readonly List<Stroke> _strokes = new List<Stroke>();
        readonly Dictionary<Stroke, StrokeView> _views = new Dictionary<Stroke, StrokeView>();
        readonly SketchHistory _history = new SketchHistory();
        Stroke _active;

        public event Action Changed;
        public event Action<string> StatusMessage;

        public IReadOnlyList<Stroke> Strokes => _strokes;
        public IReadOnlyList<Color> Palette => palette;
        public IReadOnlyList<float> Radii => radii;
        public Transform Root => root;
        public int ColorIndex { get; private set; } = 6;
        public int RadiusIndex { get; private set; } = 1;
        public Color CurrentColor => palette[ColorIndex];
        public float CurrentRadius => radii[RadiusIndex];
        public bool IsDrawing => _active != null;
        public bool CanUndo => _history.CanUndo;
        public bool CanRedo => _history.CanRedo;

        public string SaveDirectory { get; set; }
        public string ExportDirectory { get; set; }

        public void Configure(Transform sketchRoot, Material material)
        {
            root = sketchRoot;
            brushMaterial = material;
        }

        void Awake()
        {
            if (root == null) root = new GameObject("Sketch").transform;
            SaveDirectory ??= Path.Combine(Application.persistentDataPath, "sketches");
            ExportDirectory ??= Path.Combine(Application.persistentDataPath, "exports");
        }

        void Notify() => Changed?.Invoke();
        public void Status(string message) => StatusMessage?.Invoke(message);

        // ---------- Brush ----------

        public void SelectColor(int index)
        {
            ColorIndex = Mathf.Clamp(index, 0, palette.Length - 1);
            Notify();
        }

        public void SelectRadius(int index)
        {
            RadiusIndex = Mathf.Clamp(index, 0, radii.Length - 1);
            Notify();
        }

        // ---------- Drawing ----------

        public void BeginStroke(Vector3 worldPoint)
        {
            if (_active != null) EndStroke();
            _history.Record(_strokes);
            _active = new Stroke { color = CurrentColor, radius = CurrentRadius };
            _active.points.Add(root.InverseTransformPoint(worldPoint));
            _strokes.Add(_active);
            _views[_active] = StrokeView.Create(_active, root, brushMaterial);
            Notify();
        }

        public void ExtendStroke(Vector3 worldPoint)
        {
            if (_active == null) return;
            // Spacing scales with brush size: thin lines need finer sampling to look smooth.
            var spacing = Mathf.Max(0.0015f, _active.radius * 0.6f);
            if (_active.TryAppend(root.InverseTransformPoint(worldPoint), spacing))
                _views[_active].MarkDirty();
        }

        public void EndStroke()
        {
            if (_active == null) return;
            _views[_active].Rebuild();
            _active = null;
            Notify();
        }

        /// <summary>Deletes the stroke closest to <paramref name="worldPoint"/> if it is within <paramref name="maxDistance"/>.</summary>
        public bool EraseNearest(Vector3 worldPoint, float maxDistance)
        {
            var local = root.InverseTransformPoint(worldPoint);
            Stroke best = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var s in _strokes)
            {
                if (s == _active) continue;
                var d = s.DistanceTo(local) - s.radius;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = s;
                }
            }
            if (best == null || bestDistance > maxDistance) return false;

            _history.Record(_strokes);
            _strokes.Remove(best);
            DestroyView(best);
            Notify();
            return true;
        }

        // ---------- History ----------

        public void Undo()
        {
            EndStroke();
            if (!_history.TryUndo(_strokes, out var restored)) return;
            ApplyStrokes(restored);
            Status("Undo");
        }

        public void Redo()
        {
            EndStroke();
            if (!_history.TryRedo(_strokes, out var restored)) return;
            ApplyStrokes(restored);
            Status("Redo");
        }

        public void Clear()
        {
            EndStroke();
            if (_strokes.Count == 0) return;
            _history.Record(_strokes);
            ApplyStrokes(new List<Stroke>());
            Status("Cleared (Undo to bring it back)");
        }

        /// <summary>Makes the scene match a stroke list, reusing views for strokes that remain.</summary>
        void ApplyStrokes(List<Stroke> strokes)
        {
            var keep = new HashSet<Stroke>(strokes);
            foreach (var s in new List<Stroke>(_views.Keys))
                if (!keep.Contains(s)) DestroyView(s);

            _strokes.Clear();
            _strokes.AddRange(strokes);
            foreach (var s in _strokes)
                if (!_views.ContainsKey(s)) _views[s] = StrokeView.Create(s, root, brushMaterial);
            Notify();
        }

        void DestroyView(Stroke s)
        {
            if (_views.TryGetValue(s, out var view) && view != null) Destroy(view.gameObject);
            _views.Remove(s);
        }

        // ---------- Files ----------

        string SavePath => Path.Combine(SaveDirectory, "sketch.json");

        public bool Save()
        {
            EndStroke();
            try
            {
                Directory.CreateDirectory(SaveDirectory);
                var sketch = new Sketch { savedAtUtc = DateTime.UtcNow.ToString("o"), strokes = new List<Stroke>(_strokes) };
                var temp = SavePath + ".tmp";
                File.WriteAllText(temp, SketchSerializer.ToJson(sketch));
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(temp, SavePath);
                Status($"Saved {_strokes.Count} strokes");
                return true;
            }
            catch (Exception e)
            {
                Status($"Save failed: {e.Message}");
                return false;
            }
        }

        public bool Load()
        {
            EndStroke();
            if (!File.Exists(SavePath))
            {
                Status("Nothing saved yet");
                return false;
            }
            if (!SketchSerializer.TryFromJson(File.ReadAllText(SavePath), out var sketch, out var error))
            {
                Status($"Load failed: {error}");
                return false;
            }
            _history.Record(_strokes);
            ApplyStrokes(sketch.strokes);
            Status($"Loaded {sketch.strokes.Count} strokes");
            return true;
        }

        /// <summary>Writes an OBJ to the export folder and returns its path (null on failure).</summary>
        public string ExportObj()
        {
            EndStroke();
            if (_strokes.Count == 0)
            {
                Status("Nothing to export yet");
                return null;
            }
            try
            {
                Directory.CreateDirectory(ExportDirectory);
                var path = Path.Combine(ExportDirectory, $"sketch_{DateTime.Now:yyyyMMdd_HHmmss}.obj");
                File.WriteAllText(path, ObjExporter.Export(_strokes));
                Status($"Exported {Path.GetFileName(path)}");
                return path;
            }
            catch (Exception e)
            {
                Status($"Export failed: {e.Message}");
                return null;
            }
        }
    }
}
