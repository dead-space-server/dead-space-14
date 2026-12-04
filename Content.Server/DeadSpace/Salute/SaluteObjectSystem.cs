// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Chat.Systems;
using Content.Shared.DeadSpace.Salute;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Salute;

/// <summary>
/// Examining a <see cref="SaluteObjectComponent"/> tells the player they may salute it; pressing the salute key soon
/// after, while still in sight and in reach, salutes it after a short moment.
/// </summary>
public sealed partial class SaluteObjectSystem : EntitySystem
{
    /// <summary>
    /// Low enough to put the hint under everything else the examine shows.
    /// </summary>
    private const int HintPriority = -100;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SaluteObjectComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SaluteObjectComponent, SaluteDoAfterEvent>(OnSaluteDoAfter);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.Salute, InputCmdHandler.FromDelegate(OnSalutePressed, handle: false))
            .Register<SaluteObjectSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<SaluteObjectSystem>();
    }

    private void OnExamined(Entity<SaluteObjectComponent> ent, ref ExaminedEvent args)
    {
        if (!CanSalute(args.Examiner))
            return;

        args.PushMarkup(Loc.GetString(ent.Comp.ExamineHint), HintPriority);

        var ready = EnsureComp<SaluteReadyComponent>(args.Examiner);
        ready.Target = ent;
        ready.Until = _timing.CurTime + ent.Comp.Window;
    }

    private void OnSalutePressed(ICommonSession? session)
    {
        if (session?.AttachedEntity is not { } user ||
            !TryComp<SaluteReadyComponent>(user, out var ready))
            return;

        var target = ready.Target;
        RemCompDeferred<SaluteReadyComponent>(user);

        // Everything the client could have claimed is checked again here.
        if (_timing.CurTime > ready.Until ||
            !CanSalute(user) ||
            TerminatingOrDeleted(target) ||
            !TryComp<SaluteObjectComponent>(target, out var salute) ||
            !InReach(user, target, salute.Range) ||
            !_examine.CanExamine(user, target))
            return;

        var args = new DoAfterArgs(EntityManager, user, salute.Delay, new SaluteDoAfterEvent(), target, target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = null,
        };
        _doAfter.TryStartDoAfter(args);
    }

    private void OnSaluteDoAfter(Entity<SaluteObjectComponent> ent, ref SaluteDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        _chat.TryEmoteWithChat(args.User, ent.Comp.Emote);
    }

    /// <summary>
    /// Only something with hands can salute, as the emote itself demands.
    /// </summary>
    private bool CanSalute(EntityUid user) => HasComp<HandsComponent>(user) && HasComp<ActorComponent>(user);

    private bool InReach(EntityUid user, EntityUid target, float range)
    {
        var userPos = _transform.GetMapCoordinates(user);
        var targetPos = _transform.GetMapCoordinates(target);
        return userPos.MapId == targetPos.MapId && (userPos.Position - targetPos.Position).Length() <= range;
    }
}
