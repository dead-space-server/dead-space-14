// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Gizmo.Script;

[Serializable, NetSerializable]
public sealed record GizmoSetting(string Name, string Kind, string Value, string Default);

[Serializable, NetSerializable]
public sealed class GizmoConfigSheet(int ticket, GizmoSetting[] fields, string denied) : EntityEventArgs
{
    public readonly int Ticket = ticket;
    public readonly GizmoSetting[] Fields = fields;
    public readonly string Denied = denied;
}

[Serializable, NetSerializable]
public sealed class GizmoConfigSave(int ticket, string[] values, uint reset, string command) : EntityEventArgs
{
    public readonly int Ticket = ticket;
    public readonly string[] Values = values;
    public readonly uint Reset = reset;
    public readonly string Command = command;
}

[Serializable, NetSerializable]
public sealed class GizmoConfigResult(int ticket, string error) : EntityEventArgs
{
    public readonly int Ticket = ticket;
    public readonly string Error = error;
}

public sealed partial class GizmoInterpreter
{
    public GizmoSetting[] Settings()
    {
        static string Format(GizmoValue value) => value.IsText ? value.ToString() : value.Number.ToString("R", CultureInfo.InvariantCulture);
        return _program.Defaults.Where(pair => Config.Contains(pair.Key)).Select(pair =>
            new GizmoSetting(pair.Key, _program.Flags.Contains(pair.Key) ? "bool" : pair.Value.IsText ? "text" : "number",
                Format(Variables.GetValueOrDefault(pair.Key, pair.Value)), Format(pair.Value))).ToArray();
    }

    public string ApplySettings(GizmoSetting[] fields, string[] values, uint reset, Dictionary<string, string> saved)
    {
        if (fields.Length != values.Length || fields.Length != Config.Count || (reset >> fields.Length) != 0)
            return "invalid";
        var parsed = new GizmoValue[fields.Length];
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            var text = values[i];
            if (text == null || text.Length > 80 || !Config.Contains(field.Name))
                return "invalid";
            if ((reset & (1u << i)) != 0)
            {
                parsed[i] = _program.Defaults[field.Name];
                continue;
            }
            if (field.Kind == "number")
                text = text.Trim().Replace(',', '.');
            if (!TryConfig(_program, field.Name, text, out parsed[i]))
                return field.Name;
        }
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            Variables[field.Name] = parsed[i];
            if ((reset & (1u << i)) != 0 || parsed[i].Equals(_program.Defaults[field.Name]))
                saved.Remove(field.Name);
            else
                saved[field.Name] = field.Kind == "number" ? parsed[i].Number.ToString("R", CultureInfo.InvariantCulture) :
                    field.Kind == "bool" ? parsed[i].Truthy ? "1" : "0" : values[i];
        }
        return "";
    }
}
