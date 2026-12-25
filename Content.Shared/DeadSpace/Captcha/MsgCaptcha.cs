// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Captcha;

/// <summary>
/// The server sends a picture that has to be solved before the player is let into the game.
/// </summary>
public sealed class MsgCaptcha : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public byte[] Image = [];
    public float SecondsLeft;
    public byte AttemptsLeft;

    /// <summary>
    /// The previous answer was wrong and this is a new picture.
    /// </summary>
    public bool Retry;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        SecondsLeft = buffer.ReadFloat();
        AttemptsLeft = buffer.ReadByte();
        Retry = buffer.ReadBoolean();
        buffer.ReadPadBits();
        Image = buffer.ReadBytes(buffer.ReadInt32());
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(SecondsLeft);
        buffer.Write(AttemptsLeft);
        buffer.Write(Retry);
        buffer.WritePadBits();
        buffer.Write(Image.Length);
        buffer.Write(Image);
    }
}
