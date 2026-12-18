// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Psychiatry;

/// <summary>Lavaland's mayhem in a bottle: every other humanoid is drawn as a blood-clawed demon over a red screen.</summary>
public sealed partial class PsychiatryClientSystem
{
    private const float MayhemRange = 20f;
    private static readonly ResPath DemonRsi = new("/Textures/_DeadSpace/Demons/demon_simple.rsi");
    private const string DemonState = "demon";

    /// <summary>Every look the demons have had, so a stuck one is still known and taken off.</summary>
    private static readonly string[] MayhemDemonStates = { DemonState, "slaughter_demon" };

    private readonly HashSet<Entity<HumanoidAppearanceComponent>> _demons = new();
    private readonly List<EntityUid> _demonsGone = new();
    private bool _mayhem;

    /// <summary>True while the local player is in the frenzy: it has the sprites to itself.</summary>
    private bool UpdateMayhem(float frameTime)
    {
        if (!_fxEnabled || _player.LocalEntity is not { } local || !HasComp<LavalandMayhemVisionComponent>(local))
        {
            if (_mayhem)
            {
                _mayhem = false;
                _overlays.RemoveOverlay<LavalandMayhemOverlay>();
                ClearVisuals();
            }

            return false;
        }

        if (!_mayhem)
        {
            _mayhem = true;
            ClearVisuals();
            RemoveOverlays();
            _overlays.AddOverlay(new LavalandMayhemOverlay());
        }

        RefreshActiveRemaps();

        _discoverAccum += frameTime;
        if (_discoverAccum < 0.2f)
            return true;

        _discoverAccum = 0f;
        _demons.Clear();
        _lookup.GetEntitiesInRange(Transform(local).Coordinates, MayhemRange, _demons);
        foreach (var demon in _demons)
        {
            if (demon.Owner != local && TryComp<SpriteComponent>(demon, out var sprite))
                ApplyRemap(demon, sprite, DemonRsi, DemonState, Loc.GetString("lavaland-mayhem-demon"), null);
        }

        _demonsGone.Clear();
        var remaps = EntityQueryEnumerator<PsychiatryRemapComponent>();
        while (remaps.MoveNext(out var uid, out _))
        {
            if (!TryComp<HumanoidAppearanceComponent>(uid, out var humanoid) || !_demons.Contains((uid, humanoid)))
                _demonsGone.Add(uid);
        }

        foreach (var uid in _demonsGone)
        {
            Restore(uid);
        }

        return true;
    }
}

public sealed partial class LavalandMayhemOverlay : Overlay
{
    private static readonly Color Red = Color.FromHex("#ff000012");

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    protected override void Draw(in OverlayDrawArgs args)
    {
        args.WorldHandle.DrawRect(args.WorldBounds, Red);
    }
}
