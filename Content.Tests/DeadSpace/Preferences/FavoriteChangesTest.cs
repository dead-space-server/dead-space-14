// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Content.Server.Preferences.Managers;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Roles;
using Moq;
using NUnit.Framework;
using Robust.Shared.Log;
using Robust.Shared.Prototypes;

namespace Content.Tests.DeadSpace.Preferences;

[TestFixture]
public sealed class FavoriteChangesTest
{
    [Test]
    public void ReorderingIsNotAChange()
    {
        var changes = new ServerPreferencesManager.FavoriteChanges<ProtoId<AntagPrototype>>();
        Assert.That(changes.IsCurrent(["A", "B"], ["B", "A"]), Is.True);
        Assert.That(changes.IsCurrent(["A", "B"], ["B", "C"]), Is.False);
        Assert.That(changes.IsCurrent(["A"], []), Is.False);
    }

    [Test]
    public async Task OnlyLatestEditRemainsAfterWrite()
    {
        var changes = new ServerPreferencesManager.FavoriteChanges<ProtoId<AntagPrototype>> { Pending = ["A"] };
        var log = Mock.Of<ISawmill>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var written = new List<ProtoId<AntagPrototype>>();
        var first = changes.SaveNext(default, (_, batch) =>
        {
            written.AddRange(batch);
            return gate.Task;
        }, log);

        changes.Pending = ["B"];
        changes.Pending = ["C"];
        gate.SetResult();
        await first;
        await changes.SaveNext(default, (_, batch) =>
        {
            written.AddRange(batch);
            return Task.CompletedTask;
        }, log);

        Assert.That(written, Is.EqualTo(new ProtoId<AntagPrototype>[] { "A", "C" }));
        Assert.That(changes.Pending, Is.Null);
        Assert.That(changes.Error, Is.Null);
    }

    [Test]
    public async Task ReturningToInFlightSetNeedsNoSecondWrite()
    {
        var changes = new ServerPreferencesManager.FavoriteChanges<ProtoId<ConstructionPrototype>>
        {
            Pending = ["A", "B"],
        };
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = changes.SaveNext(default, (_, _) => gate.Task, Mock.Of<ISawmill>());
        changes.Pending = [];
        changes.Pending = ["B", "A"];
        gate.SetResult();
        await first;

        Assert.That(changes.Pending, Is.Null);
        Assert.That(changes.Error, Is.Null);
    }

    [Test]
    public async Task FailedWriteCanBeRetriedWithSameFavorites()
    {
        var changes = new ServerPreferencesManager.FavoriteChanges<ProtoId<AntagPrototype>> { Pending = ["A"] };
        var log = Mock.Of<ISawmill>();
        var error = new InvalidOperationException();
        await changes.SaveNext(default, (_, _) => Task.FromException(error), log);
        Assert.That(changes.Error, Is.SameAs(error));
        Assert.That(changes.Pending, Is.Null);
        Assert.That(changes.IsCurrent(["A"], ["A"]), Is.False);

        changes.Pending = ["A"];
        await changes.SaveNext(default, (_, _) => Task.CompletedTask, log);
        Assert.That(changes.Error, Is.Null);
        Assert.That(changes.IsCurrent(["A"], ["A"]), Is.True);
    }
}
