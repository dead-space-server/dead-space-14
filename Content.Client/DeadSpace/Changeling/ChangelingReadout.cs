// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.AbilityPreview;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Nutrition.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Changeling;

internal static class ChangelingReadout
{
    internal static bool IsSkill(string? id) => id != null &&
        (id.StartsWith("ActionChangeling", StringComparison.Ordinal) || id == "ActionRetractableItemArmBlade");

    public static bool AppendCost(EntityPrototype prototype, IComponentFactory factory, List<string> parts)
    {
        var id = prototype.ID;
        if (prototype.TryComp<ActionRequireSatiationComponent>(out var chemical, factory))
        {
            var amount = chemical.Amount;
            parts.Add(Loc.GetString("changeling-mass", ("amount", amount.ToString())));
        }
        var cost = ChangelingSkills.UltimateCost(id);
        if (cost > 0 || id == "ActionChangelingSealWounds")
            parts.Add(Loc.GetString("changeling-mass", ("amount", cost == 0 ? 7 : cost)));
        if (id == "ActionChangelingBeam")
            parts.Add(Loc.GetString("changeling-beam-charge", ("minutes", ChangelingSkills.BeamRecovery.TotalMinutes), ("seconds", ChangelingSkills.Recovery.TotalSeconds)));
        else if (cost > 0)
            parts.Add(Loc.GetString("changeling-ult-delay", ("seconds", ChangelingSkills.Recovery.TotalSeconds)));
        return cost > 0 || id == "ActionChangelingBeam";
    }

    public static float Radius(string id) => id switch
    {
        "ActionChangelingSniff" => 14,
        "ActionChangelingShadowWatch" => 4,
        "ActionChangelingSpit" => 0.8f,
        "ActionChangelingScreech" => 6,
        "ActionChangelingStomp" => 4,
        "ActionChangelingShadowRealm" => SharedChangelingShadowSystem.RealmRadius,
        "ActionChangelingHonkExit" => 2.6f,
        "ActionChangelingConfettiBurst" => 1.2f,
        _ => 0,
    };
}

internal sealed class ChangelingClock : PanelContainer, IAbilitySlot
{
    private readonly IGameTiming _timing = IoCManager.Resolve<IGameTiming>();
    private readonly Label _label = new() { MouseFilter = MouseFilterMode.Ignore };
    private readonly bool _compact;
    private readonly TimeSpan _ends;
    private readonly string? _caption;
    private readonly Color? _ink;
    private int _seconds = -1;
    public ActionComponent? Action { get; set; }
    public EntityUid? Skill { get; init; }

    internal ChangelingClock(TimeSpan ends, bool compact = false, string? caption = null, Color? ink = null)
    {
        _compact = compact;
        _ends = ends;
        _caption = caption;
        _ink = ink;
        if (caption != null)
            Margin = new Thickness(-18, 0, -18, -5);
        MouseFilter = MouseFilterMode.Ignore;
        VerticalAlignment = VAlignment.Bottom;
        HorizontalAlignment = HAlignment.Center;
        PanelOverride = new StyleBoxFlat(Color.FromHex("#10151DF2"));
        _label.Margin = new Thickness(4, 0);
        AddChild(_label);
        Refresh();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        Refresh();
    }

    private void Refresh()
    {
        var end = Action?.Cooldown?.End ?? _ends;
        var seconds = Math.Max(0, (int) Math.Ceiling((end - _timing.CurTime).TotalSeconds));
        if (seconds == _seconds)
            return;

        _seconds = seconds;
        if (seconds == 0 && _caption != null)
        {
            PanelOverride = new StyleBoxFlat(Color.Transparent);
            _label.Text = _caption;
            _label.FontColorOverride = _ink;
            return;
        }
        if (_caption != null)
            PanelOverride = new StyleBoxFlat(Color.FromHex("#10151DF2"));
        _label.Visible = !_compact || seconds > 0;
        _label.FontColorOverride = seconds > 0 ? Color.FromHex("#FFD5A0") : Color.FromHex("#8CDEC3");
        var time = $"{seconds / 60}:{seconds % 60:00}";
        _label.Text = _compact ? time : seconds == 0 ? Loc.GetString("changeling-ultimate-ready")
            : Loc.GetString("changeling-ultimate-clock", ("time", time));
    }
}
