using System;
using System.Collections.Generic;

namespace Mwm.LevelProgression
{
    [Serializable]
    internal sealed class KeyedLevelProgressionData
    {
        public int SchemaVersion;
        public string CatalogVersion;
        public string SelectedLevelId;
        public Dictionary<string, LevelProgress> Progress;
        public HashSet<string> EarnedUnlocks;

        public KeyedLevelProgressionData() { }
    }
}
