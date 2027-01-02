// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System;
using Content.Shared.Eui;
using Content.Shared.Preferences;
using Lidgren.Network;
using NUnit.Framework;
using Robust.Shared.Serialization;

namespace Content.Tests.DeadSpace.Network;

[TestFixture]
public sealed class NetMessageSizeTest
{
    private const int FakeLength = 67108864;

    [TestCase(1000000)]
    [TestCase(-1)]
    public void ConstructionFavoritesRejectFakeCount(int count)
    {
        var packet = Incoming();
        packet.WriteVariableInt32(count);
        packet.Position = 0;

        var msg = new MsgUpdateConstructionFavorites();
        Assert.Throws<InvalidOperationException>(() => msg.ReadFromBuffer(packet, null));
        Assert.That(msg.Favorites, Is.Empty);
    }

    [Test]
    public void ConstructionFavoritesReadRealList()
    {
        var sent = new MsgUpdateConstructionFavorites { Favorites = ["Girder", "Window"] };
        var packet = RoundTrip(sent.WriteToBuffer);

        var received = new MsgUpdateConstructionFavorites();
        received.ReadFromBuffer(packet, null);
        Assert.That(received.Favorites, Is.EqualTo(sent.Favorites));
    }

    [Test]
    public void ConstructionFavoritesRoundTripAtLimit()
    {
        var sent = new MsgUpdateConstructionFavorites();
        for (var i = 0; i < 15; i++)
            sent.Favorites.Add($"Recipe{i}");

        var received = new MsgUpdateConstructionFavorites();
        received.ReadFromBuffer(RoundTrip(sent.WriteToBuffer), null);
        Assert.That(received.Favorites, Is.EqualTo(sent.Favorites));
    }

    [Test]
    public void ConstructionFavoritesRejectSixteenthOnWrite()
    {
        var sent = new MsgUpdateConstructionFavorites();
        for (var i = 0; i < 16; i++)
            sent.Favorites.Add($"Recipe{i}");

        Assert.Throws<InvalidOperationException>(() => RoundTrip(sent.WriteToBuffer));
    }

    [Test]
    public void ConstructionFavoritesRejectSixteenthOnRead()
    {
        var packet = Incoming();
        packet.WriteVariableInt32(16);
        for (var i = 0; i < 16; i++)
            packet.Write($"Recipe{i}");
        packet.Position = 0;

        var received = new MsgUpdateConstructionFavorites();
        Assert.Throws<InvalidOperationException>(() => received.ReadFromBuffer(packet, null));
        Assert.That(received.Favorites, Is.Empty);
    }

    [Test]
    public void FavoriteIdAtUtf8ByteLimitRoundTripsInBothMessages()
    {
        var id = new string('Я', MsgUpdateConstructionFavorites.MaxFavoriteIdBytes / 2);
        var update = new MsgUpdateConstructionFavorites { Favorites = [id] };
        var remove = new MsgRemoveConstructionFavorite { Favorite = id };
        var received = new MsgUpdateConstructionFavorites();
        var removed = new MsgRemoveConstructionFavorite();

        received.ReadFromBuffer(RoundTrip(update.WriteToBuffer), null);
        removed.ReadFromBuffer(RoundTrip(remove.WriteToBuffer), null);
        Assert.That(received.Favorites, Is.EqualTo(update.Favorites));
        Assert.That(removed.Favorite.Id, Is.EqualTo(id));
    }

    [Test]
    public void BothFavoriteMessagesCheckUtf8LengthBeforeWriting()
    {
        var id = new string('Я', MsgUpdateConstructionFavorites.MaxFavoriteIdBytes / 2) + "A";
        var update = new MsgUpdateConstructionFavorites { Favorites = ["Girder", id] };
        var remove = new MsgRemoveConstructionFavorite { Favorite = id };

        Assert.Throws<InvalidOperationException>(() => RoundTrip(update.WriteToBuffer));
        Assert.Throws<InvalidOperationException>(() => RoundTrip(remove.WriteToBuffer));
    }

    [Test]
    public void InvalidFavoriteIdIsRejectedBeforeReadingItsContents()
    {
        var id = new string('Я', MsgUpdateConstructionFavorites.MaxFavoriteIdBytes / 2) + "A";
        var update = Incoming();
        update.WriteVariableInt32(2);
        update.Write("Girder");
        var next = update.LengthBits;
        update.Write(id);
        update.Position = 0;
        var message = new MsgUpdateConstructionFavorites();
        Assert.Throws<InvalidOperationException>(() => message.ReadFromBuffer(update, null));
        Assert.That(update.Position, Is.EqualTo(next));
        Assert.That(message.Favorites, Is.Empty);

        var remove = Incoming();
        remove.Write(id);
        remove.Position = 0;
        Assert.Throws<InvalidOperationException>(() => new MsgRemoveConstructionFavorite().ReadFromBuffer(remove, null));
        Assert.That(remove.Position, Is.Zero);
    }

    [Test]
    public void EmptyAndTruncatedFavoriteIdsAreRejected()
    {
        var empty = Incoming();
        empty.Write(string.Empty);
        empty.Position = 0;
        Assert.Throws<InvalidOperationException>(() => new MsgRemoveConstructionFavorite().ReadFromBuffer(empty, null));

        var truncated = RoundTrip(new MsgUpdateConstructionFavorites { Favorites = ["Girder"] }.WriteToBuffer);
        truncated.LengthBits -= 8;
        Assert.Throws<InvalidOperationException>(() => new MsgUpdateConstructionFavorites().ReadFromBuffer(truncated, null));
    }

    [Test]
    public void UpdateCharacterDoesNotAllocateFakeLength()
    {
        var packet = Incoming();
        packet.Write(0);
        packet.WriteVariableInt32(FakeLength);
        packet.Position = 0;

        AssertRejectedWithoutAllocation(() => new MsgUpdateCharacter().ReadFromBuffer(packet, null));
    }

    [Test]
    public void EuiMessageDoesNotAllocateFakeLength()
    {
        var packet = Incoming();
        packet.Write(0u);
        packet.WriteVariableInt32(FakeLength);
        packet.Position = 0;

        AssertRejectedWithoutAllocation(() => new MsgEuiMessage().ReadFromBuffer(packet, null));
    }

    private static void AssertRejectedWithoutAllocation(TestDelegate read)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidOperationException>(read);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(FakeLength / 16));
    }

    private static NetIncomingMessage RoundTrip(Action<NetOutgoingMessage, IRobustSerializer> write)
    {
        var outgoing = (NetOutgoingMessage) Activator.CreateInstance(typeof(NetOutgoingMessage), true);
        write(outgoing, null);

        var packet = Incoming();
        packet.Data = outgoing.Data;
        packet.LengthBits = outgoing.LengthBits;
        return packet;
    }

    private static NetIncomingMessage Incoming()
    {
        return (NetIncomingMessage) Activator.CreateInstance(typeof(NetIncomingMessage), true);
    }
}
