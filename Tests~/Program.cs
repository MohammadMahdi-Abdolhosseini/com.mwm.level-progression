using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mwm.LevelProgression;
using Mwm.Persistence;

var store = new FakeStore();
var service = new LevelProgressionService(store, 3);
store.Fail = true;
await ExpectThrows<IOException>(() => service.LoadAsync());
await ExpectThrows<InvalidOperationException>(() => Task.FromResult(service.CurrentLevelIndex));

await service.LoadAsync();
store.Fail = true;
await ExpectThrows<IOException>(() => service.CompleteLevelAsync(0, 2));
Check(!service.IsUnlocked(1) && !service.GetProgress(0).Completed, "Failed completion leaked into the live snapshot.");
await service.CompleteLevelAsync(0, 2);

store.Fail = true;
await ExpectThrows<IOException>(() => service.SelectLevelAsync(1));
Check(service.CurrentLevelIndex == 0, "Failed selection changed the live snapshot.");
Check(await service.SelectLevelAsync(1), "Retry did not accept the unlocked level.");
Check(store.Data.CurrentLevelIndex == 1, "Retry did not persist the selection.");

using var canceled = new CancellationTokenSource();
canceled.Cancel();
await ExpectThrows<OperationCanceledException>(() => service.SelectLevelAsync(0, canceled.Token));
Check(service.CurrentLevelIndex == 1, "Canceled selection changed the live snapshot.");

service.GetProgress(0).BestStars = 0;
Check(service.GetProgress(0).BestStars == 2, "A caller mutated the live progress.");

store.Hold = new TaskCompletionSource<bool>();
Task completion = service.CompleteLevelAsync(1);
Task<bool> selection = service.SelectLevelAsync(2);
Check(!selection.IsCompleted, "Selection bypassed an in-flight completion.");
var hold = store.Hold;
store.Hold = null;
hold.SetResult(true);
await completion;
Check(await selection && store.Data.HighestUnlockedLevelIndex == 2, "Concurrent mutations lost progress.");

foreach (var levels in new System.Collections.Generic.List<LevelProgress>[] { null, new() { null } })
{
    store.Data = new LevelProgressionData { Levels = levels };
    await service.LoadAsync();
    Check(service.GetProgress(0).BestStars == -1, "Sparse legacy snapshot did not load.");
}

Console.WriteLine("Progression retry, cancellation, concurrency, and legacy snapshot checks passed.");

static async Task ExpectThrows<T>(Func<Task> action) where T : Exception
{
    try { await action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class FakeStore : ISaveStore
{
    public LevelProgressionData Data;
    public bool Fail;
    public TaskCompletionSource<bool> Hold;

    public async Task SaveAsync<T>(SaveAddress address, T value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Fail)
        {
            Fail = false;
            throw new IOException("Injected write failure.");
        }
        if (Hold != null) await Hold.Task;
        Data = (LevelProgressionData)(object)value;
    }

    public Task<SaveReadResult<T>> LoadAsync<T>(SaveAddress address, CancellationToken cancellationToken) =>
        Task.FromResult(Data == null ? default : new SaveReadResult<T>((T)(object)Data));

    public Task<bool> DeleteAsync(SaveAddress address, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
