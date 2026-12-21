// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Magic;
using Content.Shared.Magic.Events;

namespace Content.Server.DeadSpace.AIrev;

/// <summary>
/// Hands a parasite cast back to <see cref="AIrevParasiteMasterSystem"/> after the magic system has handled it, so the
/// host is counted only if the spell really went off. A separate system because one system's subscriptions to the
/// same event must all share the same ordering, and the master system needs to run before the magic system.
/// </summary>
public sealed partial class AIrevParasiteCastSystem : EntitySystem
{
    [Dependency] private AIrevParasiteMasterSystem _master = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChangeComponentsSpellEvent>(OnCast, after: [typeof(MagicSystem)]);
    }

    private void OnCast(ChangeComponentsSpellEvent args)
    {
        _master.FinishCast(args);
    }
}
