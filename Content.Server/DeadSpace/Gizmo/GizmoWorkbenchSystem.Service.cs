// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Text.Json;
using Content.Server.Materials;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Research.Prototypes;
using Robust.Shared.ContentPack;
using Robust.Shared.Player;
using Robust.Shared.Utility;
using Bench = Robust.Shared.GameObjects.Entity<Content.Shared.DeadSpace.Gizmo.Components.GizmoWorkbenchComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoWorkbenchSystem
{
    [Dependency] private SharedHandsSystem _benchHands = default!;
    [Dependency] private IResourceManager _resources = default!;
    [Dependency] private MaterialStorageSystem _materials = default!;

    private static readonly ResPath SchematicsRoot = new("/gizmo/schematics");
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true, IgnoreReadOnlyProperties = true };

    private static bool LayoutPresent(GizmoBoardLayout? layout) =>
        layout?.Parts is { Count: <= 32 } && layout.Traces is { Count: <= 560 } && layout.Vias is { Count: <= 186 } &&
        layout.Contacts != null &&
        layout.Parts.All(p => p != null && p.Part is { Length: > 0 and <= 80 } && p.Name is { Length: > 0 and <= 40 });

    public static Dictionary<string, GizmoBoardLayout>? ReadSchematics(System.IO.TextReader reader)
    {
        var files = GizmoJson.Read<Dictionary<string, GizmoBoardLayout>>(reader, GizmoBoardTemplate.MaxEncodedLength, Options);
        return files is { Count: <= 16 } && files.All(entry =>
            GizmoBoardTemplate.ValidName(entry.Key) && LayoutPresent(entry.Value)) ? files : null;
    }

    private GizmoBoardLayout? Schematics(Bench ent, EntityUid user, string name = "", GizmoBoardLayout? save = null)
    {
        if (!TryComp<ActorComponent>(user, out var actor))
            return null;

        var path = SchematicsRoot / (actor.PlayerSession.UserId + ".json");
        try
        {
            var files = new Dictionary<string, GizmoBoardLayout>();
            if (_resources.UserData.Exists(path))
            {
                using var reader = _resources.UserData.OpenText(path);
                if (ReadSchematics(reader) is not { } loaded)
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-template-io-error"), ent, user);
                    return null;
                }
                files = loaded;
            }

            if (save != null)
            {
                if (!GizmoBoardTemplate.ValidName(name) || files.Count >= 16 && !files.ContainsKey(name))
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-schematic-limit"), ent, user);
                    return null;
                }
                files[name] = save;
                var encoded = JsonSerializer.Serialize(files, Options);
                if (encoded.Length > GizmoBoardTemplate.MaxEncodedLength)
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-schematic-size"), ent, user);
                    return null;
                }
                _resources.UserData.CreateDir(SchematicsRoot);
                using var writer = _resources.UserData.OpenWriteText(path);
                writer.Write(encoded);
                _popup.PopupEntity(Loc.GetString("gizmo-schematic-saved", ("name", name)), ent, user);
            }

            _ui.ServerSendUiMessage(ent.Owner, GizmoWorkbenchUiKey.Key,
                new GizmoSchematicsMessage(files.Keys.Order().ToArray()), user);
            return files.GetValueOrDefault(name);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to access schematics: {e}");
            _popup.PopupEntity(Loc.GetString("gizmo-template-io-error"), ent, user);
            return null;
        }
    }

    private void OnBenchAction(Bench ent, ref GizmoBenchMessage msg)
    {
        if (msg.Key is not { Length: <= 40 })
            return;
        var user = msg.Actor;
        if (msg.Action == GizmoBenchAction.Recycle)
        {
            Recycle(ent, msg.Key, user);
            return;
        }
        if (msg.Action == GizmoBenchAction.Preview)
        {
            if (_clock.CurTime < ent.Comp.NextSchematicWrite || !GizmoBoardTemplate.ValidName(msg.Key))
                return;
            ent.Comp.NextSchematicWrite = _clock.CurTime + TimeSpan.FromSeconds(0.5);
            if (Schematics(ent, user, msg.Key) is { } preview &&
                GizmoNetlist.Validate(preview, 32, 24, 560, 32, _proto) == GizmoLayoutError.None)
                _ui.ServerSendUiMessage(ent.Owner, GizmoWorkbenchUiKey.Key, new GizmoPreviewMessage(preview), user);
            return;
        }
        if (Board(ent) is not { } board)
            return;

        var b = board.Comp;
        var editable = b.Stage is GizmoBoardStage.Drawn or GizmoBoardStage.Blank;
        switch (msg.Action)
        {
            case GizmoBenchAction.Export:
            case GizmoBenchAction.Import:
            case GizmoBenchAction.Save:
            case GizmoBenchAction.Load:
            case GizmoBenchAction.Begin:
                if (!editable && msg.Action is not (GizmoBenchAction.Save or GizmoBenchAction.Export))
                    return;
                GizmoDiskComponent? disk = null;
                if (msg.Action is GizmoBenchAction.Import or GizmoBenchAction.Export &&
                    (_benchHands.GetActiveItem(user) is not { } held || !TryComp(held, out disk) || disk.Kind != GizmoDiskKind.Empty))
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-bench-disk-hand"), ent, user);
                    return;
                }
                var layout = msg.Action == GizmoBenchAction.Import ? disk?.Schematic :
                    msg.Action == GizmoBenchAction.Load ? Schematics(ent, user, msg.Key) :
                    editable ? msg.Layout : b.Layout;
                if (layout == null || !LayoutPresent(layout) || layout.Parts.Count == 0)
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-schematic-empty"), ent, user);
                    return;
                }
                var error = GizmoNetlist.Validate(layout, b.Width, b.Height, b.Copper, b.MaxParts, _proto);
                if (error != GizmoLayoutError.None)
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-layout-error-" + error.ToString().ToLowerInvariant()), ent, user);
                    return;
                }
                if (msg.Action is GizmoBenchAction.Export or GizmoBenchAction.Save)
                {
                    if (_clock.CurTime < ent.Comp.NextSchematicWrite)
                        return;
                    ent.Comp.NextSchematicWrite = _clock.CurTime + TimeSpan.FromSeconds(0.5);
                    if (disk != null)
                    {
                        disk.Schematic = layout.Clone();
                        _popup.PopupEntity(Loc.GetString("gizmo-bench-exported"), ent, user);
                    }
                    else
                        Schematics(ent, user, msg.Key.Trim(), layout);
                    return;
                }
                b.Layout = layout.Clone();
                b.Joints.Clear();
                b.Stage = msg.Action is GizmoBenchAction.Load or GizmoBenchAction.Import ? GizmoBoardStage.Drawn : GizmoBoardStage.Soldering;
                break;

            case GizmoBenchAction.Edit when b.Stage == GizmoBoardStage.Soldering && b.Installed.Count == 0:
                b.Joints.Clear();
                b.Stage = GizmoBoardStage.Drawn;
                break;

            case GizmoBenchAction.Remove:
            case GizmoBenchAction.Repair:
                if (b.Stage is not (GizmoBoardStage.Soldered or GizmoBoardStage.Soldering))
                    return;
                if (_itemSlots.GetItemOrNull(ent, ent.Comp.IronSlot) == null)
                {
                    _popup.PopupEntity(Loc.GetString("gizmo-workbench-no-iron"), ent, user);
                    return;
                }
                if (b.Stage == GizmoBoardStage.Soldered)
                    b.Installed = b.Layout.Parts.Select(part => part.Name).ToHashSet();
                if (msg.Action == GizmoBenchAction.Remove)
                {
                    foreach (var part in b.Layout.Parts)
                    {
                        if (msg.Key.Length != 0 && msg.Key != part.Name || !b.Installed.Remove(part.Name))
                            continue;
                        b.Condition.Remove(part.Name);
                        var proto = _proto.Index<GizmoPartPrototype>(part.Part);
                        foreach (var pin in proto.Pins)
                        {
                            var key = GizmoNetlist.JointKey(part, pin);
                            b.Joints.Remove(key);
                            b.Joints.Remove(GizmoSolderPlan.Back(key));
                        }
                        SpawnAtPosition(proto.Item, Transform(ent).Coordinates);
                    }
                }
                b.Stage = b.Installed.Count == 0 ? GizmoBoardStage.Drawn : GizmoBoardStage.Soldering;
                if (b.Installed.Count == 0)
                    b.Joints.Clear();
                break;

            default:
                return;
        }
        ent.Comp.Plan = null;
        ent.Comp.Operator = null;
        Dirty(board);
        UpdateUi(ent);
    }

    private void Recycle(Bench ent, string id, EntityUid user)
    {
        if (!_container.TryGetContainer(ent, ent.Comp.PartsContainer, out var storage) ||
            !_proto.TryIndex<GizmoPartPrototype>(id, out var part) ||
            !_proto.TryIndex<LatheRecipePrototype>(part.Item.ToString(), out var recipe))
            return;

        foreach (var item in storage.ContainedEntities.ToArray())
        {
            if (!TryComp<GizmoPartComponent>(item, out var candidate) || candidate.Part != id)
                continue;
            Del(item);
            foreach (var (material, amount) in recipe.Materials)
            {
                var total = ent.Comp.Scrap.GetValueOrDefault(material) + amount * 7 / 10;
                _materials.SpawnMultipleFromMaterial(total, material.ToString(), Transform(ent).Coordinates, out var left);
                ent.Comp.Scrap[material] = left;
            }
            _popup.PopupEntity(Loc.GetString("gizmo-recycled", ("part", Loc.GetString(part.Name))), ent, user);
            UpdateUi(ent);
            return;
        }
    }
}
