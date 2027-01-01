//DS-14 start
using System;
using System.Text;
//DS-14 end
using Content.Shared.Construction.Prototypes;
using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Preferences;

/// <summary>
/// The client sends this to update their construction favorites.
/// </summary>
public sealed class MsgUpdateConstructionFavorites : NetMessage
{
    //DS-14 start
    public const int MaxFavorites = 15;
    public const int MaxFavoriteIdBytes = 128;
    //DS-14 end

    public override MsgGroups MsgGroup => MsgGroups.Command;

    public List<ProtoId<ConstructionPrototype>> Favorites = [];

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        var length = buffer.ReadVariableInt32();
        //DS-14 start
        if (length is < 0 or > MaxFavorites)
            throw new InvalidOperationException($"Invalid construction favorite count: {length}");
        buffer.AssertAtLeastSize(length * NetMessageExt.MinSizeOfString);
        var favorites = new List<ProtoId<ConstructionPrototype>>(length);
        for (var i = 0; i < length; i++)
            favorites.Add(ReadFavoriteId(buffer));

        Favorites = favorites;
        //DS-14 end
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        //DS-14 start
        if (Favorites.Count > MaxFavorites)
            throw new InvalidOperationException($"Invalid construction favorite count: {Favorites.Count}");

        foreach (var favorite in Favorites)
            ValidateFavoriteId(favorite.Id);
        //DS-14 end
        buffer.WriteVariableInt32(Favorites.Count);
        foreach (var favorite in Favorites)
        {
            buffer.Write(favorite);
        }
    }

    //DS-14 start
    internal static ProtoId<ConstructionPrototype> ReadFavoriteId(NetIncomingMessage buffer)
    {
        if (buffer.PeekStringSize() is <= 0 or > MaxFavoriteIdBytes || !buffer.ReadString(out var id))
            throw new InvalidOperationException("Invalid construction favorite ID.");

        return id;
    }

    internal static void ValidateFavoriteId(string id)
    {
        if (id is not { Length: > 0 and <= MaxFavoriteIdBytes } || Encoding.UTF8.GetByteCount(id) > MaxFavoriteIdBytes)
            throw new InvalidOperationException("Invalid construction favorite ID.");
    }
    //DS-14 end
}

//DS-14 start
public sealed class MsgRemoveConstructionFavorite : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public ProtoId<ConstructionPrototype> Favorite;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Favorite = MsgUpdateConstructionFavorites.ReadFavoriteId(buffer);
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        MsgUpdateConstructionFavorites.ValidateFavoriteId(Favorite.Id);
        buffer.Write(Favorite.Id);
    }
}
//DS-14 end
