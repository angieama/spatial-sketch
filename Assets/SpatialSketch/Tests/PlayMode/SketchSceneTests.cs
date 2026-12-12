using System.Collections;
using System.IO;
using NUnit.Framework;
using SpatialSketch.App;
using SpatialSketch.Drawing;
using SpatialSketch.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpatialSketch.Tests
{
    /// <summary>Loads the real scene in desktop mode and drives the canvas end to end.</summary>
    public class SketchSceneTests
    {
        SketchCanvas _canvas;
        string _tempDir;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("SpatialSketch");
            for (var i = 0; i < 5; i++) yield return null;
            _canvas = Object.FindAnyObjectByType<SketchCanvas>();
            // Never touch the user's real saves.
            _tempDir = Path.Combine(Path.GetTempPath(), "SpatialSketchTests_" + System.Guid.NewGuid().ToString("N"));
            _canvas.SaveDirectory = Path.Combine(_tempDir, "sketches");
            _canvas.ExportDirectory = Path.Combine(_tempDir, "exports");
        }

        [TearDown]
        public void Cleanup()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        IEnumerator DrawLine(Vector3 from, Vector3 to, int steps = 20)
        {
            _canvas.BeginStroke(from);
            for (var i = 1; i <= steps; i++)
            {
                _canvas.ExtendStroke(Vector3.Lerp(from, to, i / (float)steps));
                yield return null;
            }
            _canvas.EndStroke();
        }

        [Test]
        public void Scene_StartsInDesktopMode_WithPalette()
        {
            Assert.IsNotNull(_canvas);
            Assert.IsFalse(Object.FindAnyObjectByType<SketchBootstrap>().IsHeadsetMode);
            Assert.IsTrue(Object.FindAnyObjectByType<PalmPalette>().Visible, "Desktop palette should be visible");
            // 8 colours + 3 brush sizes + 6 actions.
            Assert.AreEqual(17, Object.FindObjectsByType<PaletteButton>(FindObjectsSortMode.None).Length);
        }

        [UnityTest]
        public IEnumerator Drawing_CreatesAMeshedStroke()
        {
            yield return DrawLine(new Vector3(0, 1.2f, 0.6f), new Vector3(0.3f, 1.3f, 0.6f));
            Assert.AreEqual(1, _canvas.Strokes.Count);
            Assert.Greater(_canvas.Strokes[0].Count, 10);
            yield return null;
            var view = Object.FindAnyObjectByType<StrokeView>();
            Assert.IsNotNull(view);
            Assert.Greater(view.GetComponent<MeshFilter>().sharedMesh.vertexCount, 100);
        }

        [UnityTest]
        public IEnumerator UndoRedoAndErase_Work()
        {
            yield return DrawLine(new Vector3(0, 1.2f, 0.6f), new Vector3(0.2f, 1.2f, 0.6f));
            yield return DrawLine(new Vector3(0, 1.4f, 0.6f), new Vector3(0.2f, 1.4f, 0.6f));
            Assert.AreEqual(2, _canvas.Strokes.Count);

            _canvas.Undo();
            Assert.AreEqual(1, _canvas.Strokes.Count);
            _canvas.Redo();
            Assert.AreEqual(2, _canvas.Strokes.Count);

            Assert.IsFalse(_canvas.EraseNearest(new Vector3(0.1f, 1.3f, 0.6f), 0.03f), "Nothing within 3 cm");
            Assert.IsTrue(_canvas.EraseNearest(new Vector3(0.1f, 1.41f, 0.6f), 0.03f));
            Assert.AreEqual(1, _canvas.Strokes.Count);
            Assert.AreEqual(1.2f, _canvas.Strokes[0].points[0].y, 1e-4f, "The upper stroke was erased");
            yield return null;
            Assert.AreEqual(1, Object.FindObjectsByType<StrokeView>(FindObjectsSortMode.None).Length);
        }

        [UnityTest]
        public IEnumerator SaveLoadAndExport_Work()
        {
            _canvas.SelectColor(2);
            yield return DrawLine(new Vector3(0, 1.2f, 0.6f), new Vector3(0.2f, 1.25f, 0.7f));
            Assert.IsTrue(_canvas.Save());

            _canvas.Clear();
            Assert.AreEqual(0, _canvas.Strokes.Count);
            Assert.IsTrue(_canvas.Load());
            Assert.AreEqual(1, _canvas.Strokes.Count);
            Assert.AreEqual(_canvas.Palette[2], _canvas.Strokes[0].color);

            var path = _canvas.ExportObj();
            Assert.IsTrue(File.Exists(path));
            StringAssert.Contains("o stroke_0", File.ReadAllText(path));
        }

        [UnityTest]
        public IEnumerator App_RunsWithoutErrors()
        {
            yield return new WaitForSeconds(1.5f);
        }
    }
}
