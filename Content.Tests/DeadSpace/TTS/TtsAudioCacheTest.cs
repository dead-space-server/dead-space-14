// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
#nullable enable

using System.Threading.Tasks;
using Content.Server.DeadSpace.TTS;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class TtsAudioCacheTest
{
    [Test]
    public async Task JoinsOutstandingWorkEvenWhenCacheIsDisabled()
    {
        var cache = new TtsAudioCache<string>();
        cache.Reset(0);
        var generation = cache.Generation;
        var response = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = cache.GetOrCreate("key", generation, () => response.Task, out var firstReused);
        var second = cache.GetOrCreate("key", generation, () => Task.FromResult<byte[]?>([2]), out var secondReused);

        Assert.That(firstReused, Is.False);
        Assert.That(secondReused, Is.True);
        Assert.That(second, Is.SameAs(first));
        response.SetResult([1]);
        Assert.That(await second, Is.EqualTo(new byte[] { 1 }));

        var third = cache.GetOrCreate("key", generation, () => Task.FromResult<byte[]?>([3]), out var thirdReused);
        Assert.That(thirdReused, Is.False);
        Assert.That(await third, Is.EqualTo(new byte[] { 3 }));
    }

    [Test]
    public async Task ResetDiscardsOldWorkAndRetainsNewValue()
    {
        var cache = new TtsAudioCache<string>();
        cache.Reset(2);
        var response = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var old = cache.GetOrCreate("key", cache.Generation, () => response.Task, out _);
        cache.Reset();
        var generation = cache.Generation;

        await cache.GetOrCreate("key", generation, () => Task.FromResult<byte[]?>([2]), out _);
        response.SetResult([1]);

        Assert.That(await old, Is.Null);
        var cached = cache.GetOrCreate("key", generation, () => Task.FromResult<byte[]?>([3]), out var reused);
        Assert.That(reused, Is.True);
        Assert.That(await cached, Is.EqualTo(new byte[] { 2 }));
    }

    [Test]
    public async Task EvictsOldestEntryWhenLimitIsReached()
    {
        var cache = new TtsAudioCache<string>();
        cache.Reset(1);
        var generation = cache.Generation;
        await cache.GetOrCreate("first", generation, () => Task.FromResult<byte[]?>([1]), out _);
        await cache.GetOrCreate("second", generation, () => Task.FromResult<byte[]?>([2]), out _);

        var cached = cache.GetOrCreate("second", generation, () => Task.FromResult<byte[]?>(null), out var secondReused);
        Assert.That(secondReused, Is.True);
        Assert.That(await cached, Is.EqualTo(new byte[] { 2 }));

        var expired = cache.GetOrCreate("first", generation, () => Task.FromResult<byte[]?>(null), out var firstReused);
        Assert.That(firstReused, Is.False);
        Assert.That(await expired, Is.Null);
    }
}
