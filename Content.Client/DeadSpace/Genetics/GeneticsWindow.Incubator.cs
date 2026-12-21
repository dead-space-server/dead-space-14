// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Body.Part;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.DeadSpace.Surgery;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    [Dependency] private IComponentFactory _catalogueComponents = default!;
    [Dependency] private IGameTiming _growthTiming = default!;

    private bool _showVoices;
    private bool _hadVoices;
    private string? _catalogue;
    private OrganPrinterEntry? _selection;
    private OrganPrinterEntry? _tail;

    private enum Section
    {
        Head,
        Torso,
        Groin,
        Arms,
        Legs,
        Tail,
    }

    private readonly Dictionary<Section, Label> _headings = [];
    private readonly List<(GenomeDeckButton Button, OrganPrinterEntry Entry, LimbZone Zone)> _choices = [];

    private void InitializeIncubator()
    {
        TissueMap.Picked += SelectRegion;
        TissueSearch.OnTextChanged += _ => FilterTissues(true);
        TissueSearch.OnTextEntered += _ =>
        {
            var results = _choices.Where(c => c.Button.Visible).Take(2).ToArray();
            if (results.Length == 1)
                SelectTissue(results[0].Entry.Product.Id);
        };
        ClearSearch.OnPressed += _ => TissueSearch.SetText(string.Empty, true);
        TissueMap.TailPicked += PickTail;
        SelectTail.OnPressed += _ => PickTail();
        void PickTail()
        {
            if (_tail == null)
                return;
            TissueSearch.Text = string.Empty;
            SelectTissue(_tail.Product.Id);
            Reveal(Section.Tail);
        }

        TissueMap.Preview += zone =>
        {
            MapCaption.Text = TissueMap.HoveringTail ? Loc.GetString("genetics-map-tail") :
                zone == null ? Loc.GetString("genetics-map-hint") : RegionName(zone.Value);
            HighlightSide(zone ?? TissueMap.Region);
        };
        IncubatorSupply.FontOverride = GeneticsTerminalTheme.PixelFont(22);
        TissueSpecies.OnItemSelected += args => SelectSpecies((OrganSpeciesGroup) args.Id);
        BrowseTissues.OnPressed += _ => ShowIncubatorMode(false);
        BrowseVoices.OnPressed += _ => ShowIncubatorMode(true);
        EjectBiomass.OnPressed += _ => Send(GeneticsAction.EjectBiomass);
        GrowTissue.OnPressed += _ =>
        {
            if (_selection is { } entry)
                Send(GeneticsAction.GrowTissue, tissue: new GeneticsTissue(entry.Product.Id, entry.Group));
        };
    }

    private void ShowIncubatorMode(bool voices)
    {
        if (_state == null)
            return;
        _showVoices = voices && _state.Voices != null;
        DrawCatalogue(_state);
    }

    private OrganPrinterComponent? Catalogue()
    {
        if (_catalogue == null || !_prototypes.TryIndex<EntityPrototype>(_catalogue, out var prototype) ||
            !prototype.TryComp<OrganPrinterComponent>(out var machine, _catalogueComponents))
            return null;
        return machine;
    }

    private void DrawCatalogue(GeneticsState state)
    {
        SplicerColumn.Visible = Views.CurrentTab != IncubatorTab;
        if (_covert || state.Incubator is not { } device)
        {
            ResetGrowth();
            if (_catalogue != null)
            {
                _catalogue = null;
                TissueSpecies.Clear();
                RebuildCatalogue();
            }
            return;
        }

        if (Views.CurrentTab != IncubatorTab)
            return;

        IncubatorModes.Visible = state.Voices != null;
        BrowseVoices.Text = Loc.GetString("genetics-restoration", ("count", state.Voices?.Numbers.Length ?? 0));
        BrowseTissues.Pressed = RegionPanel.Visible = !_showVoices;
        OrderCard.VerticalExpand = _showVoices;
        BrowseVoices.Pressed = _showVoices;
        var printingBrain = state.Voices is { Printing: true };
        if (device.Busy && device.Product != null && (!_showVoices || printingBrain) &&
            _prototypes.TryIndex<EntityPrototype>(device.Product, out var item))
        {
            GrowthPanel.Visible = true;
            GrowingItem.SetProduct(item, _prototypes, _catalogueComponents);
            GrowthTitle.Text = TissueName(item);
            GrowthTitle.ToolTip = GrowthTitle.Text;
            UpdateGrowth(device);
        }
        else
            ResetGrowth();

        CataloguePanel.Visible = !_showVoices && !GrowthPanel.Visible;
        ConsciousnessPanel.Visible = _showVoices && !GrowthPanel.Visible;
        if (_catalogue != device.Catalogue)
        {
            _catalogue = device.Catalogue;
            TissueSpecies.Clear();
            if (Catalogue() is { } machine)
            {
                foreach (var group in machine.Entries.Select(e => e.Group).Distinct().Order())
                    TissueSpecies.AddItem(Loc.GetString($"organ-printer-group-{group.ToString().ToLowerInvariant()}"), (int) group);
                if (TissueSpecies.ItemCount > 0)
                    TissueSpecies.SelectId(TissueSpecies.GetItemId(0));
            }
            RebuildCatalogue();
        }
        UpdateTissueOrder();
    }

    private void ResetGrowth()
    {
        GrowthPanel.Visible = false;
        GrowTissue.Progress = GrowVoiceBrain.Progress = null;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (Views.CurrentTab == IncubatorTab && GrowthPanel.Visible && _state?.Incubator is { Busy: true } device)
            UpdateGrowth(device);
    }

    private void UpdateGrowth(GeneticsIncubatorInfo device)
    {
        var progress = device.ProgressAt(_growthTiming.CurTime);
        var percent = (int) (progress * 100);
        if (percent != (int) (GrowingItem.Progress * 100) || GrowthPercent.Text == null)
            GrowthPercent.Text = $"{percent} %";
        GrowingItem.Progress = progress;
        GrowTissue.Progress = progress;
        GrowVoiceBrain.Progress = _state?.Voices is { Printing: true } ? progress : null;
    }

    internal void SelectSpecies(OrganSpeciesGroup group)
    {
        TissueSpecies.SelectId((int) group);
        RebuildCatalogue();
    }

    private void RebuildCatalogue()
    {
        _selection = null;
        _tail = null;
        SelectTail.Visible = false;
        TissueSearch.Text = string.Empty;
        _choices.Clear();
        _headings.Clear();
        RegionChoices.RemoveAllChildren();
        LimbChoices.RemoveAllChildren();
        if (Catalogue() is not { } machine || TissueSpecies.ItemCount == 0)
            return;

        var group = (OrganSpeciesGroup) TissueSpecies.SelectedId;
        SurgeryAppendageComponent? tail = null;
        var sideView = false;
        MapCaption.Text = Loc.GetString("genetics-map-hint");
        foreach (var entry in machine.Entries)
        {
            if (entry.Group != group || !_prototypes.TryIndex(entry.Product, out var prototype))
                continue;

            var zone = ZoneFor(prototype);
            if (prototype.TryComp<SurgeryAppendageComponent>(out var appendage, _catalogueComponents) &&
                appendage.Appendage == "Tail")
            {
                _tail = entry;
                tail = appendage;
                sideView = prototype.TryComp<SpriteComponent>(out var sprite, _catalogueComponents) && sprite.EnableDirectionOverride;
                zone = LimbZone.Groin;
            }
            var button = new GenomeDeckButton(GenomeConsoleSkin.MonitorBlue)
            {
                Name = entry.Product.Id,
                ToggleMode = true,
                TissueRow = true,
                Text = PrintLabel(prototype),
                ClipText = true,
                HorizontalExpand = true,
                SetHeight = 35,
                ToolTip = TissueName(prototype) + "\n" + prototype.Description,
            };
            button.Label.Margin = new Thickness(7, 0, 25, 0);
            button.Label.RemoveStyleClass(ContainerButton.StyleClassButton);
            button.Label.Align = Label.AlignMode.Left;
            button.AddChild(Price(entry.Cost));
            button.OnPressed += _ => SelectTissue(entry.Product.Id);
            _choices.Add((button, entry, zone));
        }

        foreach (var groupRows in _choices.GroupBy(c => SectionFor(c.Zone, c.Entry)).OrderBy(g => g.Key))
        {
            var section = groupRows.Key;
            var column = section is Section.Arms or Section.Legs ? LimbChoices : RegionChoices;
            var heading = new Label
            {
                Text = Loc.GetString($"genetics-map-{section.ToString().ToLowerInvariant()}"),
                VerticalAlignment = Control.VAlignment.Center,
                Margin = new Thickness(5, 3, 0, 1),
                MinHeight = 21,
            };
            _headings.Add(section, heading);
            column.AddChild(heading);
            foreach (var row in groupRows)
                column.AddChild(row.Button);
        }

        SelectTail.Visible = _tail != null && sideView;
        if (machine.GroupSpecies.TryGetValue(group, out var species))
            TissueMap.SetSpecies(_prototypes, species, tail, sideView);
        TissueScroll.SetScrollValue(Vector2.Zero);
        ShowRegion(LimbZone.Torso);
    }

    private LimbZone ZoneFor(EntityPrototype prototype)
    {
        if (!prototype.TryComp<BodyPartComponent>(out var part, _catalogueComponents))
        {
            var id = prototype.ID;
            if (id.EndsWith("Kidneys", StringComparison.Ordinal))
                return LimbZone.Groin;
            return id.EndsWith("Eyes", StringComparison.Ordinal) || id.EndsWith("Ears", StringComparison.Ordinal) ||
                id.EndsWith("Tongue", StringComparison.Ordinal) ? LimbZone.Head : LimbZone.Torso;
        }

        var left = part.Symmetry == BodyPartSymmetry.Left;
        return part.PartType switch
        {
            BodyPartType.Arm => left ? LimbZone.ArmLeft : LimbZone.ArmRight,
            BodyPartType.Hand => left ? LimbZone.HandLeft : LimbZone.HandRight,
            BodyPartType.Leg => left ? LimbZone.LegLeft : LimbZone.LegRight,
            BodyPartType.Foot => left ? LimbZone.FootLeft : LimbZone.FootRight,
            _ => LimbZone.Torso,
        };
    }

    private static LimbZone RegionGroup(LimbZone zone) => zone switch
    {
        LimbZone.HandLeft => LimbZone.ArmLeft,
        LimbZone.HandRight => LimbZone.ArmRight,
        LimbZone.FootLeft => LimbZone.LegLeft,
        LimbZone.FootRight => LimbZone.LegRight,
        _ => zone,
    };

    private static string RegionName(LimbZone zone) => Loc.GetString($"genetics-map-{zone.ToString().ToLowerInvariant()}");

    private static bool IsOrganRegion(LimbZone zone) => zone is LimbZone.Head or LimbZone.Torso or LimbZone.Groin;

    private Section SectionFor(LimbZone zone, OrganPrinterEntry? entry)
    {
        if (entry != null && entry == _tail)
            return Section.Tail;
        return RegionGroup(zone) switch
        {
            LimbZone.Head => Section.Head,
            LimbZone.Groin => Section.Groin,
            LimbZone.ArmLeft or LimbZone.ArmRight => Section.Arms,
            LimbZone.LegLeft or LimbZone.LegRight => Section.Legs,
            _ => Section.Torso,
        };
    }

    private void SelectRegion(LimbZone zone)
    {
        TissueSearch.Text = string.Empty;
        var section = SectionFor(zone, null);
        var matches = _choices.Where(c => c.Zone == zone && c.Entry != _tail).Take(2).ToArray();
        if (matches.Length == 1)
            _selection = matches[0].Entry;
        else if (zone != TissueMap.Region || _selection == _tail)
            _selection = null;
        ShowRegion(zone);
        Reveal(section);
    }

    private void Reveal(Section section)
    {
        if (!_headings.TryGetValue(section, out var heading))
            return;

        var scroll = TissueScroll.GetScrollValue();
        var last = _choices.Last(c => SectionFor(c.Zone, c.Entry) == section).Button;
        if (heading.Position.Y < scroll.Y)
            TissueScroll.SetScrollValue(new Vector2(0, heading.Position.Y));
        else if (last.Position.Y + last.Height > scroll.Y + TissueScroll.Height)
            TissueScroll.SetScrollValue(new Vector2(0, last.Position.Y + last.Height - TissueScroll.Height));
    }

    private void ShowRegion(LimbZone zone)
    {
        TissueMap.Region = zone;
        HighlightSide(zone);
        FilterTissues();
    }

    private static string SearchText(string value) => value.ToLowerInvariant().Replace('ё', 'е');

    private void FilterTissues(bool resetScroll = false)
    {
        var terms = SearchText(TissueSearch.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var (button, entry, zone) in _choices)
        {
            var heading = _headings[SectionFor(zone, entry)];
            var text = SearchText(IsOrganRegion(zone) ? button.Text + " " + heading.Text : button.Text ?? string.Empty);
            button.Visible = terms.All(word => text.Contains(word, StringComparison.Ordinal));
            if (!button.Visible && _selection == entry)
                _selection = null;
        }

        var current = SectionFor(TissueMap.Region, _selection);
        foreach (var (section, heading) in _headings)
        {
            heading.Visible = _choices.Any(c => c.Button.Visible && SectionFor(c.Zone, c.Entry) == section);
            heading.FontColorOverride = section == current && (terms.Length == 0 || _selection != null)
                ? Color.FromHex("#91E5CD") : Color.FromHex("#B7CAE0");
        }
        ClearSearch.Visible = TissueSearch.Text.Length > 0;
        RegionChoices.Visible = RegionChoices.Children.Any(c => c.Visible);
        LimbChoices.Visible = LimbChoices.Children.Any(c => c.Visible);
        TissueScroll.Visible = RegionChoices.Visible || LimbChoices.Visible;
        NoTissues.Visible = !TissueScroll.Visible;
        if (resetScroll)
            TissueScroll.SetScrollValue(Vector2.Zero);
        UpdateTissueOrder();
    }

    private void HighlightSide(LimbZone zone)
    {
        var side = RegionGroup(zone);
        var selected = Color.FromHex("#296760");
        PatientRight.Surface = side is LimbZone.ArmRight or LimbZone.LegRight ? selected : GenomeConsoleSkin.BlueSteelShadow;
        PatientLeft.Surface = side is LimbZone.ArmLeft or LimbZone.LegLeft ? selected : GenomeConsoleSkin.BlueSteelShadow;
    }

    private static Label Price(int amount) => new()
    {
        Text = amount.ToString(),
        FontColorOverride = GenomeSpliceControl.Amber,
        HorizontalAlignment = Control.HAlignment.Right,
        VerticalAlignment = Control.VAlignment.Center,
        Margin = new Thickness(0, 0, 5, 0),
        MouseFilter = Control.MouseFilterMode.Ignore,
    };

    private string PrintLabel(EntityPrototype prototype)
    {
        var zone = ZoneFor(prototype);
        return IsOrganRegion(zone) ? TissueName(prototype) : RegionName(zone);
    }

    private static string TissueName(EntityPrototype prototype) => string.IsNullOrEmpty(prototype.Name)
        ? prototype.ID : prototype.Name[..1].ToUpper() + prototype.Name[1..];

    internal void SelectTissue(string product)
    {
        var choice = _choices.FirstOrDefault(pair => pair.Entry.Product.Id == product);
        if (choice.Entry == null)
            return;
        _selection = choice.Entry;
        ShowRegion(choice.Zone);
    }

    private void UpdateTissueOrder()
    {
        if (_state?.Incubator is not { } device)
            return;

        foreach (var (button, entry, _) in _choices)
            button.Pressed = entry == _selection;

        TissueMap.TailSelected = SelectTail.Pressed = _selection != null && _selection == _tail;
        var aiming = _state.Pulse is { Aiming: true };
        var available = device.Online && !device.Busy && !aiming;
        var cost = device.Busy ? 0 : _showVoices ? GeneticsIncubatorInfo.BrainCost : _selection?.Cost ?? 0;
        var balance = device.Biomass - cost;
        var buffered = _state.Voices is { Address: < 0 };
        GrowTissue.Visible = !_showVoices;
        GrowVoiceBrain.Visible = _showVoices && buffered;
        BrainHelp.Visible = _showVoices;
        BrainFigures.Visible = _showVoices && !device.Busy;
        OrderFigures.Visible = cost > 0 && available;
        IncubatorStatus.Visible = !OrderFigures.Visible || device.Catalyst;
        IncubatorStatus.Text = Loc.GetString(!device.Online ? "genetics-machine-offline" :
            device.Busy ? "genetics-machine-busy" : aiming ? "genetics-stock-pulse" :
            device.Catalyst ? "genetics-catalyst-ready" : "genetics-machine-ready", ("seconds", device.Seconds));
        IncubatorStatus.ToolTip = !device.Online ? Loc.GetString("genetics-incubator-offline") : IncubatorStatus.Text;
        IncubatorStatus.FontColorOverride = !device.Online ? GenomeTraceControl.Red : GenomeConsoleSkin.MonitorBlue;
        IncubatorSupply.Text = device.Biomass.ToString();
        ReservedStock.Text = cost == 0 ? "-" : cost.ToString();
        StockForecastLabel.Text = Loc.GetString(balance < 0 ? "genetics-stock-deficit" : "genetics-stock-after");
        StockForecast.Text = cost == 0 ? "-" : Math.Abs(balance).ToString();
        StockForecast.FontColorOverride = balance < 0 ? GenomeTraceControl.Red : Color.FromHex("#91E5CD");
        StockForecastLabel.FontColorOverride = StockUnit.FontColorOverride = balance < 0 ?
            GenomeTraceControl.Red : GenomeConsoleSkin.MonitorBlue;
        EjectBiomass.Disabled = !available || device.Biomass <= 0;
        GrowTissue.Disabled = !available || _selection == null || device.Biomass < _selection.Cost;
        var title = device.Busy && device.Product != null && _prototypes.TryIndex<EntityPrototype>(device.Product, out var current)
            ? PrintLabel(current) : _showVoices ? Loc.GetString("genetics-brain-title") :
            _selection == null ? Loc.GetString("genetics-map-select") :
            IsOrganRegion(TissueMap.Region) ? TissueName(_prototypes.Index(_selection.Product)) :
            RegionName(TissueMap.Region);
        TissueHint.Text = title;
        TissueHint.ToolTip = title;
        double? duration = _showVoices ? GeneticsIncubatorInfo.BrainSeconds :
            _selection == null ? null : Catalogue()?.Duration(_selection.Product).TotalSeconds;
        if (device.Catalyst)
            duration *= OrganPrinterComponent.CatalystMultiplier;
        if (device.Busy)
            duration = device.Seconds;
        OrderTime.Text = duration.HasValue ? Loc.GetString("genetics-order-time", ("seconds", duration.Value)) : "-";

        GrowTissue.Text = device.Busy ? Loc.GetString("genetics-growing") :
            duration == null ? Loc.GetString("genetics-incubator-print-button") :
            Loc.GetString("genetics-order-start", ("seconds", duration.Value));
        GrowTissue.ToolTip = !device.Online ? Loc.GetString("genetics-incubator-offline") : title;
    }
}
