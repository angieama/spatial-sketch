namespace SpatialSketch.Core
{
    public enum PinchEvent
    {
        None,
        Started,
        Ended,
    }

    /// <summary>
    /// Turns the thumb-to-index distance into a stable pinch state.
    ///
    /// Two thresholds (hysteresis) stop the state flickering when the fingers hover near
    /// the boundary, which would otherwise break one stroke into many short ones.
    /// A short grace period also survives single frames of lost tracking mid-stroke.
    /// </summary>
    public class PinchDetector
    {
        public float StartDistance { get; }
        public float EndDistance { get; }
        public int LostFramesTolerance { get; }

        public bool IsPinching { get; private set; }

        int _lostFrames;

        public PinchDetector(float startDistance = 0.018f, float endDistance = 0.035f, int lostFramesTolerance = 3)
        {
            StartDistance = startDistance;
            EndDistance = endDistance < startDistance ? startDistance : endDistance;
            LostFramesTolerance = lostFramesTolerance < 0 ? 0 : lostFramesTolerance;
        }

        /// <summary>Feed one frame of tracking. Returns Started/Ended on the frame the state changes.</summary>
        public PinchEvent Update(bool tracked, float distance)
        {
            if (!tracked)
            {
                if (!IsPinching) return PinchEvent.None;
                _lostFrames++;
                if (_lostFrames <= LostFramesTolerance) return PinchEvent.None;
                return End();
            }

            _lostFrames = 0;
            if (!IsPinching && distance <= StartDistance)
            {
                IsPinching = true;
                return PinchEvent.Started;
            }
            if (IsPinching && distance >= EndDistance) return End();
            return PinchEvent.None;
        }

        PinchEvent End()
        {
            IsPinching = false;
            _lostFrames = 0;
            return PinchEvent.Ended;
        }

        public void Reset()
        {
            IsPinching = false;
            _lostFrames = 0;
        }
    }
}
