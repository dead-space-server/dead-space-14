// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Threading.Tasks;

namespace Content.Server.DeadSpace.TTS;

internal sealed class TtsAudioCache<TKey> where TKey : notnull
{
    private const int MaxBytes = 32 * 1024 * 1024;
    private const int MaxOutstanding = 64;
    private readonly object _gate = new();
    private readonly Dictionary<TKey, byte[]> _ready = new();
    private readonly Queue<TKey> _order = new();
    private readonly Dictionary<TKey, Task<byte[]?>> _pending = new();
    private int _maxEntries;
    private int _bytes;
    private int _outstanding;
    private int _backgroundOutstanding;
    private int _generation;

    public int Generation
    {
        get
        {
            lock (_gate)
                return _generation;
        }
    }

    public void Reset(int? maxEntries = null)
    {
        lock (_gate)
        {
            if (maxEntries is { } entries)
                _maxEntries = Math.Max(0, entries);

            ++_generation;
            _ready.Clear();
            _order.Clear();
            _pending.Clear();
            _bytes = 0;
        }
    }

    public Task<byte[]?> GetOrCreate(TKey key, int generation, Func<Task<byte[]?>> generate, out bool reused,
        int? backgroundLimit = null)
    {
        TaskCompletionSource<byte[]?> completion;
        lock (_gate)
        {
            reused = false;
            if (generation != _generation)
                return Task.FromResult<byte[]?>(null);

            if (_ready.TryGetValue(key, out var cached))
            {
                reused = true;
                return Task.FromResult<byte[]?>(cached);
            }

            if (_pending.TryGetValue(key, out var pending))
            {
                reused = true;
                return pending;
            }

            if (_outstanding >= MaxOutstanding || _backgroundOutstanding >= backgroundLimit)
                return Task.FromResult<byte[]?>(null);

            completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(key, completion.Task);
            ++_outstanding;
            if (backgroundLimit.HasValue)
                ++_backgroundOutstanding;
        }

        _ = CompleteAsync(key, generation, generate, completion, backgroundLimit.HasValue);
        return completion.Task;
    }

    private async Task CompleteAsync(TKey key, int generation, Func<Task<byte[]?>> generate,
        TaskCompletionSource<byte[]?> completion, bool background)
    {
        byte[]? result = null;
        Exception? error = null;
        try
        {
            result = await generate().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            error = exception;
        }

        lock (_gate)
        {
            --_outstanding;
            if (background)
                --_backgroundOutstanding;
            if (generation != _generation)
            {
                completion.SetResult(null);
                return;
            }

            _pending.Remove(key);
            if (error != null)
            {
                completion.SetException(error);
                return;
            }

            if (_maxEntries > 0 && result is { Length: > 0 and <= MaxBytes })
            {
                _ready.Add(key, result);
                _order.Enqueue(key);
                _bytes += result.Length;
                while (_ready.Count > _maxEntries || _bytes > MaxBytes)
                {
                    var first = _order.Dequeue();
                    _ready.Remove(first, out var old);
                    _bytes -= old!.Length;
                }
            }

            completion.SetResult(result);
        }
    }
}
