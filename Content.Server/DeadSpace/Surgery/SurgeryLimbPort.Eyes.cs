// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Body.Organ;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;

namespace Content.Server.DeadSpace.Surgery;

public sealed partial class SurgeryLimbPort
{
    [Dependency] private MetaDataSystem _eyeMeta = default!;

    private DonorEye NativeEye(EntityUid patient)
    {
        return TryComp<HumanoidAppearanceComponent>(patient, out var look)
            ? new DonorEye(look.Species.Id, look.EyeColor, Name(patient))
            : new DonorEye("Human", Color.White, Name(patient));
    }

    private SurgeryEyesComponent History(EntityUid patient, LimbBodyComponent limbs)
    {
        if (!TryComp<SurgeryEyesComponent>(patient, out var eyes))
        {
            eyes = EnsureComp<SurgeryEyesComponent>(patient);
            eyes.Left = eyes.Right = NativeEye(patient);
        }

        eyes.Present = SurgeryEyesComponent.Remaining(limbs, eyes);
        Dirty(patient, eyes);
        return eyes;
    }

    private void DescribeEyes(EntityUid item, SurgeryEye side, DonorEye left, DonorEye right)
    {
        var data = EnsureComp<SurgeryEyesComponent>(item);
        data.Present = side;
        data.Left = left;
        data.Right = right;
        Dirty(item, data);

        string DescriptionOf(DonorEye eye)
        {
            var species = _prototype.TryIndex<SpeciesPrototype>(eye.Species, out var proto)
                ? Loc.GetString(proto.Name)
                : eye.Species;
            return Loc.GetString("ds-eye-origin", ("species", species), ("donor", eye.Donor), ("color", eye.Color.ToHex()));
        }

        _eyeMeta.SetEntityName(item, Loc.GetString(side switch
        {
            SurgeryEye.Left => "ds-eye-left",
            SurgeryEye.Right => "ds-eye-right",
            _ => "ds-eye-both",
        }));
        _eyeMeta.SetEntityDescription(item, side switch
        {
            SurgeryEye.Left => DescriptionOf(left),
            SurgeryEye.Right => DescriptionOf(right),
            _ => Loc.GetString("ds-eye-pair", ("left", DescriptionOf(left)), ("right", DescriptionOf(right))),
        });
    }

    private bool TakeEyes(EntityUid patient, EntityUid item, SurgeryEye side, in SurgeryResult result, EntityUid? user)
    {
        if (!TryComp<LimbBodyComponent>(patient, out var limbs) || MetaData(item).EntityPrototype is not { } proto)
            return false;

        var eyes = History(patient, limbs);
        if ((eyes.Present & side) != side)
            return false;

        var remaining = eyes.Present & ~side;
        if (remaining == SurgeryEye.None)
        {
            EnsureComp<SurgeryKeepOrganComponent>(item);
            var removed = _body.RemoveOrgan(item);
            RemComp<SurgeryKeepOrganComponent>(item);
            if (!removed)
                return false;
        }
        else
        {
            var original = item;
            item = SpawnAtPosition(proto.ID, Transform(patient).Coordinates);
            _graft.CopyOrigin(original, item);
            _graft.Mark(item, patient);
            _fresh.MakeFresh(item);
        }

        Stamp(item, patient, LimbOrgan.Eyes, result);
        DescribeEyes(item, side, eyes.Left, eyes.Right);
        _transform.SetCoordinates(item, Transform(patient).Coordinates.Offset(new Vector2(0.45f, 0.15f)));
        eyes.Present = remaining;
        Dirty(patient, eyes);
        _limbs.ApplyOrganEdit(patient, LimbOrgan.Eyes, new LimbOrganEdit
        {
            SetMissing = true,
            Missing = remaining == SurgeryEye.None,
            EyesGone = side == SurgeryEye.Both ? 2 : 1,
        });
        if (user is { } surgeon)
            _adminLog.Add(LogType.Surgery, LogImpact.High, $"{ToPrettyString(surgeon):user} extracted {side} eye(s) from {ToPrettyString(patient):target}");
        _organs.Refresh(patient);
        return true;
    }

    private bool PlaceEyes(EntityUid patient, EntityUid part, string slot, EntityUid item, SurgeryEye side, EntityUid? user, out bool consumed)
    {
        consumed = false;
        if (!TryComp<LimbBodyComponent>(patient, out var limbs) || MetaData(item).EntityPrototype is not { } proto)
            return false;

        var eyes = History(patient, limbs);
        var source = CompOrNull<SurgeryEyesComponent>(item);
        var available = source?.Present ?? SurgeryEye.Both;
        if (side == SurgeryEye.Both && eyes.Present != SurgeryEye.None)
            side &= ~eyes.Present;
        if (side == SurgeryEye.None || (side & eyes.Present) != 0 || (available & side) != side)
            return false;

        var left = source?.Left ?? new DonorEye(proto.ID.Replace("Organ", "").Replace("Eyes", ""), Color.Gray, Loc.GetString("ds-eye-unknown"));
        var right = source?.Right ?? left;
        var leftover = available & ~side;
        var insert = !TryOrgan(patient, LimbOrgan.Eyes, out var installed);
        var decay = _fresh.Spoil(item);
        var finding = CompOrNull<OrganFindingComponent>(item);
        if (insert && !_body.InsertOrgan(part, item, slot))
            return false;

        if (insert)
            installed = item;
        if ((side & SurgeryEye.Left) != 0)
            eyes.Left = left;
        if ((side & SurgeryEye.Right) != 0)
            eyes.Right = right;

        eyes.Present |= side;
        Dirty(patient, eyes);
        _graft.Grafted(patient, item, LimbOrganHomes.Home(LimbOrgan.Eyes), LimbOrgan.Eyes.ToString(), null);
        if (leftover != SurgeryEye.None)
        {
            var spare = insert ? SpawnAtPosition(proto.ID, Transform(patient).Coordinates) : item;
            if (insert)
            {
                _graft.CopyOrigin(item, spare);
                _fresh.MakeFresh(spare, decay);
            }
            DescribeEyes(spare, leftover, left, right);
            if (insert && finding != null)
            {
                var copy = EnsureComp<OrganFindingComponent>(spare);
                copy.Damage = finding.Damage;
                copy.Ruptured = finding.Ruptured;
                copy.Organ = finding.Organ;
                copy.Donor = finding.Donor;
            }
        }

        DescribeEyes(installed, eyes.Present, eyes.Left, eyes.Right);
        _limbs.ApplyOrganEdit(patient, LimbOrgan.Eyes, new LimbOrganEdit
        {
            SetMissing = true,
            EyesGone = side == SurgeryEye.Both ? -2 : -1,
            SetDamage = true,
            Damage = MathF.Max(finding?.Damage ?? 0f, decay * LimbOrganRules.Rupture),
            SetRuptured = true,
            Ruptured = finding?.Ruptured == true || decay >= 1f,
        });
        if (!insert && leftover == SurgeryEye.None)
        {
            Del(item);
            consumed = true;
        }

        if (user is { } surgeon)
            _adminLog.Add(LogType.Surgery, LogImpact.Medium, $"{ToPrettyString(surgeon):user} inserted {side} eye(s) into {ToPrettyString(patient):target}");
        _organs.Refresh(patient);
        return true;
    }
}
