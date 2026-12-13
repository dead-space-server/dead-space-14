//DS14 потом перенесу, если не в падлу будет
namespace Content.Shared.Weapons.Ranged.Events;

public sealed class GetGunEvent : HandledEntityEventArgs
{
    public EntityUid? Gun;
}
