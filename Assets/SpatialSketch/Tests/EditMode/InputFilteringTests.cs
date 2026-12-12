using NUnit.Framework;
using SpatialSketch.Core;
using UnityEngine;

namespace SpatialSketch.Tests
{
    public class PinchDetectorTests
    {
        [Test]
        public void StartsBelowStartThreshold_AndEndsAboveEndThreshold()
        {
            var p = new PinchDetector(0.02f, 0.035f);
            Assert.AreEqual(PinchEvent.None, p.Update(true, 0.05f));
            Assert.AreEqual(PinchEvent.Started, p.Update(true, 0.015f));
            Assert.IsTrue(p.IsPinching);
            Assert.AreEqual(PinchEvent.Ended, p.Update(true, 0.04f));
            Assert.IsFalse(p.IsPinching);
        }

        [Test]
        public void Hysteresis_IgnoresJitterBetweenThresholds()
        {
            var p = new PinchDetector(0.02f, 0.035f);
            p.Update(true, 0.01f);
            // Fingers wobble between the two thresholds: the stroke must not break.
            foreach (var d in new[] { 0.025f, 0.019f, 0.03f, 0.021f, 0.034f })
                Assert.AreEqual(PinchEvent.None, p.Update(true, d));
            Assert.IsTrue(p.IsPinching);
        }

        [Test]
        public void ShortTrackingLoss_IsTolerated_LongLossEndsPinch()
        {
            var p = new PinchDetector(0.02f, 0.035f, lostFramesTolerance: 2);
            p.Update(true, 0.01f);
            Assert.AreEqual(PinchEvent.None, p.Update(false, 0f));
            Assert.AreEqual(PinchEvent.None, p.Update(false, 0f));
            Assert.AreEqual(PinchEvent.Ended, p.Update(false, 0f));
        }

        [Test]
        public void TrackingLossCounter_ResetsWhenTrackingReturns()
        {
            var p = new PinchDetector(0.02f, 0.035f, lostFramesTolerance: 2);
            p.Update(true, 0.01f);
            p.Update(false, 0f);
            p.Update(false, 0f);
            p.Update(true, 0.01f);
            Assert.AreEqual(PinchEvent.None, p.Update(false, 0f));
            Assert.IsTrue(p.IsPinching);
        }

        [Test]
        public void NotTracked_WhileOpen_NeverStarts()
        {
            var p = new PinchDetector();
            Assert.AreEqual(PinchEvent.None, p.Update(false, 0f));
            Assert.IsFalse(p.IsPinching);
        }
    }

    public class OneEuroFilterTests
    {
        const float Dt = 1f / 72f; // Quest frame time

        [Test]
        public void FirstSample_PassesThrough()
        {
            var f = new OneEuroFilter();
            Assert.AreEqual(new Vector3(1, 2, 3), f.Filter(new Vector3(1, 2, 3), Dt));
        }

        [Test]
        public void ConstantSignal_StaysConstant()
        {
            var f = new OneEuroFilter();
            var v = new Vector3(0.3f, 1.2f, 0.5f);
            for (var i = 0; i < 100; i++) f.Filter(v, Dt);
            Assert.Less(Vector3.Distance(f.Value, v), 1e-5f);
        }

        [Test]
        public void JitterAtRest_IsReduced()
        {
            var f = new OneEuroFilter();
            var rng = new System.Random(42);
            float rawError = 0, filteredError = 0;
            for (var i = 0; i < 500; i++)
            {
                var noise = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.004f;
                var output = f.Filter(noise, Dt);
                if (i < 50) continue;
                rawError += noise.magnitude;
                filteredError += output.magnitude;
            }
            Assert.Less(filteredError, rawError * 0.5f, "Filter should at least halve 4 mm tracking jitter");
        }

        [Test]
        public void FastMotion_HasSmallLag()
        {
            // Moving at 1 m/s: after settling, the filtered point should trail by under 2 cm.
            var f = new OneEuroFilter();
            var x = Vector3.zero;
            for (var i = 0; i < 72; i++)
            {
                x += Vector3.right * Dt;
                f.Filter(x, Dt);
            }
            Assert.Less(Vector3.Distance(f.Value, x), 0.02f);
        }

        [Test]
        public void Reset_ForgetsHistory()
        {
            var f = new OneEuroFilter();
            f.Filter(Vector3.zero, Dt);
            f.Reset();
            Assert.AreEqual(Vector3.one, f.Filter(Vector3.one, Dt));
        }
    }

    public class FacingDetectorTests
    {
        [Test]
        public void ShowsWhenPalmFacesHead_WithHysteresis()
        {
            var d = new FacingDetector(0.65f, 0.4f);
            var toHead = Vector3.forward;
            Assert.IsFalse(d.Update(true, Vector3.down, toHead));
            Assert.IsTrue(d.Update(true, Vector3.forward, toHead));
            // 60° off: dot 0.5 — below show threshold but above hide threshold, so it stays visible.
            var tilted = Quaternion.Euler(60f, 0, 0) * Vector3.forward;
            Assert.IsTrue(d.Update(true, tilted, toHead));
            Assert.IsFalse(d.Update(true, Vector3.back, toHead));
        }

        [Test]
        public void HidesWhenTrackingLost()
        {
            var d = new FacingDetector();
            d.Update(true, Vector3.forward, Vector3.forward);
            Assert.IsFalse(d.Update(false, Vector3.forward, Vector3.forward));
        }
    }
}
