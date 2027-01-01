// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Clothing;
using Content.Shared.DeadSpace.TheCircle.Echo;
using Content.Shared.DeadSpace.ThermalVision;
using Content.Shared.NPC.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.TheCircle.Echo;

/// <summary>Tells the wearer of the headphones who around them is whose.</summary>
public sealed partial class EchoHeadphonesSystem : EntitySystem
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.5);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private NpcFactionSystem _faction = default!;

    private readonly HashSet<Entity<ThermalVisibleComponent>> _around = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EchoHeadphonesComponent, ClothingGotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<EchoHeadphonesComponent, ClothingGotUnequippedEvent>(OnUnequipped);
    }

    private void OnEquipped(Entity<EchoHeadphonesComponent> ent, ref ClothingGotEquippedEvent args)
    {
        var hearing = EnsureComp<EchoHearingComponent>(args.Wearer);
        hearing.Headphones = ent;
        hearing.Colors = GetColors(ent, args.Wearer);
        Dirty(args.Wearer, hearing);
    }

    private void OnUnequipped(Entity<EchoHeadphonesComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        RemComp<EchoHearingComponent>(args.Wearer);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<EchoHearingComponent>();
        while (query.MoveNext(out var uid, out var hearing))
        {
            if (_timing.CurTime < hearing.NextUpdate || !TryComp<EchoHeadphonesComponent>(hearing.Headphones, out var comp))
                continue;

            hearing.NextUpdate = _timing.CurTime + Interval;
            var colors = GetColors((hearing.Headphones, comp), uid);
            if (colors.Count == hearing.Colors.Count && !colors.Except(hearing.Colors).Any())
                continue;

            hearing.Colors = colors;
            Dirty(uid, hearing);
        }
    }

    private Dictionary<NetEntity, Color> GetColors(Entity<EchoHeadphonesComponent> ent, EntityUid wearer)
    {
        var colors = new Dictionary<NetEntity, Color>();
        _around.Clear();
        _lookup.GetEntitiesInRange(Transform(wearer).Coordinates, ent.Comp.Range + 2f, _around);
        foreach (var (uid, _) in _around)
        {
            if (uid == wearer)
                continue;

            foreach (var group in ent.Comp.Groups)
            {
                if (!Fits(group, uid) || group.OwnOnly && !Fits(group, wearer))
                    continue;

                colors[GetNetEntity(uid)] = group.Color;
                break;
            }
        }

        return colors;
    }

    private bool Fits(EchoGroup group, EntityUid uid)
    {
        return _faction.IsMemberOfAny(uid, group.Factions) || _whitelist.IsWhitelistPass(group.Whitelist, uid);
    }
}
