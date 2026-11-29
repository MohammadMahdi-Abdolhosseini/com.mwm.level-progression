using System;

namespace Mwm.LevelProgression
{
    /// <summary>Immutable completion record for one level.</summary>
    [Serializable]
    public sealed class LevelProgress
    {
        public bool Completed;
        /// <summary>Best star count, or -1 when stars are disabled or the level has no score.</summary>
        public int BestStars = -1;
    }
}
