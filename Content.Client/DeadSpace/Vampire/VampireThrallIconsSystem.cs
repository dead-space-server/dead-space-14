// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Antag;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireThrallIconsSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private static readonly ProtoId<FactionIconPrototype> ThrallIcon = "VampireThrallFaction";
    private static readonly ProtoId<FactionIconPrototype> VampireIcon = "VampireClanFaction";

    public override void Initialize()
    {
        SubscribeLocalEvent<VampireThrallIconComponent, GetStatusIconsEvent>(OnGetThrallIcon);
        SubscribeLocalEvent<VampireCombatComponent, GetStatusIconsEvent>(OnGetVampireIcon);
    }

    private void OnGetVampireIcon(Entity<VampireCombatComponent> vampire, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity is { } viewer && viewer != vampire.Owner &&
            TryComp<VampireCombatComponent>(viewer, out var ally) && ally.Elder.Valid && ally.Elder == vampire.Comp.Elder)
            args.StatusIcons.Add(_prototypes.Index(VampireIcon));
    }

    private void OnGetThrallIcon(Entity<VampireThrallIconComponent> thrall, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity is not { } viewer)
            return;

        if (HasComp<ShowAntagIconsComponent>(viewer) ||
            TryComp<VampireCombatComponent>(viewer, out var vampire) && vampire.Elder == thrall.Comp.Elder ||
            TryComp<VampireThrallIconComponent>(viewer, out var ally) && ally.Elder == thrall.Comp.Elder)
            args.StatusIcons.Add(_prototypes.Index(ThrallIcon));
    }
}
