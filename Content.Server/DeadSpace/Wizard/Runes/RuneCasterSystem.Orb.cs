// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Emoting;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Wizard.Runes;

[RegisterComponent]
public sealed partial class RuneScryingOrbComponent : Component
{
    [DataField]
    public EntProtoId Projection = "RuneAstralProjection";

    [DataField]
    public float Duration = 20f;
}

[RegisterComponent]
public sealed partial class RuneAstralProjectionComponent : Component
{
    public EntityUid Body;

    public EntityUid Mind;

    public TimeSpan End;
}

[RegisterComponent]
public sealed partial class RuneAstralMarkerComponent : Component
{
    public EntityUid Body;
}

public sealed partial class RuneCasterSystem
{
    private void InitializeOrb()
    {
        SubscribeLocalEvent<RuneScryingOrbComponent, UseInHandEvent>(OnOrbUse);
        SubscribeLocalEvent<RuneCasterComponent, RuneAstralActionEvent>(OnAstralAction);
        SubscribeLocalEvent<RuneAstralProjectionComponent, SpeakAttemptEvent>((_, _, args) => args.Cancel());
        SubscribeLocalEvent<RuneAstralProjectionComponent, EmoteAttemptEvent>((_, _, args) => args.Cancel());
    }

    private void OnOrbUse(Entity<RuneScryingOrbComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (!TryBeginAstral(args.User, ent.Comp.Projection, ent.Comp.Duration))
            return;

        args.Handled = true;
    }

    private void OnAstralAction(Entity<RuneCasterComponent> ent, ref RuneAstralActionEvent args)
    {
        if (args.Handled || !CanWeave(ent))
            return;

        if (!Proto.TryIndex(ent.Comp.AstralPolymorph, out PolymorphPrototype? proto))
            return;

        var configuration = proto.Configuration with { Duration = ent.Comp.AstralDuration };
        if (_polymorph.PolymorphEntity(ent, configuration) is not { } morphed)
            return;

        PayAstralStrain(ent);
        _container.TryRemoveFromContainer(morphed, true);
        var marker = Spawn(ent.Comp.AstralMarker, Transform(morphed).Coordinates);
        EnsureComp<RuneAstralMarkerComponent>(marker).Body = morphed;
        args.Handled = true;
    }

    private void PayAstralStrain(Entity<RuneCasterComponent> caster)
    {
        var cost = caster.Comp.AstralStrain;
        if (cost <= 0f)
            return;

        var before = GetStrain(caster.Comp);
        var after = before + cost;
        if (after > caster.Comp.MaxStrain)
        {
            SetStrain(caster, caster.Comp, caster.Comp.MaxStrain * 0.99f);
            Surge(caster);
            return;
        }

        SetStrain(caster, caster.Comp, after);
        WarnStrain(caster, before / caster.Comp.MaxStrain, after / caster.Comp.MaxStrain);
    }

    private bool TryBeginAstral(EntityUid user, EntProtoId projectionId, float seconds)
    {
        if (_mobState.IsDead(user))
            return false;

        if (!_mind.TryGetMind(user, out var mindId, out var mind) || mind.VisitingEntity != null)
            return false;

        var projection = Spawn(projectionId, Transform(user).Coordinates);
        var astral = EnsureComp<RuneAstralProjectionComponent>(projection);
        astral.Body = user;
        astral.Mind = mindId;
        astral.End = Timing.CurTime + TimeSpan.FromSeconds(seconds);
        _mind.Visit(mindId, projection, mind);
        _popup.PopupEntity(Loc.GetString("rune-orb-leave", ("seconds", (int) seconds)), projection, projection, PopupType.Medium);
        return true;
    }

    private void UpdateOrb()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<RuneAstralProjectionComponent>();
        while (query.MoveNext(out var uid, out var astral))
        {
            var visiting = TryComp<MindComponent>(astral.Mind, out var mind) && mind.VisitingEntity == uid;
            if (visiting && now < astral.End && !TerminatingOrDeleted(astral.Body) && !_mobState.IsDead(astral.Body))
                continue;

            if (visiting)
            {
                _mind.UnVisit(astral.Mind, mind);
                _popup.PopupEntity(Loc.GetString("rune-orb-return"), astral.Body, astral.Body, PopupType.Medium);
            }

            QueueDel(uid);
        }

        var markers = EntityQueryEnumerator<RuneAstralMarkerComponent>();
        while (markers.MoveNext(out var marker, out var mark))
        {
            if (TerminatingOrDeleted(mark.Body))
            {
                QueueDel(marker);
                continue;
            }

            _transform.SetCoordinates(marker, Transform(mark.Body).Coordinates);
        }
    }
}
