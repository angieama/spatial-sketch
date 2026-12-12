using System.Collections.Generic;

namespace SpatialSketch.Core
{
    /// <summary>
    /// Undo/redo over the list of strokes. Strokes are never edited after they are finished,
    /// so a snapshot is just a list of references — cheap even for long sessions.
    /// </summary>
    public class SketchHistory
    {
        readonly List<List<Stroke>> _undo = new List<List<Stroke>>();
        readonly Stack<List<Stroke>> _redo = new Stack<List<Stroke>>();
        readonly int _capacity;

        public SketchHistory(int capacity = 100) => _capacity = capacity < 1 ? 1 : capacity;

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;
        public int UndoCount => _undo.Count;

        /// <summary>Call with the stroke list as it was *before* a change.</summary>
        public void Record(IReadOnlyList<Stroke> before)
        {
            _undo.Add(new List<Stroke>(before));
            if (_undo.Count > _capacity) _undo.RemoveAt(0);
            _redo.Clear();
        }

        public bool TryUndo(IReadOnlyList<Stroke> current, out List<Stroke> restored)
        {
            restored = null;
            if (!CanUndo) return false;
            restored = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Push(new List<Stroke>(current));
            return true;
        }

        public bool TryRedo(IReadOnlyList<Stroke> current, out List<Stroke> restored)
        {
            restored = null;
            if (!CanRedo) return false;
            restored = _redo.Pop();
            _undo.Add(new List<Stroke>(current));
            return true;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }
}
