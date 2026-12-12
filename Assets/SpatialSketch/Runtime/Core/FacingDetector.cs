using UnityEngine;

namespace SpatialSketch.Core
{
    /// <summary>
    /// Decides whether a palm is turned towards the user's face, with hysteresis so the palm
    /// palette doesn't flicker on and off as the wrist wobbles near the threshold.
    /// </summary>
    public class FacingDetector
    {
        public float ShowAbove { get; }
        public float HideBelow { get; }
        public bool IsFacing { get; private set; }

        public FacingDetector(float showAbove = 0.65f, float hideBelow = 0.4f)
        {
            ShowAbove = showAbove;
            HideBelow = Mathf.Min(hideBelow, showAbove);
        }

        /// <param name="palmDirection">Direction the palm faces (out of the palm).</param>
        /// <param name="palmToHead">Vector from the palm to the user's head.</param>
        public bool Update(bool tracked, Vector3 palmDirection, Vector3 palmToHead)
        {
            if (!tracked || palmToHead.sqrMagnitude < 1e-8f || palmDirection.sqrMagnitude < 1e-8f)
            {
                IsFacing = false;
                return false;
            }
            var dot = Vector3.Dot(palmDirection.normalized, palmToHead.normalized);
            if (!IsFacing && dot >= ShowAbove) IsFacing = true;
            else if (IsFacing && dot < HideBelow) IsFacing = false;
            return IsFacing;
        }
    }
}
