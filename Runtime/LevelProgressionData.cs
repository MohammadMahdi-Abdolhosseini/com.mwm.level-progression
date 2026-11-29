using System;
using System.Collections.Generic;

namespace Mwm.LevelProgression
{
    /// <summary>Persisted progression snapshot. Level indexes are zero-based.</summary>
    [Serializable]
    public sealed class LevelProgressionData
    {
        public int CurrentLevelIndex;
        public int HighestUnlockedLevelIndex;
        public List<LevelProgress> Levels = new List<LevelProgress>();
    }
}
