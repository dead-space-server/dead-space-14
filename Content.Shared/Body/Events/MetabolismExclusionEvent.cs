using Content.Shared.Chemistry.Reagent;

namespace Content.Shared.Body.Events;

/// <summary>
/// Event called by <see cref="Content.Server.Body.Systems.MetabolizerSystem"/> to get a list of
/// blood like reagents for metabolism to skip.
/// </summary>
[ByRefEvent]
//DS-14 start
public readonly record struct MetabolismExclusionEvent(List<ReagentId> Reagents)
{
    public MetabolismExclusionEvent() : this([]) { }
}
//DS-14 end
