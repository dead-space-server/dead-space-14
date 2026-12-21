// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.Paper;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticReceiptComponent : Component;

public sealed record GeneticRequest(string Summary, EntityUid Paper, int Stage);

public sealed partial class GeneticsSystem
{
    private bool TryFileRequest(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<PaperComponent>(args.Used, out var paper) ||
            HasComp<GeneticReceiptComponent>(args.Used) || !CanOperate(lab, GeneticsUiKey.Laboratory, args.User))
            return false;

        var text = paper.Content.Trim().Split('\n', 2)[0].Trim();
        if (!text.StartsWith("ГЕН ", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("GEN ", StringComparison.OrdinalIgnoreCase))
            return false;

        args.Handled = true;
        var result = FileRequest(lab, args.Used, args.User, text[4..]);
        _popup.PopupEntity(Loc.GetString(result), lab, args.User);
        return true;
    }

    internal string FileRequest(Entity<GeneticsWorkbenchComponent> lab, EntityUid paper, EntityUid user, string text)
    {
        var bank = Archive(lab);
        var fields = text.Split('|', StringSplitOptions.TrimEntries);
        if (bank.Requests.Count >= 12 || !HasComp<PaperComponent>(paper) || HasComp<GeneticReceiptComponent>(paper) ||
            fields.Length != 3 || fields.Any(part => part.Length is < 2 or > 36 ||
                part.Any(ch => !char.IsLetterOrDigit(ch) && ch is not (' ' or '.' or '-' or ','))))
            return "genetics-request-invalid";

        var number = ++bank.RequestNumber;
        var entry = new GeneticRequest(string.Join(" · ", fields), paper, 0);
        bank.Requests.Add(number, entry);
        EnsureComp<GeneticReceiptComponent>(paper);
        MarkRequest(number, entry);
        _logs.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user)} registered genetics request {number} at {ToPrettyString(lab.Owner)}");
        RefreshOtherLabs(lab);
        Refresh(lab);
        return "genetics-request-filed";
    }

    private void MarkRequest(int number, GeneticRequest request)
    {
        if (!TerminatingOrDeleted(request.Paper))
            _meta.SetEntityName(request.Paper, Loc.GetString("genetics-request-label", ("number", number),
                ("stage", Loc.GetString($"genetics-request-stage-{request.Stage}"))));
    }

    internal string ChangeRequest(Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage args)
    {
        var requests = Archive(lab).Requests;
        if (!requests.TryGetValue(args.Dose, out var entry) || args.Segment != entry.Stage)
            return "genetics-record-unavailable";

        var stage = args.Action == GeneticsAction.CancelRequest ? 5 : entry.Stage + 1;
        var updated = entry with { Stage = stage };
        MarkRequest(args.Dose, updated);
        if (stage >= 4)
            requests.Remove(args.Dose);
        else
            requests[args.Dose] = updated;

        _logs.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor)} advanced genetics request {args.Dose} to {stage} at {ToPrettyString(lab.Owner)}");
        RefreshOtherLabs(lab);
        return "genetics-request-changed";
    }
}
