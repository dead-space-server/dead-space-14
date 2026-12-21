// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryClientSystem
{
    private readonly Dictionary<RSI.State, UIBox2?> _partBounds = new();

    private LimbZone VisualZone(LimbZone zone, string part, string? operation)
    {
        if (operation is "PutEye" or "TakeEye" or "OpenEyes")
            return LimbZone.Eyes;
        if (operation == "MendJaw")
            return LimbZone.Mouth;
        if (part.Length > 0 && _proto.TryIndex<SurgeryPartPrototype>(part, out var prototype))
        {
            if (prototype.Anatomy == "Eyes" || prototype.Organ == "Eyes")
                return LimbZone.Eyes;
            if (prototype.Anatomy == "Mouth" || part is "Teeth" or "Tongue")
                return LimbZone.Mouth;
        }
        return zone;
    }

    internal static bool MissingRegion(LimbBodyComponent body, LimbZone zone)
    {
        if (Missing(body, zone))
            return true;
        return zone switch
        {
            LimbZone.Mouth or LimbZone.Eyes => Missing(body, LimbZone.Head),
            LimbZone.HandLeft => Missing(body, LimbZone.ArmLeft),
            LimbZone.HandRight => Missing(body, LimbZone.ArmRight),
            LimbZone.FootLeft => Missing(body, LimbZone.LegLeft),
            LimbZone.FootRight => Missing(body, LimbZone.LegRight),
            _ => false,
        };
    }

    private UIBox2 FieldBounds(EntityUid patient, LimbZone zone, SurgeryMarkPrototype mark, string partId)
    {
        if (zone == LimbZone.Eyes && LayerBounds(patient, HumanoidVisualLayers.Eyes) is { } eyes)
            return SurgeryField.EyeArea(eyes, partId);

        var key = zone switch
        {
            LimbZone.Head or LimbZone.Mouth or LimbZone.Eyes => HumanoidVisualLayers.Head,
            LimbZone.ArmLeft => HumanoidVisualLayers.LArm,
            LimbZone.ArmRight => HumanoidVisualLayers.RArm,
            LimbZone.HandLeft => HumanoidVisualLayers.LHand,
            LimbZone.HandRight => HumanoidVisualLayers.RHand,
            LimbZone.LegLeft => HumanoidVisualLayers.LLeg,
            LimbZone.LegRight => HumanoidVisualLayers.RLeg,
            LimbZone.FootLeft => HumanoidVisualLayers.LFoot,
            LimbZone.FootRight => HumanoidVisualLayers.RFoot,
            _ => HumanoidVisualLayers.Chest,
        };

        if (LayerBounds(patient, key) is not { } part)
        {
            var size = new Vector2(mark.Hw, mark.Hh) * 0.6f;
            var center = new Vector2(mark.Ax + mark.Bx, mark.Ay + mark.By) / 2f;
            return UIBox2.FromDimensions(center - size / 2f, size);
        }

        if (zone is LimbZone.HandRight or LimbZone.ArmRight or LimbZone.LegRight or LimbZone.FootRight
            && part.Center.X > BodyTexels / 2f)
            part = UIBox2.FromDimensions(new Vector2(BodyTexels - 1f - part.Right, part.Top), part.Size);

        var area = SurgeryField.Fit(zone, part, MachineBody(patient));
        return zone == LimbZone.Eyes ? SurgeryField.EyeArea(area, partId) : area;
    }

    private void FitWound(EntityUid patient, SpriteComponent sprite, string key, LimbZone zone, string part, bool back)
    {
        var scale = new Vector2(BodyTexels / RsiSize(Rsi).X);
        var offset = Vector2.Zero;
        if (MarkOf(zone, back, out var mark) && _sprites.TryGetLayer((patient, sprite), key, out var layer, false)
            && layer.ActualState is { } state)
        {
            if (!_partBounds.TryGetValue(state, out var bounds))
                _partBounds[state] = bounds = ReadBounds(state);
            if (bounds is { Width: > 0, Height: > 0 } source)
            {
                var area = FieldBounds(patient, zone, mark, part);
                scale = area.Size / source.Size;
                var center = area.Center - new Vector2(BodyTexels / 2f);
                if (back)
                    center.X = -center.X - 1f;
                offset = (center - source.Center * scale) * new Vector2(1f, -1f) / BodyTexels;
            }
        }
        _sprites.LayerSetScale((patient, sprite), key, scale);
        _sprites.LayerSetOffset((patient, sprite), key, offset);
    }

    private UIBox2? LayerBounds(EntityUid patient, HumanoidVisualLayers key)
    {
        if (!TryComp<SpriteComponent>(patient, out var sprite)
            || !_sprites.TryGetLayer((patient, sprite), key, out var layer, false)
            || layer.ActualState is not { } state)
            return null;

        if (!_partBounds.TryGetValue(state, out var bounds))
            _partBounds[state] = bounds = ReadBounds(state);

        if (bounds is not { } pixels)
            return null;

        var offset = new Vector2(layer.Offset.X, -layer.Offset.Y) * BodyTexels + new Vector2(BodyTexels / 2f);
        var a = pixels.TopLeft * layer.Scale + offset;
        var b = pixels.BottomRight * layer.Scale + offset;
        return new UIBox2(Vector2.Min(a, b), Vector2.Max(a, b));
    }

    private SurgeryArt? ReadArt(RSI.State state)
    {
        var path = state.RSI.Path.ToString();
        if (!path.StartsWith("/Textures/", StringComparison.Ordinal))
            path = TexturePath(path.TrimStart('/'));

        if (!_cache.TryContentFileRead($"{path}/{state.StateId.Name}.png", out var stream))
            return null;

        using var source = stream;
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return SurgeryPng.Decode(buffer.ToArray(), state.RSI.Size.X, state.RSI.Size.Y);
    }

    private UIBox2? ReadBounds(RSI.State state)
    {
        if (ReadArt(state) is not { } frame)
            return null;

        var min = new Vector2(frame.Width, frame.Height);
        var max = Vector2.Zero;
        for (var y = 0; y < frame.Height; y++)
        for (var x = 0; x < frame.Width; x++)
        {
            if (frame.Pixels[y * frame.Width + x].A <= 48)
                continue;

            min = Vector2.Min(min, new Vector2(x, y));
            max = Vector2.Max(max, new Vector2(x + 1, y + 1));
        }

        var origin = new Vector2(frame.Width, frame.Height) / 2f;
        return max == Vector2.Zero ? null : new UIBox2(min - origin, max - origin);
    }
}
