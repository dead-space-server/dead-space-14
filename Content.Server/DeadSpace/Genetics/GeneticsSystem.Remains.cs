// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Cloning;
using Content.Server.EUI;
using Content.Shared.Ghost;
using Robust.Shared.Player;
using Content.Server.DeadSpace.Changeling;
using Content.Shared.Body.Part;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Genetics;

internal sealed class PlantRecovery(EntityUid mind, EntityUid proxy)
{
    internal EntityUid Mind { get; } = mind;
    internal EntityUid Owner = proxy;
}

[RegisterComponent]
public sealed partial class PendingPlantRecoveryComponent : Component
{
    public EntityUid Mind;
    public EntityUid Body;
}

[RegisterComponent]
public sealed partial class GeneticRemainsComponent : Component
{
    public GenomeRecord Record = default!;
    internal PlantRecovery? Recovery;
    public string Name = string.Empty;
}

public sealed partial class GeneticsSystem
{
    [Dependency] private EuiManager _recoveryUi = default!;

    internal bool AbsorbInPlant(EntityUid victim, EntityUid mother)
    {
        if (ReadGenome(victim, false) is not { Species: not null } record)
            return false;

        var landing = Transform(mother).Coordinates;
        DropWornEquipment(victim, landing);
        foreach (var item in _hands.EnumerateHeld(victim).ToArray())
            _hands.TryDrop(victim, item, landing, checkActionBlocker: false);

        var candidates = new List<EntProtoId>();
        foreach (var kind in new[] { BodyPartType.Arm, BodyPartType.Leg, BodyPartType.Hand, BodyPartType.Foot })
        {
            foreach (var part in _body.GetBodyChildrenOfType(victim, kind))
            {
                if (MetaData(part.Id).EntityPrototype is { } proto)
                    candidates.Add(proto.ID);
            }
        }

        var piece = SpawnAtPosition(candidates.Count == 0 ? "VenusTissue" : _random.Pick(candidates).Id,
            landing);
        var remnant = EnsureComp<GeneticRemainsComponent>(piece);
        remnant.Record = record;
        remnant.Name = Name(victim);
        _meta.SetEntityName(piece, Loc.GetString("venus-tissue", ("part", Name(piece)), ("person", remnant.Name)));
        if (_cranialMind.TryGetMind(victim, out var mind, out var owner) && owner.OwnedEntity == victim)
        {
            var proxy = EntityManager.System<AbsorbedVoiceSystem>().Preserve(mother, victim, mind, owner);
            remnant.Recovery = new PlantRecovery(mind, proxy);
            Comp<AbsorbedVoiceComponent>(proxy).Recovery = remnant.Recovery;
        }
        _logs.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(mother)} absorbed {ToPrettyString(victim)}, leaving {ToPrettyString(piece)}");
        return true;
    }

    private bool TryRecoverRemains(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<GeneticRemainsComponent>(args.Used, out var sample))
            return false;
        args.Handled = true;
        if (!CanOperate(lab, GeneticsUiKey.Laboratory, args.User) || EntityManager.IsQueuedForDeletion(args.Used))
            return true;
        if (!_access.FindAccessTags(args.User).Contains("Genetics"))
        {
            _popup.PopupEntity(Loc.GetString("venus-geneticist"), lab.Owner, args.User);
            return true;
        }

        if (sample.Recovery is not { } recovery || !CanRecover(recovery) ||
            sample.Record.Species is not { } species || !_prototypes.TryIndex(species, out var race))
        {
            _popup.PopupEntity(Loc.GetString("venus-remnant-empty"), lab.Owner, args.User);
            return true;
        }
        const int cost = BodyCost + GeneticsIncubatorInfo.BrainCost;
        var order = new TissueOrder(race.Prototype, null, "", BodyPartType.Other, Guid.NewGuid(), species.Id,
            sample.Name, "", sample.Record.Skin, sample.Record, Recovery: recovery);
        if (_incubator.Reserve(lab, cost, order) is { } problem)
        {
            _popup.PopupEntity(Loc.GetString(problem), lab.Owner, args.User);
            return true;
        }
        _logs.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User)} started recovery of {ToPrettyString(recovery.Mind)} from {ToPrettyString(args.Used)}");
        _popup.PopupEntity(Loc.GetString("venus-recovery-start", ("cost", cost)), lab.Owner, args.User);
        QueueDel(args.Used);
        return true;
    }

    private bool CanRecover(PlantRecovery recovery) =>
        !TerminatingOrDeleted(recovery.Owner) && !EntityManager.IsQueuedForDeletion(recovery.Owner) &&
        TryComp<MindComponent>(recovery.Mind, out var mind) && mind.OwnedEntity == recovery.Owner &&
        (HasComp<GhostComponent>(recovery.Owner) ||
         TryComp<AbsorbedVoiceComponent>(recovery.Owner, out var voice) && voice.Recovery == recovery);

    private void FinishRecovery(EntityUid body, PlantRecovery recovery, GenomeRecord template, string name)
    {
        if (!CanRecover(recovery))
        {
            QueueDel(body);
            return;
        }

        ApplyLook(body, template);
        ApplyIdentity(body, template);
        ApplyStructural(body, template, onlyPublic: false, issueTransmitter: true, keepNative: true);
        _meta.SetEntityName(body, name);
        if (!HasComp<GhostComponent>(recovery.Owner))
        {
            _cranialMind.TransferTo(recovery.Mind, body, mind: Comp<MindComponent>(recovery.Mind));
            return;
        }

        var pending = EnsureComp<PendingPlantRecoveryComponent>(recovery.Owner);
        pending.Mind = recovery.Mind;
        pending.Body = body;
        if (TryComp<ActorComponent>(recovery.Owner, out var actor))
            OfferRecovery(recovery.Owner, pending, actor.PlayerSession);
    }

    private void OnRecoveryAttached(Entity<PendingPlantRecoveryComponent> ent, ref PlayerAttachedEvent args)
        => OfferRecovery(ent.Owner, ent.Comp, args.Player);

    private void OfferRecovery(EntityUid ghost, PendingPlantRecoveryComponent pending, ICommonSession player)
    {
        var mind = pending.Mind;
        var body = pending.Body;
        if (!TerminatingOrDeleted(body) && player.AttachedEntity == ghost)
            _recoveryUi.OpenEui(new AcceptCloningEui(() =>
            {
                if (player.AttachedEntity == ghost)
                    AcceptRecovery(ghost, mind, body);
            }), player);
        RemComp<PendingPlantRecoveryComponent>(ghost);
    }

    internal bool AcceptRecovery(EntityUid ghost, EntityUid mindId, EntityUid body)
    {
        if (!HasComp<GhostComponent>(ghost) || TerminatingOrDeleted(ghost) || TerminatingOrDeleted(body) ||
            EntityManager.IsQueuedForDeletion(body) || EntityManager.IsQueuedForDeletion(ghost) ||
            !TryComp<MindComponent>(mindId, out var mind) || mind.OwnedEntity != ghost || mind.CurrentEntity != ghost ||
            !_mobs.IsAlive(body) || _cranialMind.GetMind(body) != null)
            return false;

        _cranialMind.TransferTo(mindId, body, ghostCheckOverride: true, mind: mind);
        _cranialMind.UnVisit(mindId, mind);
        return mind.OwnedEntity == body;
    }
}
