using System;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Persistence;

namespace Mwm.LevelProgression
{
    /// <summary>Owns selection, sequential unlocking, and saved completion for an ordered level catalog.</summary>
    public sealed class LevelProgressionService
    {
        private const string DefaultCollection = "level_progression";
        private const string DefaultKey = "progress";

        private readonly ISaveStore store;
        private readonly SaveAddress address;
        private readonly int levelCount;
        private readonly int starCount;
        private readonly SemaphoreSlim mutationGate = new SemaphoreSlim(1, 1);
        private volatile LevelProgressionData data;

        public int LevelCount => levelCount;
        public int StarCount => starCount;
        public int CurrentLevelIndex => EnsureLoaded().CurrentLevelIndex;
        public int HighestUnlockedLevelIndex => EnsureLoaded().HighestUnlockedLevelIndex;

        public LevelProgressionService(ISaveStore store, int levelCount, int starCount = 3,
            string collection = DefaultCollection, string key = DefaultKey)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (levelCount <= 0) throw new ArgumentOutOfRangeException(nameof(levelCount), "At least one level is required.");
            if (starCount < 0 || starCount > 3) throw new ArgumentOutOfRangeException(nameof(starCount), "Star count must be between zero and three.");

            this.store = store;
            this.levelCount = levelCount;
            this.starCount = starCount;
            address = new SaveAddress(collection, key);
        }

        public async Task LoadAsync(CancellationToken cancellationToken = default)
        {
            await mutationGate.WaitAsync(cancellationToken);
            try
            {
                SaveReadResult<LevelProgressionData> result = await store.LoadAsync<LevelProgressionData>(address, cancellationToken);
                LevelProgressionData candidate = result.Found && result.Value != null
                    ? Normalize(Clone(result.Value))
                    : CreateNew();
                if (!result.Found || result.Value == null)
                    await store.SaveAsync(address, candidate, cancellationToken);
                data = candidate;
            }
            finally { mutationGate.Release(); }
        }

        public async Task<bool> SelectLevelAsync(int index, CancellationToken cancellationToken = default)
        {
            await mutationGate.WaitAsync(cancellationToken);
            try
            {
                LevelProgressionData current = EnsureLoaded();
                if (!IsValidIndex(index) || index > current.HighestUnlockedLevelIndex) return false;
                if (current.CurrentLevelIndex == index) return true;
                LevelProgressionData candidate = Clone(current);
                candidate.CurrentLevelIndex = index;
                await store.SaveAsync(address, candidate, cancellationToken);
                data = candidate;
                return true;
            }
            finally { mutationGate.Release(); }
        }

        public bool IsUnlocked(int index) => IsValidIndex(index) && index <= EnsureLoaded().HighestUnlockedLevelIndex;

        public LevelProgress GetProgress(int index)
        {
            if (!IsValidIndex(index)) throw new ArgumentOutOfRangeException(nameof(index));
            return CloneProgress(EnsureLoaded().Levels[index]);
        }

        public async Task CompleteLevelAsync(int index, int earnedStars = -1, CancellationToken cancellationToken = default)
        {
            await mutationGate.WaitAsync(cancellationToken);
            try
            {
                LevelProgressionData current = EnsureLoaded();
                if (!IsValidIndex(index)) throw new ArgumentOutOfRangeException(nameof(index));
                if (index > current.HighestUnlockedLevelIndex) throw new InvalidOperationException("A locked level cannot be completed.");
                if (starCount == 0 && earnedStars > 0)
                    throw new ArgumentException("Stars are disabled for this progression service.", nameof(earnedStars));
                if (starCount > 0 && (earnedStars < -1 || earnedStars > starCount))
                    throw new ArgumentOutOfRangeException(nameof(earnedStars), "Earned stars must be between zero and the configured star count.");

                LevelProgressionData candidate = Clone(current);
                LevelProgress progress = candidate.Levels[index];
                progress.Completed = true;
                if (starCount > 0 && earnedStars >= 0)
                    progress.BestStars = Math.Max(progress.BestStars, earnedStars);
                if (index == candidate.HighestUnlockedLevelIndex && index + 1 < levelCount)
                    candidate.HighestUnlockedLevelIndex++;
                await store.SaveAsync(address, candidate, cancellationToken);
                data = candidate;
            }
            finally { mutationGate.Release(); }
        }

        private static LevelProgressionData Clone(LevelProgressionData source)
        {
            var copy = new LevelProgressionData
            {
                CurrentLevelIndex = source.CurrentLevelIndex,
                HighestUnlockedLevelIndex = source.HighestUnlockedLevelIndex,
                Levels = new System.Collections.Generic.List<LevelProgress>(source.Levels?.Count ?? 0)
            };
            if (source.Levels != null)
                foreach (LevelProgress level in source.Levels)
                    copy.Levels.Add(level == null ? null : CloneProgress(level));
            return copy;
        }

        private static LevelProgress CloneProgress(LevelProgress level) =>
            new LevelProgress { Completed = level.Completed, BestStars = level.BestStars };

        private LevelProgressionData EnsureLoaded()
        {
            if (data == null) throw new InvalidOperationException("Call and await LoadAsync before using level progression.");
            return data;
        }

        private bool IsValidIndex(int index) => index >= 0 && index < levelCount;

        private LevelProgressionData CreateNew()
        {
            var fresh = new LevelProgressionData { CurrentLevelIndex = 0, HighestUnlockedLevelIndex = 0 };
            for (int i = 0; i < levelCount; i++) fresh.Levels.Add(new LevelProgress());
            return fresh;
        }

        private LevelProgressionData Normalize(LevelProgressionData loaded)
        {
            if (loaded.Levels == null) loaded.Levels = new System.Collections.Generic.List<LevelProgress>();
            while (loaded.Levels.Count < levelCount) loaded.Levels.Add(new LevelProgress());
            if (loaded.Levels.Count > levelCount) loaded.Levels.RemoveRange(levelCount, loaded.Levels.Count - levelCount);
            for (int i = 0; i < loaded.Levels.Count; i++)
            {
                if (loaded.Levels[i] == null) loaded.Levels[i] = new LevelProgress();
                if (starCount == 0) loaded.Levels[i].BestStars = -1;
                else loaded.Levels[i].BestStars = Math.Max(-1, Math.Min(starCount, loaded.Levels[i].BestStars));
            }
            loaded.HighestUnlockedLevelIndex = Math.Max(0, Math.Min(levelCount - 1, loaded.HighestUnlockedLevelIndex));
            loaded.CurrentLevelIndex = Math.Max(0, Math.Min(loaded.HighestUnlockedLevelIndex, loaded.CurrentLevelIndex));
            return loaded;
        }
    }
}





