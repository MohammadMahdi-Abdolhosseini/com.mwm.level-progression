using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Persistence;

namespace Mwm.LevelProgression
{
    public sealed class KeyedLevelProgressionService
    {
        private const int Schema = 1;
        private readonly ISaveStore store;
        private readonly SaveAddress address;
        private readonly KeyedLevelCatalog catalog;
        private readonly HashSet<string> active;
        private readonly int starCount;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1);
        private volatile KeyedLevelProgressionData state;

        public KeyedLevelProgressionService(ISaveStore store, SaveAddress address, KeyedLevelCatalog catalog, int starCount = 0)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.address = address;
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            active = new HashSet<string>(catalog.ActiveIds, StringComparer.Ordinal);
            if (starCount < 0 || starCount > 3) throw new ArgumentOutOfRangeException(nameof(starCount));
            this.starCount = starCount;
        }

        public string SelectedLevelId => Current.SelectedLevelId;
        public LevelProgress GetProgress(string levelId) => Copy(Find(Current, RequireId(levelId)));
        public bool IsPlayable(string levelId) => IsPlayable(Current, RequireId(levelId));

        public async Task LoadAsync(CancellationToken cancellationToken = default)
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                var saved = await store.LoadAsync<KeyedLevelProgressionData>(address, cancellationToken);
                if (saved.Found) Validate(saved.Value);
                var next = saved.Found ? Clone(saved.Value) : new KeyedLevelProgressionData
                {
                    SchemaVersion = Schema,
                    Progress = new Dictionary<string, LevelProgress>(StringComparer.Ordinal),
                    EarnedUnlocks = new HashSet<string>(StringComparer.Ordinal)
                };
                ResolveCatalog(next);
                cancellationToken.ThrowIfCancellationRequested();
                if (!saved.Found || saved.Value.CatalogVersion != next.CatalogVersion ||
                    saved.Value.SelectedLevelId != next.SelectedLevelId ||
                    !saved.Value.EarnedUnlocks.SetEquals(next.EarnedUnlocks))
                    await Publish(next, cancellationToken);
                else
                    state = next;
            }
            finally { gate.Release(); }
        }

        public Task<bool> SelectLevelAsync(string levelId, CancellationToken cancellationToken = default)
        {
            RequireId(levelId);
            return UpdateAsync(next =>
            {
                if (!IsPlayable(next, levelId) || next.SelectedLevelId == levelId) return false;
                next.SelectedLevelId = levelId;
                return true;
            }, cancellationToken);
        }

        public Task CompleteLevelAsync(string levelId, int earnedStars = -1, CancellationToken cancellationToken = default) =>
            CompleteAsync(levelId, earnedStars, null, cancellationToken);

        public Task ApplyCommittedCompletionAsync(string levelId, int earnedStars,
            IReadOnlyCollection<string> earnedUnlockIds, CancellationToken cancellationToken = default)
        {
            if (earnedUnlockIds == null) throw new ArgumentNullException(nameof(earnedUnlockIds));
            return CompleteAsync(levelId, earnedStars, earnedUnlockIds.Select(RequireId).ToArray(), cancellationToken);
        }

        private Task CompleteAsync(string id, int stars, string[] receiptUnlocks, CancellationToken token)
        {
            RequireId(id);
            if (stars < -1 || stars > starCount) throw new ArgumentOutOfRangeException(nameof(stars));
            return UpdateAsync(next =>
            {
                if (receiptUnlocks == null && !IsPlayable(next, id))
                    throw new InvalidOperationException("The level is unavailable or locked.");
                var previous = Find(next, id);
                var best = starCount == 0 ? -1 : Math.Max(previous.BestStars, stars);
                bool changed = !previous.Completed || best != previous.BestStars;
                next.Progress[id] = new LevelProgress { Completed = true, BestStars = best };
                if (receiptUnlocks != null)
                    foreach (var unlocked in receiptUnlocks) changed |= next.EarnedUnlocks.Add(unlocked);
                if (!changed) return false;
                ResolveCatalog(next);
                return true;
            }, token);
        }

        private async Task<bool> UpdateAsync(Func<KeyedLevelProgressionData, bool> update, CancellationToken token)
        {
            await gate.WaitAsync(token);
            try
            {
                var next = Clone(Current);
                if (!update(next)) return false;
                await Publish(next, token);
                return true;
            }
            finally { gate.Release(); }
        }

        private async Task Publish(KeyedLevelProgressionData next, CancellationToken token)
        {
            await store.SaveAsync(address, next, token);
            state = next;
        }

        private void ResolveCatalog(KeyedLevelProgressionData next)
        {
            next.CatalogVersion = catalog.Version;
            var progress = new ReadOnlyDictionary<string, LevelProgress>(Clone(next).Progress);
            foreach (var id in catalog.Unlock(progress, catalog.ActiveIds)) next.EarnedUnlocks.Add(RequireId(id));
            if (next.SelectedLevelId != null && IsPlayable(next, next.SelectedLevelId) &&
                !Find(next, next.SelectedLevelId).Completed) return;
            next.SelectedLevelId = catalog.ActiveIds.FirstOrDefault(id => !Find(next, id).Completed);
            if (next.SelectedLevelId != null) next.EarnedUnlocks.Add(next.SelectedLevelId);
        }

        private KeyedLevelProgressionData Current => state ?? throw new InvalidOperationException("Load progression first.");
        private bool IsPlayable(KeyedLevelProgressionData snapshot, string id) => active.Contains(id) && snapshot.EarnedUnlocks.Contains(id);
        private static LevelProgress Find(KeyedLevelProgressionData snapshot, string id) =>
            snapshot.Progress.TryGetValue(id, out var value) ? value : new LevelProgress();
        private static LevelProgress Copy(LevelProgress value) =>
            new LevelProgress { Completed = value.Completed, BestStars = value.BestStars };
        private static string RequireId(string id) =>
            string.IsNullOrWhiteSpace(id) ? throw new ArgumentException("Supply a level ID.", nameof(id)) : id;

        private static KeyedLevelProgressionData Clone(KeyedLevelProgressionData value) => new KeyedLevelProgressionData
        {
            SchemaVersion = value.SchemaVersion,
            CatalogVersion = value.CatalogVersion,
            SelectedLevelId = value.SelectedLevelId,
            Progress = value.Progress.ToDictionary(item => item.Key, item => Copy(item.Value), StringComparer.Ordinal),
            EarnedUnlocks = new HashSet<string>(value.EarnedUnlocks, StringComparer.Ordinal)
        };

        private static void Validate(KeyedLevelProgressionData value)
        {
            if (value == null || value.SchemaVersion != Schema || string.IsNullOrWhiteSpace(value.CatalogVersion) ||
                value.Progress == null || value.EarnedUnlocks == null ||
                (value.SelectedLevelId != null && string.IsNullOrWhiteSpace(value.SelectedLevelId)) ||
                value.EarnedUnlocks.Any(string.IsNullOrWhiteSpace) ||
                value.Progress.Any(item => string.IsNullOrWhiteSpace(item.Key) || item.Value == null ||
                    item.Value.BestStars < -1 || item.Value.BestStars > 3))
                throw new InvalidDataException("Invalid keyed progression snapshot.");
        }
    }
}
