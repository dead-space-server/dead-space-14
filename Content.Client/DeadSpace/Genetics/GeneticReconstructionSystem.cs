// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Humanoid;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticReconstructionSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private MarkingManager _markings = default!;

    private readonly Dictionary<EntityUid, EntityUid> _projections = new();
    private readonly HashSet<EntityUid> _pending = new();

    public override void Initialize()
    {
        base.Initialize();
        UpdatesOutsidePrediction = true;
        SubscribeLocalEvent<GeneticReconstructorComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<GeneticReconstructorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<GeneticReconstructorComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<GeneticReconstructorComponent> pad, ref ComponentStartup args)
    {
        if (pad.Comp.Image != null)
            _pending.Add(pad);
    }

    private void OnState(Entity<GeneticReconstructorComponent> pad, ref AfterAutoHandleStateEvent args)
        => _pending.Add(pad);

    private void OnShutdown(Entity<GeneticReconstructorComponent> pad, ref ComponentShutdown args)
    {
        _pending.Remove(pad);
        RemoveProjection(pad);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_pending.Count == 0)
            return;

        foreach (var uid in _pending)
        {
            if (!TerminatingOrDeleted(uid) && TryComp<GeneticReconstructorComponent>(uid, out var pad))
                UpdateProjection((uid, pad));
        }
        _pending.Clear();
    }

    private void RemoveProjection(EntityUid pad)
    {
        if (_projections.Remove(pad, out var uid) && !TerminatingOrDeleted(uid))
            QueueDel(uid);
    }

    private void UpdateProjection(Entity<GeneticReconstructorComponent> pad)
    {
        RemoveProjection(pad);
        if (pad.Comp.Image is not { Species: { } id } image ||
            !_prototypes.TryIndex<SpeciesPrototype>(id, out var species))
            return;

        var uid = SpawnAttachedTo(species.DollPrototype, new EntityCoordinates(pad, Vector2.Zero));
        if (!ApplySpecimen(uid, image, projected: true) || !TryComp<SpriteComponent>(uid, out var sprite))
        {
            QueueDel(uid);
            return;
        }

        _projections.Add(pad, uid);
        _sprites.SetDrawDepth((uid, sprite), (int) DrawDepth.Mobs);
        _sprites.SetOffset((uid, sprite), new Vector2(0, 0.19f));
    }

    public bool ApplySpecimen(EntityUid uid, GeneticSpecimen image, bool projected = false)
    {
        if (!TryComp<HumanoidAppearanceComponent>(uid, out var appearance) ||
            !TryComp<SpriteComponent>(uid, out var sprite))
            return false;

        if (image.Species is { } species && appearance.Species.Id != species)
            _humanoid.SetSpecies(uid, species, sync: false, humanoid: appearance);
        _humanoid.SetSex(uid, image.Sex, sync: false);
        _humanoid.SetSkinColor(uid, image.Skin, sync: false, verify: false);
        appearance.EyeColor = image.Eyes;
        var markings = appearance.MarkingSet;
        markings.Clear();
        if (image is { Quality: 100, Features: { } features })
        {
            foreach (var feature in features.Split('|'))
            {
                var parts = feature.Split(':', 2);
                if (parts.Length != 2 || !byte.TryParse(parts[0], out var value))
                    continue;

                var mark = parts[1].EndsWith('@') ? new Marking(parts[1][..^1], 0) : Marking.ParseFromDbString(parts[1]);
                if (mark is { } known && _markings.TryGetMarking(known, out var proto) &&
                    proto.MarkingCategory == (MarkingCategories) value)
                    markings.AddBack(proto.MarkingCategory, known);
            }
        }
        _humanoid.RefreshAppearance(uid, appearance);
        _sprites.SetColor((uid, sprite), projected
            ? new Color(0.68f, 0.94f, 1f, 0.35f + image.Quality * 0.004f)
            : Color.White.WithAlpha(0.4f + image.Quality * 0.006f));
        if (image.Proportions != default)
            _sprites.SetScale((uid, sprite), Vector2.Clamp(image.Proportions, new Vector2(0.6f), new Vector2(1.5f)));
        return true;
    }
}
