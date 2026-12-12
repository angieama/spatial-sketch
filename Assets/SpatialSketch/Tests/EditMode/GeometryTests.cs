using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Xml;
using NUnit.Framework;
using SpatialSketch.Core;
using SpatialSketch.Editor;
using UnityEngine;

namespace SpatialSketch.Tests
{
    public class StrokeTests
    {
        [Test]
        public void TryAppend_EnforcesMinimumSpacing()
        {
            var s = new Stroke();
            Assert.IsTrue(s.TryAppend(Vector3.zero, 0.01f));
            Assert.IsFalse(s.TryAppend(new Vector3(0.005f, 0, 0), 0.01f));
            Assert.IsTrue(s.TryAppend(new Vector3(0.011f, 0, 0), 0.01f));
            Assert.AreEqual(2, s.Count);
        }

        [Test]
        public void DistanceTo_MeasuresToSegments_NotJustPoints()
        {
            var s = new Stroke { points = { Vector3.zero, new Vector3(1, 0, 0) } };
            Assert.AreEqual(0.1f, s.DistanceTo(new Vector3(0.5f, 0.1f, 0)), 1e-5f);
            Assert.AreEqual(1f, s.DistanceTo(new Vector3(2f, 0, 0)), 1e-5f);
        }

        [Test]
        public void Length_SumsSegments()
        {
            var s = new Stroke { points = { Vector3.zero, Vector3.right, Vector3.right + Vector3.up } };
            Assert.AreEqual(2f, s.Length, 1e-5f);
        }
    }

    public class TubeMeshBuilderTests
    {
        static List<Vector3> Line(int n, Vector3 dir) => Enumerable.Range(0, n).Select(i => dir * (i * 0.01f)).ToList();

        static List<Vector3> Helix(int n) => Enumerable.Range(0, n)
            .Select(i => new Vector3(Mathf.Cos(i * 0.2f) * 0.1f, i * 0.005f, Mathf.Sin(i * 0.2f) * 0.1f)).ToList();

        [Test]
        public void EmptyInput_GivesEmptyMesh()
        {
            var d = TubeMeshBuilder.Build(new List<Vector3>(), 0.01f);
            Assert.AreEqual(0, d.Vertices.Count);
            Assert.AreEqual(0, d.Triangles.Count);
        }

        [Test]
        public void SinglePoint_BecomesADot()
        {
            var d = TubeMeshBuilder.Build(new List<Vector3> { Vector3.one }, 0.01f, 8);
            Assert.Greater(d.Triangles.Count, 0);
            foreach (var v in d.Vertices) Assert.AreEqual(0.01f, Vector3.Distance(v, Vector3.one), 1e-5f);
        }

        [TestCase(2, 8)]
        [TestCase(10, 8)]
        [TestCase(50, 12)]
        public void VertexAndTriangleCounts_MatchTopology(int points, int sides)
        {
            var d = TubeMeshBuilder.Build(Line(points, Vector3.forward), 0.01f, sides);
            var ringVertices = points * (sides + 1);
            var capVertices = 2 * (sides + 1);
            Assert.AreEqual(ringVertices + capVertices, d.Vertices.Count);
            var bodyTriangles = (points - 1) * sides * 2;
            var capTriangles = 2 * sides;
            Assert.AreEqual((bodyTriangles + capTriangles) * 3, d.Triangles.Count);
            Assert.AreEqual(d.Vertices.Count, d.Normals.Count);
            Assert.AreEqual(d.Vertices.Count, d.UVs.Count);
        }

        [Test]
        public void AllIndices_AreInRange_AndNoNaNs()
        {
            var d = TubeMeshBuilder.Build(Helix(120), 0.005f, 10);
            Assert.IsTrue(d.Triangles.All(i => i >= 0 && i < d.Vertices.Count));
            Assert.IsTrue(d.Vertices.All(v => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)));
            Assert.IsTrue(d.Normals.All(n => Mathf.Abs(n.magnitude - 1f) < 1e-3f));
        }

        [TestCase(0)] // straight along Z
        [TestCase(1)] // straight up – the classic twisting / degenerate case
        [TestCase(2)] // helix
        [TestCase(3)] // single point (dot)
        public void Triangles_FaceOutwards(int shape)
        {
            var pts = shape == 0 ? Line(20, Vector3.forward)
                : shape == 1 ? Line(20, Vector3.up)
                : shape == 2 ? Helix(80)
                : new List<Vector3> { Vector3.one };
            var d = TubeMeshBuilder.Build(pts, 0.01f, 8, taper: 0f);
            for (var t = 0; t < d.Triangles.Count; t += 3)
            {
                int a = d.Triangles[t], b = d.Triangles[t + 1], c = d.Triangles[t + 2];
                // Unity's front face normal is Cross(b - a, c - a) for clockwise winding.
                var face = Vector3.Cross(d.Vertices[b] - d.Vertices[a], d.Vertices[c] - d.Vertices[a]);
                if (face.sqrMagnitude < 1e-14f) continue;
                var avgNormal = d.Normals[a] + d.Normals[b] + d.Normals[c];
                Assert.Greater(Vector3.Dot(face, avgNormal), 0f, $"Triangle {t / 3} faces inwards");
            }
        }

        [Test]
        public void Radius_IsRespected_AndEndsTaper()
        {
            var pts = Line(100, Vector3.forward);
            var d = TubeMeshBuilder.Build(pts, 0.01f, 8, taper: 0.5f);
            var ring = 9;
            float RingRadius(int i) => Vector3.Distance(d.Vertices[i * ring], pts[i]);
            Assert.AreEqual(0.01f, RingRadius(50), 1e-4f);
            Assert.AreEqual(0.005f, RingRadius(0), 1e-4f);
            Assert.AreEqual(0.005f, RingRadius(99), 1e-4f);
        }

        [Test]
        public void ParallelTransport_DoesNotTwistOnStraightLines()
        {
            // On a straight line every ring should be oriented identically.
            var d = TubeMeshBuilder.Build(Line(30, new Vector3(1, 1, 0).normalized), 0.01f, 8, taper: 0f);
            var firstNormal = d.Normals[0];
            for (var i = 1; i < 30; i++)
                Assert.Greater(Vector3.Dot(firstNormal, d.Normals[i * 9]), 0.999f, $"Ring {i} twisted");
        }
    }

    public class ObjExporterTests
    {
        static List<Stroke> Sample() => new List<Stroke>
        {
            new Stroke { color = Color.red, radius = 0.01f, points = { Vector3.zero, Vector3.forward * 0.1f, new Vector3(0.05f, 0, 0.15f) } },
            new Stroke { color = Color.blue, radius = 0.005f, points = { Vector3.up } },
        };

        [Test]
        public void Export_HasOneObjectPerStroke_AndValidIndices()
        {
            var obj = ObjExporter.Export(Sample(), 8);
            var lines = obj.Split('\n').Select(l => l.Trim()).ToList();
            Assert.AreEqual(2, lines.Count(l => l.StartsWith("o ")));

            var vertexCount = lines.Count(l => l.StartsWith("v "));
            var faces = lines.Where(l => l.StartsWith("f ")).ToList();
            Assert.Greater(faces.Count, 0);
            foreach (var f in faces)
            {
                foreach (var part in f.Substring(2).Split(' '))
                {
                    var index = int.Parse(part.Split('/')[0], CultureInfo.InvariantCulture);
                    Assert.That(index, Is.InRange(1, vertexCount));
                }
            }
        }

        [Test]
        public void Export_WritesVertexColours()
        {
            var obj = ObjExporter.Export(Sample(), 8);
            var firstVertex = obj.Split('\n').First(l => l.StartsWith("v ")).Trim().Split(' ');
            Assert.AreEqual(7, firstVertex.Length, "v x y z r g b");
            Assert.AreEqual("1", firstVertex[4]);
            Assert.AreEqual("0", firstVertex[5]);
        }

        [Test]
        public void Export_UsesDotDecimalsRegardlessOfLocale()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE"); // uses commas
                var obj = ObjExporter.Export(Sample(), 8);
                var v = obj.Split('\n').First(l => l.StartsWith("v "));
                StringAssert.DoesNotContain(",", v);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }
    }

    public class PersistenceTests
    {
        [Test]
        public void Sketch_RoundTripsThroughJson()
        {
            var sketch = new Sketch { strokes = { new Stroke { color = Color.green, radius = 0.007f, points = { Vector3.one, Vector3.zero } } } };
            Assert.IsTrue(SketchSerializer.TryFromJson(SketchSerializer.ToJson(sketch), out var back, out var error), error);
            Assert.AreEqual(1, back.strokes.Count);
            Assert.AreEqual(Color.green, back.strokes[0].color);
            Assert.AreEqual(0.007f, back.strokes[0].radius, 1e-6f);
            Assert.AreEqual(Vector3.one, back.strokes[0].points[0]);
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{\"version\":99}")]
        public void BadFiles_AreRejectedWithoutThrowing(string json)
        {
            Assert.IsFalse(SketchSerializer.TryFromJson(json, out var sketch, out var error));
            Assert.IsNull(sketch);
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void EmptyStrokes_AreDroppedOnLoad()
        {
            var json = "{\"version\":1,\"strokes\":[{\"points\":[]},{\"points\":[{\"x\":1,\"y\":2,\"z\":3}]}]}";
            Assert.IsTrue(SketchSerializer.TryFromJson(json, out var sketch, out _));
            Assert.AreEqual(1, sketch.strokes.Count);
        }

        [Test]
        public void History_UndoRedo()
        {
            var h = new SketchHistory();
            var a = new Stroke();
            var b = new Stroke();
            var current = new List<Stroke>();
            h.Record(current); current = new List<Stroke> { a };
            h.Record(current); current = new List<Stroke> { a, b };

            Assert.IsTrue(h.TryUndo(current, out current));
            CollectionAssert.AreEqual(new[] { a }, current);
            Assert.IsTrue(h.TryRedo(current, out current));
            CollectionAssert.AreEqual(new[] { a, b }, current);
            h.Record(current);
            Assert.IsFalse(h.CanRedo);
        }

        [Test]
        public void Manifest_GetsHandTrackingDeclarations_Once()
        {
            var doc = new XmlDocument();
            doc.LoadXml("<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" package=\"x\"><application/></manifest>");
            Assert.IsTrue(HandTrackingManifest.Patch(doc));
            Assert.IsFalse(HandTrackingManifest.Patch(doc), "Second patch must not duplicate entries");
            var xml = doc.OuterXml;
            StringAssert.Contains(HandTrackingManifest.Permission, xml);
            StringAssert.Contains(HandTrackingManifest.Feature, xml);
            Assert.AreEqual(1, doc.SelectNodes("/manifest/uses-feature").Count);
        }
    }
}
