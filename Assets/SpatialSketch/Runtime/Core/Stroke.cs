using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpatialSketch.Core
{
    /// <summary>One brush stroke: an ordered polyline with a colour and radius. Points are in sketch space.</summary>
    [Serializable]
    public class Stroke
    {
        public string id = Guid.NewGuid().ToString("N").Substring(0, 10);
        public Color color = Color.white;
        public float radius = 0.004f;
        public List<Vector3> points = new List<Vector3>();

        public int Count => points.Count;

        /// <summary>
        /// Appends a point only if it is at least <paramref name="minSpacing"/> from the last one.
        /// Keeps meshes small and avoids degenerate segments when the hand is still.
        /// </summary>
        public bool TryAppend(Vector3 point, float minSpacing)
        {
            if (points.Count > 0 && (point - points[points.Count - 1]).sqrMagnitude < minSpacing * minSpacing)
                return false;
            points.Add(point);
            return true;
        }

        public float Length
        {
            get
            {
                var length = 0f;
                for (var i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);
                return length;
            }
        }

        /// <summary>Shortest distance from <paramref name="p"/> to the stroke's polyline.</summary>
        public float DistanceTo(Vector3 p)
        {
            if (points.Count == 0) return float.PositiveInfinity;
            if (points.Count == 1) return Vector3.Distance(p, points[0]);
            var best = float.PositiveInfinity;
            for (var i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var ab = points[i] - a;
                var t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector3.Distance(p, a + ab * t));
            }
            return best;
        }

        public Stroke Clone()
        {
            return new Stroke { id = id, color = color, radius = radius, points = new List<Vector3>(points) };
        }
    }

    [Serializable]
    public class Sketch
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public string savedAtUtc;
        public List<Stroke> strokes = new List<Stroke>();
    }

    public static class SketchSerializer
    {
        public static string ToJson(Sketch sketch)
        {
            sketch.version = Sketch.CurrentVersion;
            return JsonUtility.ToJson(sketch);
        }

        public static bool TryFromJson(string json, out Sketch sketch, out string error)
        {
            sketch = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "File is empty.";
                return false;
            }
            try
            {
                sketch = JsonUtility.FromJson<Sketch>(json);
            }
            catch (Exception e)
            {
                error = $"Corrupt sketch file: {e.Message}";
                return false;
            }
            if (sketch == null)
            {
                error = "Sketch could not be read.";
                return false;
            }
            if (sketch.version > Sketch.CurrentVersion)
            {
                error = $"Sketch version {sketch.version} is newer than this app supports.";
                sketch = null;
                return false;
            }
            sketch.strokes ??= new List<Stroke>();
            sketch.strokes.RemoveAll(s => s == null || s.points == null || s.points.Count == 0);
            return true;
        }
    }
}
