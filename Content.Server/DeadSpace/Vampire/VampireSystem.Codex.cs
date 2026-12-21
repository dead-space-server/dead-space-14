// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Antag;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Humanoid;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    [Dependency] private SharedUserInterfaceSystem _codexUi = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private AntagSelectionSystem _antags = default!;

    private static readonly ProtoId<VampireLessonPrototype> BindingLesson = "VampireRiteBind";
    private static readonly EntProtoId CodexAction = "ActionVampireCodex";

    private void InitializeCodex()
    {
        SubscribeLocalEvent<VampireComponent, VampireChooseClanMessage>(OnChooseClan);
        SubscribeLocalEvent<VampireComponent, VampireLearnMessage>(OnLearn);
        SubscribeLocalEvent<VampireComponent, VampireCodexActionEvent>(OnCodexAction);
    }

    public void OpenCodex(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.Codex is null)
        {
            _actions.AddAction(vampire, ref vampire.Comp.Codex, CodexAction);
            var ui = EnsureComp<UserInterfaceComponent>(vampire);
            _codexUi.SetUi((vampire.Owner, ui), VampireCodexKey.Key, new InterfaceData("VampireCodexBoundUserInterface"));
        }

        EnsureBindingRite(vampire);
        RefreshCodex(vampire);
        _codexUi.TryOpenUi(vampire.Owner, VampireCodexKey.Key, vampire.Owner);
    }

    private void OnCodexAction(Entity<VampireComponent> vampire, ref VampireCodexActionEvent args)
    {
        if (args.Handled)
            return;

        OpenCodex(vampire);
        args.Handled = true;
    }

    private void RefreshCodex(Entity<VampireComponent> vampire)
    {
        RefreshVitals(vampire);
        if (!HasComp<UserInterfaceComponent>(vampire) || vampire.Comp.Codex is null)
            return;

        var profile = vampire.Comp.Profile;
        ProtoId<VampireClanPrototype>? clan = default;
        if (profile != null)
            clan = new ProtoId<VampireClanPrototype>(profile.ID);
        var progress = CountClanProgress(vampire);
        vampire.Comp.DisplayedClanProgress = progress;
        _codexUi.SetUiState(vampire.Owner, VampireCodexKey.Key, new VampireCodexState(
            clan,
            vampire.Comp.Blood, profile != null ? vampire.Comp.BloodCapacity : 0, vampire.Comp.Insight,
            vampire.Comp.Learned.Keys.ToList(), vampire.Comp.Fledgling, CountThralls(vampire),
            TryComp<VampireRuleComponent>(vampire.Comp.ClanWar, out var war) ? war.Elders.Keys.ToList() : null, vampire.Comp.Honk,
            progress.Thralls, progress.Followers, progress.PersonalThralls,
            vampire.Comp.Coffin is { } coffin && !TerminatingOrDeleted(coffin)));
    }

    private void OnChooseClan(Entity<VampireComponent> vampire, ref VampireChooseClanMessage args)
    {
        if (args.Actor != vampire.Owner || vampire.Comp.Profile != null ||
            !_prototypes.TryIndex(args.Clan, out var clan) || !_mobs.IsAlive(vampire))
            return;

        if (TryComp<VampireRuleComponent>(vampire.Comp.ClanWar, out var war) &&
            !war.Elders.TryAdd(clan.Clan, vampire.Owner))
        {
            RefreshCodex(vampire);
            return;
        }

        AssignClan(vampire, clan);
        if (war != null)
        {
            foreach (var claimant in war.Participants)
            {
                if (TryComp<VampireComponent>(claimant, out var contender) && contender.Profile == null)
                    RefreshCodex((claimant, contender));
            }
        }
        if (_minds.TryGetMind(vampire.Owner, out var mindId, out var mind))
        {
            if (war != null)
                _minds.TryAddObjective(mindId, mind, "VampireClanWarObjective");
            else if (!vampire.Comp.MidroundElder)
            {
                _minds.TryAddObjective(mindId, mind, "VampireSoloBindObjective");
                _minds.TryAddObjective(mindId, mind, "VampireSoloDevourObjective");
                _minds.TryAddObjective(mindId, mind, "VampireMasqueradeObjective");
            }
        }

        if (vampire.Comp.Coffin is { } coffin && Transform(vampire).ParentUid == coffin)
        {
            PrepareAwakening(coffin);
            vampire.Comp.EmergeAt = _timing.CurTime + TimeSpan.FromSeconds(0.65);
        }

        _codexUi.CloseUi(vampire.Owner, VampireCodexKey.Key, vampire.Owner);
    }

    private void AssignClan(Entity<VampireComponent> vampire, VampireClanPrototype clan)
    {
        vampire.Comp.Profile = clan;
        vampire.Comp.Clan = clan.Clan;
        vampire.Comp.Blood = Math.Min(vampire.Comp.BloodCapacity, vampire.Comp.Blood);
        vampire.Comp.BloodDue = _timing.CurTime + TimeSpan.FromSeconds(45);
        RefreshCombatState(vampire);
        _actions.AddAction(vampire, ref vampire.Comp.Feed, FeedAction);

        EnsureBindingRite(vampire);
        if (clan.Clan == VampireClan.Nosferatu)
            ApplyNosferatuAppearance(vampire);

        _antags.SendBriefing(vampire.Owner, Loc.GetString(clan.Briefing), Color.Red, null);
        RefreshCodex(vampire);
    }

    private void EnsureBindingRite(Entity<VampireComponent> vampire)
    {
        if (vampire.Comp.Profile == null || vampire.Comp.Learned.ContainsKey(BindingLesson))
            return;

        if (_prototypes.Index(BindingLesson).Action is { } binding && _actions.AddAction(vampire, binding) is { } action)
        {
            PrepareDiscipline(vampire.Comp, action);
            vampire.Comp.Learned.Add(BindingLesson, action);
        }
    }

    private void OnLearn(Entity<VampireComponent> vampire, ref VampireLearnMessage args)
    {
        if (args.Actor != vampire.Owner || vampire.Comp.Profile == null || !_mobs.IsAlive(vampire) ||
            !_prototypes.TryIndex(args.Lesson, out var lesson) || lesson.Price <= 0 ||
            vampire.Comp.Learned.ContainsKey(args.Lesson) || vampire.Comp.Insight < lesson.Price ||
            (lesson.RequiresCoffin && (vampire.Comp.Coffin is not { } coffin || TerminatingOrDeleted(coffin))) ||
            (lesson.Clan is { } clan && clan != vampire.Comp.Clan) ||
            (lesson.Branch == VampireBranch.Honk && !vampire.Comp.Honk) ||
            ((lesson.ElderOnly || lesson.Primordial) && vampire.Comp.Fledgling) ||
            (lesson.Requires is { } requirement && !vampire.Comp.Learned.ContainsKey(requirement)))
            return;

        if (lesson.RequiredClanThralls > 0 || lesson.RequiredClanFollowers > 0 || lesson.RequiredPersonalThralls > 0)
        {
            var progress = CountClanProgress(vampire);
            if (progress.Thralls < lesson.RequiredClanThralls || progress.Followers < lesson.RequiredClanFollowers ||
                progress.PersonalThralls < lesson.RequiredPersonalThralls)
            {
                RefreshCodex(vampire);
                return;
            }
        }

        EntityUid? action = null;
        if (lesson.Action is { } actionPrototype)
        {
            action = _actions.AddAction(vampire, actionPrototype);
            if (action is { } learnedAction)
                PrepareDiscipline(vampire.Comp, learnedAction);
            if (action is null)
                return;
        }
        else if (!lesson.Passive && !lesson.Upgrade)
            return;

        vampire.Comp.Learned.Add(args.Lesson, action);
        if (args.Lesson == CommuneLesson)
        {
            foreach (var follower in GetClanRetinue(vampire))
                GrantCommuneReply(follower, vampire);
        }
        if (args.Lesson.Id == ShadowStride)
        {
            vampire.Comp.InShadow = IsInShadow(Transform(vampire).Coordinates);
            _speed.RefreshMovementSpeedModifiers(vampire);
        }
        vampire.Comp.Insight -= lesson.Price;
        PlayStudy(vampire);
        RefreshCodex(vampire);
    }
}
