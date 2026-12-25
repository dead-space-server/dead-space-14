// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Lavaland;

/// <summary>A crusher whose secondary attack either shoots the mark or swings wide.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LavalandCrusherModeComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Swing;
}

public sealed partial class LavalandCrusherModeSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandCrusherModeComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<LavalandCrusherModeComponent, AttemptShootEvent>(OnAttemptShoot);
    }

    public bool IsSwinging(EntityUid weapon)
    {
        return TryComp<LavalandCrusherModeComponent>(weapon, out var mode) && mode.Swing;
    }

    private void OnGetVerbs(Entity<LavalandCrusherModeComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || !HasComp<GunComponent>(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Swing ? "lavaland-crusher-mode-mark" : "lavaland-crusher-mode-swing"),
            Priority = 10,
            Act = () =>
            {
                ent.Comp.Swing = !ent.Comp.Swing;
                Dirty(ent);
                _popup.PopupClient(Loc.GetString(ent.Comp.Swing ? "lavaland-crusher-mode-swing-set" : "lavaland-crusher-mode-mark-set"), ent, user);
            },
        });
    }

    private void OnAttemptShoot(Entity<LavalandCrusherModeComponent> ent, ref AttemptShootEvent args)
    {
        if (ent.Comp.Swing)
            args.Cancelled = true;
    }
}
