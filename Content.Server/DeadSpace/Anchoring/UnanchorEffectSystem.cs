// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

namespace Content.Server.DeadSpace.Anchoring;

/// <summary>
/// Tells a real unanchoring from a grid split or merge. The engine moves anchored entities to the other grid by
/// unanchoring them and anchoring them back within one call, so what is still unanchored on the next update has
/// really come loose.
/// </summary>
public sealed class UnanchorEffectSystem : EntitySystem
{
    private readonly List<(EntityUid Uid, IComponent Comp, Action Effect)> _pending = new();

    /// <summary>
    /// Runs <paramref name="effect"/> on the next update if the entity is still there and still unanchored.
    /// </summary>
    public void Defer(EntityUid uid, IComponent comp, Action effect)
    {
        if (!TerminatingOrDeleted(uid))
            _pending.Add((uid, comp, effect));
    }

    public override void Update(float frameTime)
    {
        // By index: an effect may unanchor something else.
        for (var i = 0; i < _pending.Count; i++)
        {
            var (uid, comp, effect) = _pending[i];
            if (comp.Deleted || TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid) || Transform(uid).Anchored)
                continue;

            try
            {
                effect();
            }
            catch (Exception e)
            {
                Log.Error($"Unanchor effect of {ToPrettyString(uid)} failed: {e}");
            }
        }

        _pending.Clear();
    }
}
