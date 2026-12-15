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

var keyedStore = new FakeStore();
var keyed = await OpenKeyed("42", "7");
await keyed.CompleteLevelAsync("42");
foreach (var order in new[] { new[] { "7", "42" }, new[] { "7", "13", "42" }, new[] { "7", "13" }, new[] { "7", "42" } })
{
    keyed = await OpenKeyed(order);
    Check(keyed.GetProgress("42").Completed && keyed.GetProgress("42").BestStars == -1, "History moved with the catalog position.");
    Check(!keyed.GetProgress("7").Completed && keyed.IsPlayable("7") && keyed.SelectedLevelId == "7", "Playable level was lost.");
}
keyedStore.Fail = true;
await ExpectThrows<IOException>(() => keyed.CompleteLevelAsync("7"));
Check(!keyed.GetProgress("7").Completed, "Failed commit changed live keyed state.");
await ExpectThrows<OperationCanceledException>(() => keyed.CompleteLevelAsync("7", cancellationToken: new CancellationToken(true)));
keyedStore.Fail = false;
await Task.WhenAll(keyed.CompleteLevelAsync("7"), keyed.CompleteLevelAsync("7"));
Check(keyed.SelectedLevelId == null, "Completed campaign still has a selection.");
keyed = await OpenKeyed();
Check(keyed.SelectedLevelId == null && keyed.GetProgress("42").Completed, "Empty catalog lost history.");
await ExpectThrows<ArgumentException>(() => OpenKeyed("42", "42"));
await ExpectThrows<ArgumentException>(() => OpenKeyed(" "));
keyed = await OpenKeyed("a", "A");
await keyed.CompleteLevelAsync("a");
Check(!keyed.GetProgress("A").Completed, "Level IDs were not compared ordinally.");
Console.WriteLine("Keyed progression checks passed.");

async Task<KeyedLevelProgressionService> OpenKeyed(params string[] ids)
{
    var catalog = new KeyedLevelCatalog("catalog:" + string.Join(",", ids), ids, (_, _) => Array.Empty<string>());
    var service = new KeyedLevelProgressionService(keyedStore, new SaveAddress("profile", "keyed"), catalog);
    await service.LoadAsync();
    return service;
}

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
    private KeyedLevelProgressionData keyedData;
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
        if (value is KeyedLevelProgressionData keyed) keyedData = keyed;
        else Data = (LevelProgressionData)(object)value;
    }

    public Task<SaveReadResult<T>> LoadAsync<T>(SaveAddress address, CancellationToken cancellationToken) =>
        Task.FromResult(typeof(T) == typeof(KeyedLevelProgressionData)
            ? keyedData == null ? default : new SaveReadResult<T>((T)(object)keyedData)
            : Data == null ? default : new SaveReadResult<T>((T)(object)Data));

    public Task<bool> DeleteAsync(SaveAddress address, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
