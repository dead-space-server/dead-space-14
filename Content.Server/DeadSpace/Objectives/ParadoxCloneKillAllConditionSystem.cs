// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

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

            if (total == 0)
                return 1f;

            return Math.Min(1f, (float) dead / total);
        }

        // Not one of a rule's clones (handed out by an admin, say): there is nobody it could be about.
        return 0f;
    }
}
