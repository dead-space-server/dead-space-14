// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Execution;
using Content.Shared.Inventory;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.Kitchen.Components;
using Content.Shared.LandMines;
using Content.Shared.Mobs.Components;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.EnergySword;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

internal readonly record struct GizmoWeaponScan(bool Gun, bool Melee, bool Explosive, bool Ammo, int Count)
{
    public bool Weapon => Gun || Melee || Explosive;

    public GizmoValue Read(string field) => field switch
    {
        "count" => new GizmoValue(Count),
        "gun" when Gun => GizmoValue.One,
        "melee" when Melee => GizmoValue.One,
        "explosive" when Explosive => GizmoValue.One,
        "ammo" when Ammo => GizmoValue.One,
        "" or "weapon" when Weapon => GizmoValue.One,
        _ => GizmoValue.Zero,
    };
}

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly TagSystem _tags = default!;

    private static readonly ProtoId<TagPrototype>[] GrenadeTags = { "HandGrenade", "Grenade", "GrenadeFlashBang" };
    private static readonly ProtoId<TagPrototype>[] MeleeTags = { "CombatKnife", "Knife", "Spear", "BaseballBat", "FireAxe" };

    private void DetectWeapons(Entity<GizmoRuntimeComponent> gate, EntityUid person)
    {
        if (!gate.Comp.Roles.TryGetValue(GizmoPartRole.MetalDetector, out var detectors))
            return;

        var scan = InspectEquipment(person);
        gate.Comp.WeaponScan = scan;
        foreach (var name in detectors)
            Propagate(gate, name, scan.Weapon ? 1 : 0);
    }

    private GizmoWeaponScan InspectEquipment(EntityUid person)
    {
        var pending = new Stack<EntityUid>();
        foreach (var item in _hands.EnumerateHeld(person))
            pending.Push(item);

        var slots = _inventory.GetSlotEnumerator(person, SlotFlags.BELT | SlotFlags.BACK | SlotFlags.POCKET | SlotFlags.SUITSTORAGE);
        while (slots.MoveNext(out var slot))
        {
            if (slot.ContainedEntity is { } item)
                pending.Push(item);
        }

        var seen = new HashSet<EntityUid>();
        var gun = false;
        var melee = false;
        var explosive = false;
        var ammo = false;
        var count = 0;
        while (pending.TryPop(out var item))
        {
            if (!seen.Add(item) || !HasComp<ItemComponent>(item) || HasComp<VirtualItemComponent>(item) ||
                HasComp<MobStateComponent>(item))
                continue;

            // Treat a loaded weapon or a magazine as one object, without traversing its internals.
            if (HasComp<GunComponent>(item))
                gun = true;
            else if (HasComp<ExplodeOnTriggerComponent>(item) || HasComp<ExplosionOnTriggerComponent>(item) ||
                     HasComp<LandMineComponent>(item) || _tags.HasAnyTag(item, GrenadeTags) ||
                     TryComp<GizmoCaseComponent>(item, out var body) && body.Kind is GizmoCaseKind.Grenade or GizmoCaseKind.DirectionalMine)
                explosive = true;
            else if (TryComp<CartridgeAmmoComponent>(item, out var cartridge))
            {
                if (cartridge.Spent)
                    continue;
                ammo = true;
            }
            else if (HasComp<BallisticAmmoProviderComponent>(item))
            {
                if (_gun.GetAmmoCount(item) == 0)
                    continue;
                ammo = true;
            }
            else if (HasComp<AmmoComponent>(item))
                ammo = true;
            else if (HasComp<StunbatonComponent>(item) || HasComp<EnergySwordComponent>(item) ||
                     HasComp<MeleeWeaponComponent>(item) && (_tags.HasAnyTag(item, MeleeTags) ||
                     HasComp<SharpComponent>(item) && HasComp<ExecutionComponent>(item)))
                melee = true;
            else
            {
                if (TryComp<ContainerManagerComponent>(item, out var manager))
                {
                    foreach (var container in _container.GetAllContainers(item, manager))
                    foreach (var child in container.ContainedEntities)
                        pending.Push(child);
                }
                continue;
            }

            count++;
        }

        return new GizmoWeaponScan(gun, melee, explosive, ammo, count);
    }
}
