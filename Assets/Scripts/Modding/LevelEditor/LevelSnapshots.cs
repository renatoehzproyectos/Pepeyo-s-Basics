using System.Collections.Generic;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>Undo / redo as whole-level JSON snapshots (small enough: a 50x50 level is ~100 KB).</summary>
    public class LevelSnapshots
    {
        private readonly List<string> undo = new List<string>(), redo = new List<string>();
        private const int Max = 40;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public void Push(LevelData d) { undo.Add(JsonUtility.ToJson(d)); if (undo.Count > Max) undo.RemoveAt(0); redo.Clear(); }

        public void DropLast() { if (undo.Count > 0) undo.RemoveAt(undo.Count - 1); }

        public LevelData Undo(LevelData current)
        {
            if (undo.Count == 0) return null;
            redo.Add(JsonUtility.ToJson(current));
            var s = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            return JsonUtility.FromJson<LevelData>(s);
        }

        public LevelData Redo(LevelData current)
        {
            if (redo.Count == 0) return null;
            undo.Add(JsonUtility.ToJson(current));
            var s = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
            return JsonUtility.FromJson<LevelData>(s);
        }
    }
}
