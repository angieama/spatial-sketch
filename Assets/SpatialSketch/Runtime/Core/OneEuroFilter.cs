using UnityEngine;

namespace SpatialSketch.Core
{
    /// <summary>
    /// One Euro filter (Casiez et al., CHI 2012) for 3D points.
    ///
    /// Hand tracking jitters by a few millimetres. A fixed low-pass filter either leaves the
    /// jitter (slow strokes look shaky) or adds lag (fast strokes trail behind the fingers).
    /// The One Euro filter adapts: strong smoothing when the hand moves slowly, little when it
    /// moves fast. That is exactly the trade-off drawing needs.
    /// </summary>
    public class OneEuroFilter
    {
        public float MinCutoff { get; set; }
        public float Beta { get; set; }
        public float DerivativeCutoff { get; set; }

        bool _initialized;
        Vector3 _value;
        Vector3 _derivative;

        /// <param name="minCutoff">Hz. Lower = smoother at rest, more lag.</param>
        /// <param name="beta">How fast the cutoff rises with speed. Higher = less lag when moving.</param>
        public OneEuroFilter(float minCutoff = 1.5f, float beta = 8f, float derivativeCutoff = 1f)
        {
            MinCutoff = minCutoff;
            Beta = beta;
            DerivativeCutoff = derivativeCutoff;
        }

        public Vector3 Value => _value;

        public void Reset() => _initialized = false;

        public Vector3 Filter(Vector3 x, float deltaTime)
        {
            if (!_initialized || deltaTime <= 0f)
            {
                _initialized = true;
                _value = x;
                _derivative = Vector3.zero;
                return x;
            }

            var rawDerivative = (x - _value) / deltaTime;
            _derivative = Vector3.Lerp(_derivative, rawDerivative, Alpha(DerivativeCutoff, deltaTime));

            var cutoff = MinCutoff + Beta * _derivative.magnitude;
            _value = Vector3.Lerp(_value, x, Alpha(cutoff, deltaTime));
            return _value;
        }

        static float Alpha(float cutoff, float deltaTime)
        {
            var tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / deltaTime);
        }
    }
}
