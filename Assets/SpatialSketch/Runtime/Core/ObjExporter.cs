using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SpatialSketch.Core
{
    /// <summary>
    /// Exports strokes as a Wavefront OBJ with per-vertex colours ("v x y z r g b"), which
    /// Blender, MeshLab and most viewers read. One named object per stroke.
    ///
    /// Unity is left-handed (+Z forward); OBJ tools expect right-handed, so X is mirrored and
    /// triangle winding flipped to keep faces pointing outwards after the conversion.
    /// </summary>
    public static class ObjExporter
    {
        public static string Export(IReadOnlyList<Stroke> strokes, int sides = 8)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# Spatial Sketch export");
            sb.AppendLine($"# strokes: {strokes.Count}");

            var vertexOffset = 1; // OBJ indices are 1-based and global across objects
            var data = new MeshData();
            for (var s = 0; s < strokes.Count; s++)
            {
                var stroke = strokes[s];
                TubeMeshBuilder.Build(stroke.points, stroke.radius, sides, into: data);
                if (data.Vertices.Count == 0) continue;

                sb.Append("o stroke_").Append(s).AppendLine();
                var c = stroke.color;
                foreach (var v in data.Vertices)
                {
                    sb.Append("v ")
                      .Append((-v.x).ToString("0.#####", inv)).Append(' ')
                      .Append(v.y.ToString("0.#####", inv)).Append(' ')
                      .Append(v.z.ToString("0.#####", inv)).Append(' ')
                      .Append(c.r.ToString("0.###", inv)).Append(' ')
                      .Append(c.g.ToString("0.###", inv)).Append(' ')
                      .Append(c.b.ToString("0.###", inv)).AppendLine();
                }
                foreach (var n in data.Normals)
                {
                    sb.Append("vn ")
                      .Append((-n.x).ToString("0.####", inv)).Append(' ')
                      .Append(n.y.ToString("0.####", inv)).Append(' ')
                      .Append(n.z.ToString("0.####", inv)).AppendLine();
                }
                for (var t = 0; t < data.Triangles.Count; t += 3)
                {
                    // Flip winding (a, c, b) because mirroring X flips handedness.
                    var a = data.Triangles[t] + vertexOffset;
                    var b = data.Triangles[t + 1] + vertexOffset;
                    var cc = data.Triangles[t + 2] + vertexOffset;
                    sb.Append("f ")
                      .Append(a).Append("//").Append(a).Append(' ')
                      .Append(cc).Append("//").Append(cc).Append(' ')
                      .Append(b).Append("//").Append(b).AppendLine();
                }
                vertexOffset += data.Vertices.Count;
            }
            return sb.ToString();
        }
    }
}
