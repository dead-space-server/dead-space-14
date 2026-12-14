using Content.Server.GameTicking.Rules.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;

namespace Content.Server.DeadSpace.Objectives;

public sealed partial class ParadoxCloneKillAllConditionSystem : EntitySystem
{
    [Dependency] private SharedMindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ParadoxCloneKillAllConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
    }

    private void OnGetProgress(EntityUid uid, ParadoxCloneKillAllConditionComponent comp, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = GetProgress(args.MindId);
    }

    private float GetProgress(EntityUid mindId)
    {
        var query = EntityQueryEnumerator<ParadoxCloneRuleComponent>();
        while (query.MoveNext(out _, out var rule))
        {
            if (!rule.CloneMinds.Contains(mindId))
                continue;

            var total = 0;
            var dead = 0;

            if (rule.OriginalMind is { } originalMind)
            {
                total++;
                if (TerminatingOrDeleted(originalMind) || !TryComp<MindComponent>(originalMind, out var original) || _mind.IsCharacterDeadIc(original))
                    dead++;
            }

            foreach (var cloneMind in rule.CloneMinds)
            {
                if (cloneMind == mindId)
                    continue;

                total++;
                if (TerminatingOrDeleted(cloneMind) || !TryComp<MindComponent>(cloneMind, out var clone) || _mind.IsCharacterDeadIc(clone))
                    dead++;
            }

            if (total == 0) return 1f;
            var ratio = (float)dead / total;
            return ratio > 1f ? 1f : ratio;
        }
        return 1f;
    }
}
