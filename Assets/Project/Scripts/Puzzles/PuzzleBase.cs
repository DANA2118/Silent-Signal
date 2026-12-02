using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace SilentSignal
{
    /// <summary>Base class for every puzzle (Member C). Call MarkSolved() when the player wins.
    /// Other systems only need IsSolved("puzzle_id") or the OnPuzzleSolved event, never the puzzle itself.</summary>
    public abstract class PuzzleBase : MonoBehaviour
    {
        public string puzzleId = "puzzle";
        public UnityEvent onSolved;

        static readonly HashSet<string> SolvedIds = new HashSet<string>();

        public bool Solved { get { return SolvedIds.Contains(puzzleId); } }
        public static bool IsSolved(string id) { return SolvedIds.Contains(id); }
        public static void ResetAll() { SolvedIds.Clear(); }

        protected void MarkSolved()
        {
            if (!SolvedIds.Add(puzzleId)) return;
            if (onSolved != null) onSolved.Invoke();
            GameEvents.PuzzleSolved(puzzleId);
        }

        public virtual void ResetPuzzle() { SolvedIds.Remove(puzzleId); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { SolvedIds.Clear(); }
    }
}
