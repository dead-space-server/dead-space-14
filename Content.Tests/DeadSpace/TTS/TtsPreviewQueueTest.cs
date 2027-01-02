// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;
using Content.Server.Corvax.TTS;
using Content.Shared.Players.RateLimiting;
using Moq;
using NUnit.Framework;
using Robust.Shared.Network;
using PreviewVoice = Content.Server.Corvax.TTS.TTSSystem.PreviewVoice;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class TtsPreviewQueueTest
{
    [Test]
    public async Task OnlyLastSelectedVoicePlays()
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var first = new PreviewVoice("test", "A");
        var last = new PreviewVoice("test", "C");
        var gate = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        Task<byte[]?> Generate(PreviewVoice voice)
        {
            calls.Add(voice.Speaker);
            return voice == first ? gate.Task : Task.FromResult<byte[]?>([3]);
        }

        var result = queue.Request(channel, first, RateLimitStatus.Allowed, Generate, _ => true);
        Assert.That(await queue.Request(channel, first, RateLimitStatus.Allowed, Generate, _ => true), Is.Null);
        Assert.That(await queue.Request(channel, new PreviewVoice("test", "B"), RateLimitStatus.Allowed, Generate, _ => true), Is.Null);
        Assert.That(await queue.Request(channel, last, RateLimitStatus.Allowed, Generate, _ => true), Is.Null);
        Assert.That(calls, Is.EqualTo(new[] { "A" }));
        gate.SetResult([1]);

        Assert.That(await result, Is.EqualTo(new byte[] { 3 }));
        Assert.That(calls, Is.EqualTo(new[] { "A", "C" }));
    }

    [Test]
    public async Task RepeatedSelectionSharesWorkAndConnectionsAreIndependent()
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var other = Mock.Of<INetChannel>(c => c.IsConnected);
        var voice = new PreviewVoice("test", "A");
        var gate = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = queue.Request(channel, voice, RateLimitStatus.Allowed, _ => gate.Task, _ => true);
        Assert.That(await queue.Request(channel, voice, RateLimitStatus.Allowed, _ => Task.FromResult<byte[]?>([2]), _ => true), Is.Null);
        var second = await queue.Request(other, voice, RateLimitStatus.Allowed, _ => Task.FromResult<byte[]?>([3]), _ => true);
        Assert.That(second, Is.EqualTo(new byte[] { 3 }));
        gate.SetResult([1]);
        Assert.That(await first, Is.EqualTo(new byte[] { 1 }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task DisconnectOrDisabledVoiceDiscardsResult(bool disconnect)
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var enabled = true;
        var gate = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = queue.Request(channel, new PreviewVoice("test", "A"), RateLimitStatus.Allowed, _ => gate.Task, _ => enabled);
        if (disconnect)
            Mock.Get(channel).SetupGet(c => c.IsConnected).Returns(false);
        else
            enabled = false;

        gate.SetResult([1]);
        Assert.That(await result, Is.Null);
    }

    [Test]
    public async Task OldRoundCannotCancelNewPreview()
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var voice = new PreviewVoice("test", "A");
        var old = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var current = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previousRound = queue.Request(channel, voice, RateLimitStatus.Allowed, _ => old.Task, _ => true);
        queue.Clear();
        var nextRound = queue.Request(channel, voice, RateLimitStatus.Allowed, _ => current.Task, _ => true);
        old.SetResult([1]);
        Assert.That(await previousRound, Is.Null);
        current.SetResult([2]);
        Assert.That(await nextRound, Is.EqualTo(new byte[] { 2 }));
    }

    [Test]
    public async Task BlockedFourthSelectionDiscardsInFlightAndQueuedVoices()
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var gate = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        Task<byte[]?> Generate(PreviewVoice voice)
        {
            calls.Add(voice.Speaker);
            return gate.Task;
        }

        Task<byte[]?> Select(string speaker, RateLimitStatus limit)
        {
            return queue.Request(channel, new PreviewVoice("test", speaker), limit, Generate, _ => true);
        }

        var playing = Select("A", RateLimitStatus.Allowed);
        Assert.That(await Select("B", RateLimitStatus.Allowed), Is.Null);
        Assert.That(await Select("C", RateLimitStatus.Allowed), Is.Null);
        Assert.That(await Select("D", RateLimitStatus.Blocked), Is.Null);
        gate.SetResult([1]);
        Assert.That(await playing, Is.Null);
        Assert.That(await Select("D", RateLimitStatus.Blocked), Is.Null);
        Assert.That(calls, Is.EqualTo(new[] { "A" }));

        Assert.That(await Select("D", RateLimitStatus.Allowed), Is.EqualTo(new byte[] { 1 }));
        Assert.That(calls, Is.EqualTo(new[] { "A", "D" }));
    }

    [Test]
    public async Task AllowedSelectionAfterBlockWaitsForCurrentGeneration()
    {
        var queue = new TTSSystem.PreviewQueue();
        var channel = Mock.Of<INetChannel>(c => c.IsConnected);
        var gate = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new List<string>();
        Task<byte[]?> Select(string speaker, RateLimitStatus limit)
        {
            return queue.Request(channel, new PreviewVoice("test", speaker), limit, voice =>
            {
                calls.Add(voice.Speaker);
                return voice.Speaker == "A" ? gate.Task : Task.FromResult<byte[]?>([3]);
            }, _ => true);
        }

        var first = Select("A", RateLimitStatus.Allowed);
        Assert.That(await Select("B", RateLimitStatus.Blocked), Is.Null);
        Assert.That(await Select("C", RateLimitStatus.Allowed), Is.Null);
        Assert.That(calls, Is.EqualTo(new[] { "A" }));
        gate.SetResult([1]);
        Assert.That(await first, Is.EqualTo(new byte[] { 3 }));
        Assert.That(calls, Is.EqualTo(new[] { "A", "C" }));
    }
}
