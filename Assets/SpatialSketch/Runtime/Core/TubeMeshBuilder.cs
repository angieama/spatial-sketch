using System.Collections.Generic;
using UnityEngine;

namespace SpatialSketch.Core
{
    /// <summary>Plain mesh arrays, so geometry can be unit-tested without creating Unity objects.</summary>
    public class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> UVs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            UVs.Clear();
            Triangles.Clear();
        }

        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear();
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, UVs);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
        }
    }

    /// <summary>
    /// Sweeps a circle along a polyline to make a tube, with rounded-off flat caps.
    ///
    /// Ring orientation uses parallel transport (rotating the previous frame by the minimal
    /// rotation between tangents) rather than a fixed "up" vector, so tubes never twist or
    /// pinch when a stroke turns vertical — a classic bug in naive implementations.
    /// Ends taper slightly so strokes look like ink rather than pipes.
    /// </summary>
    public static class TubeMeshBuilder
    {
        public static MeshData Build(IReadOnlyList<Vector3> points, float radius, int sides = 8, float taper = 0.35f, MeshData into = null)
        {
            var data = into ?? new MeshData();
            data.Clear();
            sides = Mathf.Max(3, sides);
            var count = points.Count;
            if (count == 0) return data;

            if (count == 1)
            {
                AddSphere(data, points[0], radius, sides);
                return data;
            }

            // Arc length for UVs and tapering.
            var arc = new float[count];
            for (var i = 1; i < count; i++) arc[i] = arc[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            var total = Mathf.Max(arc[count - 1], 1e-6f);
            var taperLength = Mathf.Min(total * 0.5f, radius * 6f);

            // Initial frame.
            var tangent = Tangent(points, 0);
            var normal = AnyPerpendicular(tangent);

            for (var i = 0; i < count; i++)
            {
                var t = Tangent(points, i);
                if (i > 0)
                {
                    // Parallel transport: rotate the previous normal by the rotation between tangents.
                    var rotation = Quaternion.FromToRotation(tangent, t);
                    normal = (rotation * normal).normalized;
                    normal = Vector3.ProjectOnPlane(normal, t).normalized;
                    if (normal.sqrMagnitude < 1e-6f) normal = AnyPerpendicular(t);
                }
                tangent = t;
                var binormal = Vector3.Cross(tangent, normal);

                var fromStart = arc[i];
                var fromEnd = total - arc[i];
                var edge = Mathf.Min(fromStart, fromEnd);
                var scale = taperLength > 0f ? Mathf.Lerp(1f - taper, 1f, Mathf.Clamp01(edge / taperLength)) : 1f;
                var r = radius * scale;

                for (var s = 0; s <= sides; s++) // duplicate seam vertex for clean UVs
                {
                    var angle = s / (float)sides * Mathf.PI * 2f;
                    var dir = normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle);
                    data.Vertices.Add(points[i] + dir * r);
                    data.Normals.Add(dir);
                    data.UVs.Add(new Vector2(s / (float)sides, arc[i] / total));
                }
            }

            var ring = sides + 1;
            for (var i = 0; i < count - 1; i++)
            {
                var a = i * ring;
                var b = (i + 1) * ring;
                for (var s = 0; s < sides; s++)
                {
                    // Clockwise when seen from outside (Unity's front face).
                    data.Triangles.Add(a + s);
                    data.Triangles.Add(a + s + 1);
                    data.Triangles.Add(b + s);

                    data.Triangles.Add(a + s + 1);
                    data.Triangles.Add(b + s + 1);
                    data.Triangles.Add(b + s);
                }
            }

            AddCap(data, 0, ring, sides, -Tangent(points, 0), points[0], reverse: true);
            AddCap(data, (count - 1) * ring, ring, sides, Tangent(points, count - 1), points[count - 1], reverse: false);
            return data;
        }

        static Vector3 Tangent(IReadOnlyList<Vector3> p, int i)
        {
            var last = p.Count - 1;
            Vector3 t;
            if (i == 0) t = p[1] - p[0];
            else if (i == last) t = p[last] - p[last - 1];
            else t = (p[i + 1] - p[i]).normalized + (p[i] - p[i - 1]).normalized;
            if (t.sqrMagnitude < 1e-12f) t = i > 0 ? p[i] - p[i - 1] : Vector3.forward;
            return t.sqrMagnitude < 1e-12f ? Vector3.forward : t.normalized;
        }

        static Vector3 AnyPerpendicular(Vector3 t)
        {
            var reference = Mathf.Abs(Vector3.Dot(t, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(t, reference).normalized;
        }

        /// <summary>Flat cap: a centre vertex fanned to the ring (ring vertices copied so normals face outwards).</summary>
        static void AddCap(MeshData data, int ringStart, int ring, int sides, Vector3 normal, Vector3 center, bool reverse)
        {
            var centerIndex = data.Vertices.Count;
            data.Vertices.Add(center);
            data.Normals.Add(normal);
            data.UVs.Add(new Vector2(0.5f, reverse ? 0f : 1f));
            var first = data.Vertices.Count;
            for (var s = 0; s < sides; s++)
            {
                data.Vertices.Add(data.Vertices[ringStart + s]);
                data.Normals.Add(normal);
                data.UVs.Add(data.UVs[ringStart + s]);
            }
            for (var s = 0; s < sides; s++)
            {
                var a = first + s;
                var b = first + (s + 1) % sides;
                data.Triangles.Add(centerIndex);
                data.Triangles.Add(reverse ? b : a);
                data.Triangles.Add(reverse ? a : b);
            }
        }

        static void AddSphere(MeshData data, Vector3 center, float radius, int sides)
        {
            var stacks = Mathf.Max(2, sides / 2);
            for (var y = 0; y <= stacks; y++)
            {
                var v = y / (float)stacks;
                var phi = v * Mathf.PI;
                for (var x = 0; x <= sides; x++)
                {
                    var u = x / (float)sides;
                    var theta = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    data.Vertices.Add(center + n * radius);
                    data.Normals.Add(n);
                    data.UVs.Add(new Vector2(u, v));
                }
            }
            var row = sides + 1;
            for (var y = 0; y < stacks; y++)
            for (var x = 0; x < sides; x++)
            {
                var a = y * row + x;
                var b = a + row;
                data.Triangles.Add(a);
                data.Triangles.Add(a + 1);
                data.Triangles.Add(b);
                data.Triangles.Add(a + 1);
                data.Triangles.Add(b + 1);
                data.Triangles.Add(b);
            }
        }
    }
}
