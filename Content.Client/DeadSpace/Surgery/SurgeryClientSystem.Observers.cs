// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryClientSystem
{
    [Dependency] private IGameTiming _clock = default!;
    private readonly Dictionary<EntityUid, ObservedSite> _observed = new();
    private readonly SurgeryGuideOverlay _mark = new();
    private TimeSpan _nextStroke;

    private sealed class ObservedSite(SurgerySiteComponent site)
    {
        public readonly SurgerySiteComponent Site = site;
        public bool Changed = true;
        public SurgeryField? Field;
        public SurgeryStrokeMessage? Stroke;
        public TimeSpan Until;
    }

    private static Vector2 ToolTip(SurgeryVerbKind verb) => verb switch
    {
        SurgeryVerbKind.SawBone => new Vector2(11, 21),
        SurgeryVerbKind.MendBone => new Vector2(23, 7),
        SurgeryVerbKind.Retract => new Vector2(5, 16),
        SurgeryVerbKind.Cauterize => new Vector2(6, 15),
        SurgeryVerbKind.Drill => new Vector2(2, 12),
        SurgeryVerbKind.Clamp or SurgeryVerbKind.Stanch => new Vector2(4, 16),
        SurgeryVerbKind.Inject => new Vector2(9, 22),
        SurgeryVerbKind.Chop => new Vector2(8, 17),
        _ => new Vector2(3, 14),
    };

    private void ShareStroke(EntityUid patient, Vector2 mouse)
    {
        if (_board == null || _verb == SurgeryVerbKind.Inspect || _clock.CurTime < _nextStroke
            || !TryComp<SpriteComponent>(patient, out var sprite))
            return;

        var local = ToLocal(patient, sprite, mouse);
        if (Math.Abs(local.X) > 0.5f || Math.Abs(local.Y) > 0.5f)
            return;

        _nextStroke = _clock.CurTime + TimeSpan.FromMilliseconds(125);
        RaiseNetworkEvent(new SurgeryStrokeMessage
        {
            Patient = _board.Patient,
            Revision = _board.Stage.Revision,
            Verb = _verb,
            X = (byte) MathF.Round((local.X + 0.5f) * 255f),
            Y = (byte) MathF.Round((local.Y + 0.5f) * 255f),
            Progress = (byte) MathF.Round(Math.Clamp(_frontier, 0f, 1f) * 255f),
        });
    }

    private void OnStroke(SurgeryStrokeMessage message, EntitySessionEventArgs args)
    {
        if (!TryGetEntity(message.Patient, out var uid) || !_observed.TryGetValue(uid.Value, out var view)
            || message.Revision != view.Site.Revision)
            return;

        view.Stroke = message;
        view.Until = _clock.CurTime + TimeSpan.FromMilliseconds(300);
    }

    private void ProjectField(SurgeryField field, EntityUid patient, UIBox2 area, bool back)
    {
        field.Project(ToWorld(patient, Texel(area.Left, area.Top, back)),
            ToWorld(patient, Texel(area.Right, area.Top, back)),
            ToWorld(patient, Texel(area.Left, area.Bottom, back)));
    }

    private void RefreshObservedField(EntityUid patient, ObservedSite view, LimbZone zone)
    {
        view.Changed = false;
        var site = view.Site;
        var skin = false;
        var boneClosed = false;
        var cavity = false;
        foreach (var layer in site.Layers)
        {
            var open = layer.Retracted || layer.Integrity < 0.9f;
            switch (layer.Kind)
            {
                case SurgeryLayerKind.Skin:
                    skin = zone == LimbZone.Mouth ? open : layer.Retracted;
                    break;
                case SurgeryLayerKind.Bone:
                    boneClosed = !open;
                    break;
                case SurgeryLayerKind.Cavity:
                case SurgeryLayerKind.Globe:
                    cavity |= open;
                    break;
            }
        }

        cavity &= !site.Back && !boneClosed && site.Part.Length == 0;
        var limb = zone is not (LimbZone.Head or LimbZone.Torso or LimbZone.Groin or LimbZone.Eyes);
        if ((!cavity && !(limb && skin)) || !TryComp<LimbBodyComponent>(patient, out var body))
        {
            view.Field = null;
            return;
        }

        var field = view.Field ??= new SurgeryField();
        var organs = new List<byte>();
        if (cavity)
        {
            var machine = MachineBody(patient);
            foreach (var organ in _proto.EnumeratePrototypes<SurgeryOrganPrototype>())
            {
                if (!organ.InZone(zone, machine) || !Enum.TryParse<LimbOrgan>(organ.ID, out var kind)
                    || (body.Present & (LimbOrganMask) (1 << (int) kind)) == 0
                    || (int) kind < body.Organs.Count && body.Organs[(int) kind].Missing)
                    continue;

                organs.Add((byte) kind);
            }
        }

        var species = CompOrNull<HumanoidAppearanceComponent>(patient)?.Species.Id ?? "";
        field.Vitals = body;
        field.Show(organs.ToArray(), [], byte.MaxValue, false, false, zone, species);
        Texture? item = null;
        if (cavity && TryComp<SurgeryCavityComponent>(patient, out var hold))
        {
            var (net, proto) = zone switch
            {
                LimbZone.Head => (hold.HeadItem, hold.HeadProto),
                LimbZone.Torso => (hold.ChestItem, hold.ChestProto),
                LimbZone.Groin => (hold.AbdomenItem, hold.AbdomenProto),
                _ => (NetEntity.Invalid, ""),
            };
            item = net.Valid ? ItemIcon(net) : null;
            if (item == null && proto.Length != 0 && _proto.TryIndex<EntityPrototype>(proto, out var fallback))
                item = _sprites.GetPrototypeIcon(fallback).Default;
        }

        var embedded = LimbWoundRules.IsBody(zone) && (int) zone < body.Zones.Count
            && body.Zones[LimbWoundRules.Index(zone)].Embedded;
        field.Foreign(GetNetEntity(patient), zone, item, embedded ? ShardIcon() : null);
    }

    internal bool TryGetObserved(EntityUid patient, out SurgeryField? field, out SurgeryStrokeMessage? stroke)
    {
        field = null;
        stroke = null;
        if (!_observed.TryGetValue(patient, out var view))
            return false;

        var site = view.Site;
        var zone = VisualZone(site.Zone, site.Part, site.Queued);
        if (site.Back != Prone(patient) || !WoundsOn(patient) || ZoneSevered(patient, zone)
            || LimbCoverRules.Worn(patient, site.Zone, EntityManager, _inventory)
            || SurgeryPartPrototype.CoverOf(_proto, site.Part, null) is { } cover
            && LimbCoverRules.Worn(patient, cover, EntityManager, _inventory)
            || !Seen(patient))
            return false;

        if (_clock.CurTime < view.Until)
            stroke = view.Stroke;
        if (view.Changed)
            RefreshObservedField(patient, view, zone);
        if (view.Field == null || !MarkOf(zone, site.Back, out var mark))
            return true;

        field = view.Field;
        ProjectField(field, patient, FieldBounds(patient, zone, mark, site.Part), site.Back);
        field.Alive = !TryComp<MobStateComponent>(patient, out var mob) || mob.CurrentState != MobState.Dead;
        field.Animate(_guide.Clock);
        return true;
    }

    internal void DrawObserved(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        foreach (var (patient, view) in _observed)
        {
            var site = view.Site;
            if (_patient == patient && _board != null || _picking == patient || TerminatingOrDeleted(patient))
                continue;

            var xform = Transform(patient);
            if (xform.MapID != args.MapId
                || !args.WorldAABB.Contains(_transform.GetWorldPosition(xform))
                || !TryGetObserved(patient, out var field, out var stroke))
                continue;

            if (!SurgeryWounds.Open(site.Layers) && _stay != patient && _standing.IsDown(patient)
                && Line(site.Zone, site.Part, AcrossOf(site), site.Back, out var start, out var end, patient))
            {
                _mark.Anchor = patient;
                _mark.LocalA = start;
                _mark.LocalB = end;
                _mark.Cutting = stroke?.Verb == SurgeryVerbKind.Incise;
                _mark.CutColor = SurgeryWoundPainter.Tip(InkOf(patient));
                _mark.Cover = (stroke?.Progress ?? 0) / 255f;
                _mark.PixelDash(handle, DashInk(patient), 2, 1);
            }

            field?.Draw(handle);
            if (stroke != null && ItemIcon(stroke.Tool) is { } texture)
            {
                var point = ToWorld(patient, new Vector2(stroke.X, stroke.Y) / 255f - new Vector2(0.5f));
                var tip = ToolTip(stroke.Verb);
                var from = point - new Vector2(tip.X, 32f - tip.Y) / 64f;
                handle.DrawTextureRect(texture, Box2.FromDimensions(from, new Vector2(0.5f)));
            }
        }
    }
}
