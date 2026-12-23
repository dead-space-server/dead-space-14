// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;

namespace Content.Client.DeadSpace.Gizmo;

public sealed class GizmoItemVisualsSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;

    [Dependency] private readonly IOverlayManager _overlays = default!;
    [Dependency] private readonly IPlayerManager _players = default!;
    [Dependency] private readonly IResourceCache _cache = default!;

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<GizmoHudOverlay>();
        base.Shutdown();
    }

    private void OnCaseState(Entity<GizmoCaseComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.Kind == GizmoCaseKind.Manipulator)
            SetState(ent, "arm" + ent.Comp.Facing + (ent.Comp.Loaded ? "-loaded" : "") + (ent.Comp.Moving ? "-moving" : ""));
        else if (ent.Comp.Kind is GizmoCaseKind.Turret or GizmoCaseKind.DirectionalMine)
        {
            var name = ent.Comp.Kind == GizmoCaseKind.Turret ? "turret" : "directionalmine";
            SetState(ent, ent.Comp.Facing == 0 ? name : name + ent.Comp.Facing);
        }
    }

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new GizmoHudOverlay(EntityManager, _players, _cache));
        SubscribeLocalEvent<GizmoCaseComponent, AfterAutoHandleStateEvent>(OnCaseState);
        SubscribeLocalEvent<GizmoBoardComponent, ComponentStartup>(OnBoardStartup);
        SubscribeLocalEvent<GizmoBoardComponent, AfterAutoHandleStateEvent>(OnBoardState);
        SubscribeLocalEvent<GizmoDiskComponent, ComponentStartup>(OnDiskStartup);
        SubscribeLocalEvent<GizmoDiskComponent, AfterAutoHandleStateEvent>(OnDiskState);
    }

    private void OnBoardStartup(Entity<GizmoBoardComponent> ent, ref ComponentStartup args)
    {
        RefreshBoard(ent);
    }

    private void OnBoardState(Entity<GizmoBoardComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshBoard(ent);
    }

    private void OnDiskStartup(Entity<GizmoDiskComponent> ent, ref ComponentStartup args)
    {
        RefreshDisk(ent);
    }

    private void OnDiskState(Entity<GizmoDiskComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshDisk(ent);
    }

    private void RefreshBoard(Entity<GizmoBoardComponent> ent)
    {
        var state = ent.Comp.Stage switch
        {
            GizmoBoardStage.Drawn => ent.Comp.SpriteState + "-drawn",
            GizmoBoardStage.Etched => ent.Comp.SpriteState + "-etched",
            GizmoBoardStage.Soldered => ent.Comp.SpriteState + "-soldered",
            GizmoBoardStage.Burnt => ent.Comp.SpriteState + "-burnt",
            _ => ent.Comp.SpriteState,
        };

        SetState(ent, state);
    }

    private void RefreshDisk(Entity<GizmoDiskComponent> ent)
    {
        var state = ent.Comp.Kind switch
        {
            GizmoDiskKind.Antivirus => "disk-antivirus",
            GizmoDiskKind.AntivirusSpider => "disk-antivirus-spider",
            GizmoDiskKind.AntivirusGlitch => "disk-antivirus-glitch",
            GizmoDiskKind.AntivirusAdware => "disk-antivirus-adware",
            GizmoDiskKind.VirusSpider => "disk-virus-spider",
            GizmoDiskKind.VirusGlitch => "disk-virus-glitch",
            GizmoDiskKind.VirusAdware => "disk-virus-adware",
            _ => "disk",
        };

        SetState(ent, state);
    }

    private void SetState(EntityUid uid, string state)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite))
            _sprite.LayerSetRsiState((uid, sprite), 0, state);
    }
}
