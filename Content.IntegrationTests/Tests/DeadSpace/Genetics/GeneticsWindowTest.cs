// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Content.Client.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.OrganPrinter;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticsWindowTest
{
    private static GeneticsState State(int revision = 1, int patient = 1, int syringes = 3, int disks = 1,
        bool ready = true, GeneticsPulseFeedback? pulse = null, int dose = 5)
    {
        return new GeneticsState(revision, $"patient-{patient}", 0, 30, "genetics-ready", false, ready,
            GeneticLineage.None, GeneticLineage.None, [], 0, 0,
            records: [null, new GenomeRecordInfo("Donor", "Human", 2, GenomeLineage.None), null],
            barcode: patient.ToString(), specimen: new NetEntity(patient),
            segments: Enumerable.Repeat("02000000", 17).ToArray(), pulse: pulse,
            syringes: syringes, disks: disks, medication: new GeneticsMedication("", "", dose, true));
    }

    internal static void Click(Control control, Vector2? point = null)
    {
        Assert.That(control.Size.X, Is.Positive, control.Name);
        Assert.That(control.Size.Y, Is.Positive, control.Name);
        var center = point ?? control.Size / 2;
        var pointer = new ScreenCoordinates(control.GlobalPixelPosition + center * control.UIScale, default);
        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
        {
            var args = new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state, pointer, true, center, center * control.UIScale);
            var method = state == BoundKeyState.Down ? "KeyBindDown" : "KeyBindUp";
            typeof(Control).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(control, [args]);
        }
    }

    private static IEnumerable<GenomeDeckButton> Tissues(GeneticsWindow window) =>
        window.FindControl<BoxContainer>("RegionChoices").Children.OfType<GenomeDeckButton>()
            .Concat(window.FindControl<BoxContainer>("LimbChoices").Children.OfType<GenomeDeckButton>());

    private static void Pick(IncubatorDiagram map, int x, int y)
    {
        var zoom = System.MathF.Floor(System.MathF.Min(map.Height, map.Width) / 32);
        Click(map, map.Size / 2 + new Vector2(x - 16, y - 17) * zoom);
    }

    private static GenomeDeckButton Button(GeneticsWindow window, string row, int index) =>
        (GenomeDeckButton) window.FindControl<BoxContainer>(row).GetChild(index);

    private static void Layout(GeneticsWindow window, Control changed = null)
    {
        var size = new Vector2(980, 650);
        window.SetSize = size;
        for (Control current = changed ?? window.FindControl<TabContainer>("Views"); current != null; current = current.Parent)
        {
            current.InvalidateMeasure();
            current.InvalidateArrange();
        }
        window.Measure(size);
        window.Arrange(UIBox2.FromDimensions(Vector2.Zero, size));
    }

    [Test]
    public async Task IncubatorCatalogueWorksWithoutPatientAndClearsOnDisconnect()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            var tab = Button(window, "WorkspaceRail", 3);
            var grow = window.FindControl<GenomeDeckButton>("GrowTissue");
            var eject = window.FindControl<GenomeDeckButton>("EjectBiomass");
            var machine = new GeneticsIncubatorInfo(6, true, false, 0, "GeneticIncubator");
            void Show(int revision, GeneticsIncubatorInfo? device)
            {
                window.UpdateState(new GeneticsState(revision, null, 0, 0, "genetics-ready", false, false,
                    GeneticLineage.None, GeneticLineage.None, [], 0, 0, incubator: device));
                Layout(window, tab);
            }

            Show(1, machine);
            Click(tab);
            Layout(window);
            Assert.That(window.FindControl<OptionButton>("TissueSpecies").ItemCount, Is.EqualTo(12));
            var map = window.FindControl<IncubatorDiagram>("TissueMap");
            var splicer = window.FindControl<GenomeConsolePlate>("SplicerColumn");
            var forecast = window.FindControl<Label>("StockForecast");
            Assert.That(splicer.Visible, Is.False);
            Assert.That(window.FindControl<BoxContainer>("IncubatorModes").Visible, Is.False);
            var right = window.FindControl<GenomeConsolePlate>("PatientRight");
            var left = window.FindControl<GenomeConsolePlate>("PatientLeft");
            Assert.That(((Label) right.GetChild(0)).Text, Is.EqualTo("R"));
            Assert.That(((Label) left.GetChild(0)).Text, Is.EqualTo("L"));
            Assert.That(right.GlobalPosition.X, Is.LessThan(left.GlobalPosition.X));
            var neutral = left.Surface;
            var list = window.FindControl<BoxContainer>("RegionChoices");
            var choices = Tissues(window);
            var chest = list.Children.SkipWhile(c => c is not Label l || l.Text != Loc.GetString("genetics-map-torso"))
                .Skip(1).TakeWhile(c => c is GenomeDeckButton).Cast<GenomeDeckButton>().ToArray();
            Assert.That(chest, Has.Length.EqualTo(4));
            Assert.That(chest[1].Position.Y - chest[0].Position.Y - chest[0].Height, Is.InRange(0f, 4f));
            Assert.That(chest.Select(c => c.Name), Does.Not.Contain("OrganHumanKidneys"));
            Assert.That(choices.Where(c => c.Visible).All(c => c.Label.Width > 80), Is.True);
            Assert.That(grow.GlobalPosition.Y + grow.Height, Is.LessThanOrEqualTo(window.GlobalPosition.Y + window.Height));
            Assert.That(grow.Disabled, Is.True);
            Pick(map, 16, 20);
            Layout(window, list);
            Assert.That(choices.Single(c => c.Pressed).Name, Is.EqualTo("OrganHumanKidneys"));
            Assert.That(map.Region, Is.EqualTo(Content.Shared.DeadSpace.Body.Limbs.LimbZone.Groin));
            Pick(map, 16, 8);
            Layout(window, list);
            Assert.That(map.Region, Is.EqualTo(Content.Shared.DeadSpace.Body.Limbs.LimbZone.Head));
            Assert.That(grow.Disabled, Is.True);
            Pick(map, 16, 15);
            Layout(window, list);
            Click(choices.Single(c => c.Name == "OrganHumanHeart"));
            Assert.That(grow.Disabled, Is.False);
            Click(grow);
            Assert.That(commands.Single().Action, Is.EqualTo(GeneticsAction.GrowTissue));
            Assert.That(commands.Single().Tissue!.Value.Product, Is.EqualTo("OrganHumanHeart"));
            Assert.That(forecast.Text, Is.EqualTo("0"));
            var before = list.GlobalPosition;
            Show(2, machine with { Biomass = 5 });
            Assert.That(list.GlobalPosition, Is.EqualTo(before));
            Assert.That(forecast.Text, Is.EqualTo("1"));
            Assert.That(window.FindControl<Label>("StockForecastLabel").Text,
                Is.EqualTo(Loc.GetString("genetics-stock-deficit")));
            Assert.That(grow.Disabled, Is.True);
            Show(3, machine with { Busy = true });
            Assert.That(grow.Disabled && eject.Disabled, Is.True);
            Show(4, machine with { Online = false });
            Assert.That(eject.Disabled, Is.True);
            Show(5, machine with { Biomass = 8 });
            Pick(map, 9, 20);
            Assert.That(right.Surface, Is.Not.EqualTo(neutral));
            Assert.That(left.Surface, Is.EqualTo(neutral));
            Assert.That(choices.Single(c => c.Name == "RightHandHuman").Pressed, Is.True);
            Pick(map, 19, 30);
            Assert.That(right.Surface, Is.EqualTo(neutral));
            Assert.That(left.Surface, Is.Not.EqualTo(neutral));
            Assert.That(choices.Single(c => c.Name == "LeftFootHuman").Pressed, Is.True);
            Pick(map, 9, 15);
            Click(grow);
            Assert.That(commands.Last().Tissue!.Value.Product, Is.EqualTo("RightArmHuman"));
            Pick(map, 22, 15);
            Click(grow);
            Assert.That(commands.Last().Tissue!.Value.Product, Is.EqualTo("LeftArmHuman"));
            Click(eject);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.EjectBiomass));
            Show(6, null);
            Assert.That(splicer.Visible, Is.True);
            Assert.That(tab.Visible, Is.False);
            Assert.That(list.ChildCount, Is.Zero);
            Show(7, machine);
            Click(tab);
            Layout(window);
            Assert.That(grow.Disabled, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IncubatorShowsTheActualPrintAndResumesWithoutLosingProgress()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var idle = new GeneticsIncubatorInfo(40, true, false, 0, "GeneticIncubator");
            var revision = 0;
            void Update(GeneticsIncubatorInfo? machine)
            {
                window.UpdateState(new GeneticsState(++revision, null, 0, 0, "genetics-ready", false, false,
                    GeneticLineage.None, GeneticLineage.None, [], 0, 0, incubator: machine));
                Layout(window);
            }

            var map = window.FindControl<GenomeConsolePlate>("CataloguePanel");
            var live = window.FindControl<GenomeConsolePlate>("GrowthPanel");
            var preview = window.FindControl<IncubatorGrowth>("GrowingItem");
            var start = window.FindControl<GenomeDeckButton>("GrowTissue");
            Update(idle);
            window.FindControl<TabContainer>("Views").CurrentTab = 3;
            window.SelectTissue("OrganHumanHeart");
            Assert.That(map.Visible, Is.True);
            Assert.That(live.Visible, Is.False);
            var time = pair.Client.ResolveDependency<Robust.Shared.Timing.IGameTiming>().CurTime;
            var duration = System.TimeSpan.FromSeconds(4.5);
            var order = idle with { Busy = true, Product = "OrganHumanHeart", Seconds = 3,
                Duration = duration, EndsAt = time + duration / 2 };
            Assert.That(order.ProgressAt(time - duration), Is.Zero);
            Assert.That(order.ProgressAt(time + duration), Is.EqualTo(1f));
            Update(order);
            Assert.That(map.Visible, Is.False);
            Assert.That(live.Visible, Is.True);
            Assert.That(preview.Product, Is.EqualTo(order.Product));
            Assert.That(preview.HasSprite, Is.True);
            Assert.That(start.Disabled, Is.True);
            Assert.That(start.Progress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(preview.Progress, Is.EqualTo(start.Progress));
            window.SelectTissue("OrganHumanLiver");
            var paused = order with { Online = false, PausedRemaining = duration / 2 };
            Update(paused);
            Assert.That(paused.ProgressAt(time + duration * 4), Is.EqualTo(0.5f));
            Assert.That(preview.Product, Is.EqualTo("OrganHumanHeart"));
            Assert.That(start.Progress, Is.EqualTo(0.5f));
            Update(order with { EndsAt = time + duration / 4 });
            Assert.That(start.Progress, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(preview.Progress, Is.EqualTo(start.Progress));
            Update(idle);
            Assert.That(start.Progress, Is.Null);
            Assert.That(map.Visible, Is.True);
            Assert.That(live.Visible, Is.False);
            Update(order with { Product = "SurgeryAppendageTailVulp" });
            Assert.That(preview.HasSprite, Is.True);
            Update(null);
            Assert.That(start.Progress, Is.Null);
            Assert.That(live.Visible, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IncubatorSearchFindsOtherRegionsAndClearsHiddenOrders()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(new GeneticsState(1, null, 0, 0, "genetics-ready", false, false,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                incubator: new GeneticsIncubatorInfo(40, true, false, 0, "GeneticIncubator")));
            window.FindControl<TabContainer>("Views").CurrentTab = 3;
            var search = window.FindControl<LineEdit>("TissueSearch");
            var list = window.FindControl<BoxContainer>("RegionChoices");
            var choices = Tissues(window);
            var grow = window.FindControl<GenomeDeckButton>("GrowTissue");
            Layout(window, list);
            Click(choices.Single(c => c.Name == "OrganHumanHeart"));
            var kidneys = choices.Single(c => c.Name == "OrganHumanKidneys");
            search.SetText("  " + kidneys.Text!.ToUpperInvariant() + "  ", true);
            Layout(window, list);
            Assert.That(choices.Single(c => c.Visible), Is.SameAs(kidneys));
            Assert.That(grow.Disabled, Is.True);
            Click(kidneys);
            Assert.That(commands, Is.Empty);
            Click(grow);
            Assert.That(commands.Single().Tissue!.Value.Product, Is.EqualTo("OrganHumanKidneys"));
            search.SetText("xyz123", true);
            Layout(window, list);
            Assert.That(choices.Any(c => c.Visible), Is.False);
            Assert.That(grow.Disabled, Is.True);
            Click(window.FindControl<GenomeDeckButton>("ClearSearch"));
            Assert.That(choices.All(c => c.Visible), Is.True);
            Assert.That(grow.Disabled, Is.True);
            var hand = choices.Single(b => b.Name == "LeftHandHuman").Text!;
            search.SetText(hand.Split(' ')[^1], true);
            Assert.That(choices.Where(b => b.Visible).Select(b => b.Name),
                Is.EquivalentTo(new[] { "LeftHandHuman", "RightHandHuman" }));
            search.SetText(hand, true);
            Assert.That(choices.Single(b => b.Visible).Name, Is.EqualTo("LeftHandHuman"));
            search.SetText("xyz123", true);
            Pick(window.FindControl<IncubatorDiagram>("TissueMap"), 16, 8);
            Assert.That(search.Text, Is.Empty);
            Assert.That(choices.All(c => c.Visible), Is.True);
            search.SetText("xyz123", true);
            window.SelectSpecies(OrganSpeciesGroup.Canine);
            Assert.That(search.Text, Is.Empty);
            Assert.That(grow.Disabled, Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IncubatorOffersBothSidesForEachSpeciesAndClearsPreviousOrder()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(new GeneticsState(1, null, 0, 0, "genetics-ready", false, false,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                incubator: new GeneticsIncubatorInfo(40, true, false, 0, "GeneticIncubator", Catalyst: true)));
            window.FindControl<TabContainer>("Views").CurrentTab = 3;
            var prototypes = pair.Client.ResolveDependency<IPrototypeManager>();
            var components = pair.Client.ResolveDependency<IComponentFactory>();
            EntProtoId printerId = "GeneticIncubator";
            var printer = prototypes.Index(printerId);
            Assert.That(printer.TryComp<OrganPrinterComponent>(out var machine, components), Is.True);
            var species = window.FindControl<OptionButton>("TissueSpecies");
            var map = window.FindControl<IncubatorDiagram>("TissueMap");
            var grow = window.FindControl<GenomeDeckButton>("GrowTissue");
            var selected = (System.Action<OptionButton.ItemSelectedEventArgs>) typeof(OptionButton)
                .GetField(nameof(OptionButton.OnItemSelected), BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(species)!;
            for (var index = 0; index < species.ItemCount; index++)
            {
                var id = species.GetItemId(index);
                selected(new OptionButton.ItemSelectedEventArgs(id, species));
                Layout(window, map);
                Layout(window, window.FindControl<BoxContainer>("RegionChoices"));
                Layout(window, window.FindControl<BoxContainer>("LimbChoices"));
                Assert.That(grow.GlobalPosition.Y + grow.Height, Is.LessThanOrEqualTo(window.GlobalPosition.Y + window.Height));
                Assert.That(grow.Disabled, Is.True, $"Group {id}");
                var entries = machine!.Entries.Where(e => (int) e.Group == id).ToList();
                var choices = Tissues(window).ToArray();
                var preview = window.FindControl<IncubatorGrowth>("GrowingItem");
                foreach (var entry in entries)
                {
                    preview.SetProduct(prototypes.Index(entry.Product), prototypes, components);
                    Assert.That(preview.HasSprite, Is.True, entry.Product.Id);
                }
                Assert.That(choices, Has.Length.EqualTo(entries.Count));
                Assert.That(choices.All(c => c.Visible), Is.True);
                var tail = entries.SingleOrDefault(e => e.Product.Id.StartsWith("SurgeryAppendageTail", System.StringComparison.Ordinal));
                var shortcut = window.FindControl<GenomeDeckButton>("SelectTail");
                var group = (OrganSpeciesGroup) id;
                Assert.That(shortcut.Visible, Is.EqualTo(group is OrganSpeciesGroup.Felinid or OrganSpeciesGroup.Vox));
                if (tail != null)
                {
                    if (shortcut.Visible)
                        Click(shortcut);
                    else
                    {
                        var (tailX, tailY) = group switch
                        {
                            OrganSpeciesGroup.Canine => (24, 28),
                            OrganSpeciesGroup.Feline => (5, 24),
                            OrganSpeciesGroup.Reptilian or OrganSpeciesGroup.Kobolt => (6, 29),
                            OrganSpeciesGroup.Shark => (4, 27),
                            OrganSpeciesGroup.Demon => (7, 26),
                            OrganSpeciesGroup.Xenomorph => (28, 12),
                            _ => throw new System.InvalidOperationException(group.ToString()),
                        };
                        Pick(map, 2, 2);
                        Assert.That(map.TailSelected, Is.False);
                        Pick(map, tailX, tailY);
                    }
                    Assert.That(map.TailSelected, Is.True, group.ToString());
                    Assert.That(choices.Single(b => b.Pressed).Name, Is.EqualTo(tail.Product.Id));
                    Assert.That(grow.Disabled, Is.False);
                }
                foreach (var (x, y) in new[] { (9, 15), (22, 15), (12, 25), (19, 25) })
                {
                    Pick(map, x, y);
                    var selectedButton = choices.Single(b => b.Pressed);
                    Assert.That(selectedButton.Name, Does.StartWith(x > 16 ? "Left" : "Right"));
                    Assert.That(map.TailSelected, Is.False);
                }

                var products = new HashSet<string>();
                foreach (var button in choices)
                {
                    Assert.That(button.Label.Width, Is.GreaterThan(80), button.Name);
                    Click(button);
                    Assert.That(grow.Disabled, Is.False);
                    Click(grow);
                    var order = commands.Last().Tissue!.Value;
                    Assert.That((int) order.Group, Is.EqualTo(id));
                    Assert.That(order.Product, Is.EqualTo(button.Name));
                    Assert.That(products.Add(order.Product), Is.True, order.Product);
                    var entry = entries.Single(e => e.Product.Id == order.Product);
                    Assert.That(window.FindControl<Label>("StockForecast").Text, Is.EqualTo((40 - entry.Cost).ToString()));
                    Assert.That(grow.Text,
                        Is.EqualTo(Loc.GetString("genetics-order-start", ("seconds", machine.Duration(entry.Product).TotalSeconds * 0.75))));
                }
                Assert.That(products, Has.Count.EqualTo(entries.Count));
            }
            Assert.That(commands, Has.Count.EqualTo(machine!.Entries.Count));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LinkedIncubatorShowsAndRestoresOnlyTheSelectedVoice()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            var tabs = window.FindControl<TabContainer>("Views");
            var tab = Button(window, "WorkspaceRail", 3);
            var brain = window.FindControl<GenomeDeckButton>("GrowVoiceBrain");
            var separate = window.FindControl<GenomeDeckButton>("SeparateVoice");
            var machine = new GeneticsIncubatorInfo(40, true, false, 0, "GeneticIncubator");
            var free = new GeneticsVoiceInfo(11, [1, 3, 5], false);
            var stored = new GeneticsVoiceInfo(-1, [3], false);
            void Show(int revision, GeneticsVoiceInfo voices, GeneticsIncubatorInfo? incubator)
            {
                window.UpdateState(new GeneticsState(revision, "Test", 0, 30, "genetics-ready", false, true,
                    GeneticLineage.None, GeneticLineage.None, [], 0, 0, resonanceCharges: 1, voices: voices,
                    incubator: incubator));
                Layout(window, brain);
            }

            Show(1, free, null);
            Assert.That(tab.Visible, Is.False);
            Assert.That(window.FindControl<GenomeDeckButton>("ExtractVoice").Visible, Is.True);
            Show(2, free, machine);
            Layout(window, tab);
            Assert.That(tab.Visible, Is.True);
            Click(tab);
            Layout(window);
            Assert.That(tabs.CurrentTab, Is.EqualTo(3));
            var card = window.FindControl<GenomeConsolePlate>("OrderCard");
            Assert.That(card.GlobalPosition.X + card.Width, Is.LessThanOrEqualTo(window.GlobalPosition.X + window.Width));
            Click(Button(window, "VoiceButtons", 1));
            Click(window.FindControl<GenomeDeckButton>("BrowseTissues"));
            Show(3, free, machine);
            Assert.That(window.FindControl<GenomeConsolePlate>("CataloguePanel").Visible, Is.True);
            Assert.That(window.FindControl<GenomeConsolePlate>("ConsciousnessPanel").Visible, Is.False);
            Click(window.FindControl<GenomeDeckButton>("BrowseVoices"));
            Layout(window);
            Assert.That(window.FindControl<GenomeConsolePlate>("ConsciousnessPanel").Visible, Is.True);
            Assert.That(brain.Visible, Is.False);
            Assert.That(brain.Disabled, Is.True);
            Assert.That(Button(window, "VoiceButtons", 1).Pressed, Is.True);
            Click(separate);
            Assert.That(commands.Single().Dose, Is.EqualTo(3));
            Assert.That(commands.Single().Action, Is.EqualTo(GeneticsAction.ExtractVoice));
            Show(4, stored, machine with { Biomass = 29 });
            Assert.That(brain.Visible, Is.True);
            Assert.That(window.FindControl<Label>("StockForecast").Text, Is.EqualTo("1"));
            Assert.That(brain.Disabled, Is.True);
            Show(5, stored, machine with { Online = false });
            Assert.That(brain.Disabled, Is.True);
            Show(6, stored, machine);
            Assert.That(brain.Disabled, Is.False);
            Assert.That(brain.GlobalPosition.Y + brain.Height, Is.LessThanOrEqualTo(window.GlobalPosition.Y + window.Height));
            Click(brain);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.GrowVoiceBrain));
            Show(7, stored with { Printing = true }, machine with { Busy = true, Product = "OrganHumanBrain",
                Duration = System.TimeSpan.FromSeconds(27), PausedRemaining = System.TimeSpan.FromSeconds(9) });
            Assert.That(brain.Disabled, Is.True);
            Assert.That(brain.Progress, Is.EqualTo(2f / 3).Within(0.001f));
            Assert.That(window.FindControl<IncubatorGrowth>("GrowingItem").HasSprite, Is.True);
            Show(8, stored, null);
            Assert.That(tab.Visible, Is.False);
            Assert.That(tabs.CurrentTab, Is.Zero);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlantGenomeUsesTheSharedEditorAndDisablesMedicalActions()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(State());
            Layout(window);
            Click(Button(window, "WorkspaceRail", 1));
            window.UpdateState(Packet(2, 0));
            Layout(window);
            Assert.That(window.FindControl<TabContainer>("Views").CurrentTab, Is.Zero);
            Assert.That(window.FindControl<Control>("WorkspacePanel").Visible, Is.False);
            var library = window.FindControl<GenomeDeckButton>("SeedToggle");
            Assert.That(library.Visible, Is.True);
            Click(library);
            Layout(window);
            Assert.That(window.FindControl<Control>("SeedPanel").Visible, Is.True);
            Assert.That(window.FindControl<Control>("WorkspaceContents").Visible, Is.False);
            window.FindControl<LineEdit>("CropSearch").Text = "CO";
            Click(library);
            Layout(window);
            Assert.That(window.FindControl<Control>("WorkspaceContents").Visible, Is.True);
            Assert.That(window.FindControl<GenomeDeckButton>("ResonanceButton").Visible, Is.False);
            var splicer = window.FindControl<GenomeSpliceControl>("GenomeSplicer");
            Assert.That(splicer.SegmentCount, Is.EqualTo(10));
            Click(splicer);
            Layout(window);
            Click(Button(window, "SequenceDigits", 7));
            Click(Button(window, "SequenceCommands", 1));
            Assert.That(commands.Single().Action, Is.EqualTo(GeneticsAction.PulseSegment));
            Assert.That(commands.Single().Digit, Is.EqualTo(7));
            window.UpdateState(Packet(3, 5));
            Layout(window);
            Assert.That(Button(window, "SequenceCommands", 1).Disabled, Is.True);
            Assert.That(window.FindControl<GenomeDeckButton>("EjectButton").Disabled, Is.False);
            window.UpdateState(State(4));
            Assert.That(window.FindControl<GenomeDeckButton>("ResonanceButton").Visible, Is.True);
            Assert.That(window.FindControl<GenomeBeamControl>("BeamPreview").Segment, Is.EqualTo(-1));
        });
        await pair.CleanReturnAsync();

        static GeneticsState Packet(int revision, int line) => new(revision, null, 0, 0, "genetics-ready", false, true,
            GeneticLineage.None, GeneticLineage.None, [], 0, 0, segments: Enumerable.Repeat("00123456", 10).ToArray(),
            plant: new PlantGenomeInfo(new NetEntity(7), "Tomato", line, new int[10]), botanical: true);
    }

    [Test]
    public async Task PuzzleControlsAlignBothRowsAndTargetTheChosenPlantGene()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            var image = new GeneticSpecimen("Human", Content.Shared.Humanoid.Sex.Male,
                Color.FromHex("#DCB886"), Color.Blue, 1, true, false);
            var alignment = new FragmentAlignment(378, 1, 10);
            GeneticsState Lab(FragmentAlignment board) => new(5, null, 0, 0, "genetics-ready", false, false,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                forensics: new GeneticForensicsInfo(image, image, true, false, false, 0, alignment, board));
            window.UpdateState(Lab(alignment));
            Layout(window);
            Click(Button(window, "WorkspaceRail", 1));
            Layout(window);
            Click(window.FindControl<GenomeDeckButton>("EvidenceToggle"));
            var top = window.FindControl<GenomeDeckButton>("TopLeft");
            Layout(window, top);
            Click(window.FindControl<GenomeDeckButton>("EvidenceB"));
            Layout(window, top);
            Assert.That(window.FindControl<FragmentDisplay>("FragmentRows").Width, Is.GreaterThan(220));
            Click(top);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.AlignFragment));
            Assert.That(commands.Last().Dose, Is.EqualTo(2));
            Assert.That(commands.Last().Segment, Is.Zero);
            Assert.That(commands.Last().Reverse, Is.True);
            var half = alignment.Shift(0, true);
            window.UpdateState(Lab(half));
            Assert.That(top.Disabled, Is.False);
            Click(window.FindControl<GenomeDeckButton>("BottomRight"));
            Assert.That(commands.Last().Segment, Is.EqualTo(1));
            Assert.That(commands.Last().Reverse, Is.False);
            var aligned = half.Shift(1, false);
            window.UpdateState(Lab(aligned));
            Assert.That(window.FindControl<BoxContainer>("AlignmentPanel").Visible, Is.True);
            Assert.That(top.Disabled, Is.False);
            var check = window.FindControl<GenomeDeckButton>("CheckAlignment");
            Layout(window, check);
            Click(check);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.CheckAlignment));
            Assert.That(commands.Last().Dose, Is.EqualTo(2));
            window.UpdateState(Lab(alignment with { Failed = true }));
            Assert.That(check.Disabled, Is.True);
            Assert.That(top.Disabled, Is.False);
            window.UpdateState(Lab(aligned));
            Assert.That(check.Disabled, Is.False);
            var known = new int[10];
            GeneticsState Seed(PlantProbe? probe) => new(6, null, 0, 0, "genetics-ready", false, false,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0, segments: Enumerable.Repeat("00000000", 10).ToArray(),
                plant: new PlantGenomeInfo(new NetEntity(101), "Tomato", 0, known.ToArray(), probe), botanical: true);
            var challenge = new PlantProbe(7, 1, "GACTA", "CTGAT", "CTGAC", "TTGAT");
            window.UpdateState(Seed(challenge));
            var face = window.FindControl<PlantStrandDisplay>("PlantStrand");
            var choice = Button(window, "ProbeOptions", 1);
            Layout(window, choice);
            Assert.That(face.Strand, Is.EqualTo("GACTA"));
            Assert.That(choice.Children.OfType<PlantStrandDisplay>().Single().Width, Is.GreaterThan(80));
            Click(choice);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.PairPlantFragment));
            Assert.That(commands.Last().Segment, Is.EqualTo(7));
            Assert.That(commands.Last().Digit, Is.EqualTo(1));
            window.UpdateState(Seed(challenge with { Rejected = 2, Mismatch = 4 }));
            Assert.That(choice.Disabled, Is.True);
            Assert.That(face.Mismatch, Is.EqualTo(4));
            Assert.That(window.FindControl<RichTextLabel>("MismatchHint").Visible, Is.True);
            Click(Button(window, "ProbeOptions", 0));
            Assert.That(commands.Last().Digit, Is.Zero);
            known[7] = 5;
            window.UpdateState(Seed(null));
            Assert.That(window.FindControl<BoxContainer>("ProbePanel").Visible, Is.False);
            var option = Button(window, "PlantResults", 0);
            Layout(window, option);
            Click(option);
            var beam = window.FindControl<GenomeBeamControl>("BeamPreview");
            Assert.That(beam.Segment, Is.EqualTo(7));
            Assert.That(beam.Digit, Is.Zero);
            Assert.That(beam.Strength, Is.EqualTo(4));
            Assert.That(beam.Focus, Is.EqualTo(GeneticsBeamMode.Focused));
            Assert.That(commands, Has.Count.EqualTo(5));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LabSelectsBloodProjectionSeparatelyFromWithdrawalTreatment()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            var a = new GeneticSpecimen("Human", Content.Shared.Humanoid.Sex.Male,
                Color.FromHex("#DCB886"), Color.Blue, 1, true, false);
            var b = a with { Species = "Reptilian", Quality = 70 };
            const string id = "GeneticsFastTwitch";
            window.UpdateState(new GeneticsState(1, "patient", 0, 30, "genetics-ready", false, true,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                segments: Enumerable.Repeat("02000000", 17).ToArray(),
                dependence: [new GeneticDependenceInfo(id, 2, "muscle", false, 0, 0, 0)],
                forensics: new GeneticForensicsInfo(a, b, false, true, true, 0)));
            Layout(window);
            Click(Button(window, "WorkspaceRail", 2));
            Layout(window);
            var treatment = window.FindControl<GenomeDeckButton>("CorrectionButton");
            Assert.That(treatment.Disabled, Is.False);
            Click(treatment);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.CorrectDependence));
            Assert.That(commands.Last().Trait, Is.EqualTo(id));
            Click(Button(window, "WorkspaceRail", 1));
            Layout(window);
            Click(window.FindControl<GenomeDeckButton>("EvidenceToggle"));
            var project = window.FindControl<GenomeDeckButton>("EvidenceProject");
            Layout(window, project);
            Assert.That(window.FindControl<BoxContainer>("SpecimenRow").Visible, Is.True);
            Assert.That(project.Width, Is.GreaterThan(0));
            Assert.That(project.Position.X + project.Width, Is.LessThanOrEqualTo(project.Parent.Width + 1));
            Click(window.FindControl<GenomeDeckButton>("EvidenceB"));
            Click(project);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.ProjectSample));
            Assert.That(commands.Last().Dose, Is.EqualTo(2));
            Click(window.FindControl<GenomeDeckButton>("EvidencePrint"));
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.CompareSamples));
            Click(window.FindControl<GenomeDeckButton>("EvidenceClear"));
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.ClearSamples));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BankPreviewsAndRequestControlsWorkWithoutAWorldBody()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            var state = new GeneticsState(1, "patient", 0, 30, "genetics-ready", false, true,
                GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                records: [new GenomeRecordInfo("Donor", "Human", 2, GenomeLineage.None), null, null],
                barcode: "sample", segments: Enumerable.Repeat("02000000", 17).ToArray(),
                syringes: 1, disks: 1, upgrades: 3,
                requests: [new GeneticsRequestInfo(3, "Med · arm · OR", 2)],
                bloodReport: new GeneticSpecimen("Human", Content.Shared.Humanoid.Sex.Male,
                    Color.FromHex("#DCB886"), Color.Blue, 1, true, false));
            window.UpdateState(state);
            Layout(window);
            Click(Button(window, "WorkspaceRail", 1));
            Layout(window);
            Assert.That(window.FindControl<BoxContainer>("SpecimenRow").Visible, Is.True);
            Assert.That(window.FindControl<GenomeDeckButton>("ShellOrder").Disabled, Is.True);
            Click(window.FindControl<GenomeDeckButton>("RequestToggle"));
            var box = window.FindControl<BoxContainer>("RequestBox");
            Assert.That(box.Visible, Is.True);
            var advance = window.FindControl<GenomeDeckButton>("RequestAdvance");
            Layout(window, advance);
            if (advance.Width == 0)
            {
                var layout = new List<string>();
                for (Control current = advance; current != null; current = current.Parent)
                    layout.Add($"{current.Name} {current.GetType().Name} {current.Visible} {current.Size}/{current.DesiredSize}");
                Assert.Fail(string.Join(" > ", layout));
            }
            Assert.That(advance.Disabled, Is.False);
            Assert.That(advance.Position.X + advance.Width, Is.LessThanOrEqualTo(advance.Parent.Width + 1));
            Click(advance);
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.AdvanceRequest));
            Assert.That(commands.Last().Dose, Is.EqualTo(3));
            Assert.That(commands.Last().Segment, Is.EqualTo(2));
            window.UpdateState(State(2));
            Assert.That(window.FindControl<BoxContainer>("SpecimenRow").Visible, Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BeamControlsKeepStrengthAndSendOneCommandUntilAcknowledged()
    {
        await using var pair = await PoolManager.GetServerClient();
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(State());
            Layout(window);
            var splicer = window.FindControl<GenomeSpliceControl>("GenomeSplicer");
            var beam = window.FindControl<GenomeBeamControl>("BeamPreview");
            var reveal = window.FindControl<GeneticsEditorReveal>("EditorReveal");
            var scatter = Button(window, "BeamFocus", 0);
            var focus = Button(window, "BeamFocus", 1);
            Assert.That(splicer.Height, Is.Positive);
            Click(splicer);
            Assert.That(beam.Segment, Is.InRange(0, 15));
            Assert.That(focus.Pressed, Is.True);
            Assert.That(scatter.Disabled, Is.False);
            Layout(window);
            Click(Button(window, "SequenceDigits", 7));
            Click(Button(window, "BeamStrength", 3));
            Click(scatter);
            Assert.That(focus.Pressed, Is.False);
            Assert.That(scatter.Pressed, Is.True);
            Assert.That(beam.Focus, Is.EqualTo(GeneticsBeamMode.Scattered));
            Assert.That(beam.Strength, Is.EqualTo(4));
            Click(focus);
            Click(focus);
            Assert.That(focus.Pressed, Is.True);
            Assert.That(scatter.Pressed, Is.False);
            Layout(window);
            Click(Button(window, "WorkspaceRail", 1));
            Layout(window);
            Click(Button(window, "WorkspaceRail", 0));
            Layout(window);
            Assert.That(reveal.Expanded, Is.True);
            Click(Button(window, "SequenceCommands", 1));
            Click(Button(window, "SequenceCommands", 0));
            Click(scatter);
            var first = commands.Single();
            Assert.That(first.Action, Is.EqualTo(GeneticsAction.PulseSegment));
            Assert.That(first.Focus, Is.EqualTo(GeneticsBeamMode.Focused));
            Assert.That(first.Strength, Is.EqualTo(4));
            Assert.That(first.Digit, Is.EqualTo(7));
            Assert.That(first.Segment, Is.EqualTo(beam.Segment));
            Assert.That(first.Reverse, Is.False);
            Assert.That(first.PulseRequest, Is.Not.EqualTo(Guid.Empty));
            window.UpdateState(State(2, pulse: new GeneticsPulseFeedback(first.PulseRequest, true)));
            Assert.That(scatter.Disabled, Is.True);
            window.UpdateState(State(3, pulse: new GeneticsPulseFeedback(first.PulseRequest, false, 7, 128)));
            Assert.That(scatter.Disabled, Is.False);
            Click(scatter);
            Click(Button(window, "SequenceCommands", 0));
            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(commands[1].Focus, Is.EqualTo(GeneticsBeamMode.Scattered));
            Assert.That(commands[1].Strength, Is.EqualTo(4));
            Assert.That(commands[1].Reverse, Is.True);
            window.UpdateState(State(4, patient: 2));
            Assert.That(beam.Segment, Is.EqualTo(-1));
            Assert.That(reveal.Expanded, Is.False);
            Assert.That(focus.Disabled, Is.True);
            Click(window.FindControl<GenomeDeckButton>("LaterBank"));
            Assert.That(splicer.FirstAddress, Is.EqualTo(16));
            Assert.That(splicer.SegmentCount, Is.EqualTo(1));
            Click(splicer);
            Assert.That(beam.Segment, Is.EqualTo(-1));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TransferButtonsUseSelectedSlotAndLayerAndDisplayIndependentStock()
    {
        await using var pair = await PoolManager.GetServerClient();
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(State());
            Layout(window);
            Click(Button(window, "WorkspaceRail", 1));
            Layout(window);
            var print = window.FindControl<GenomeDeckButton>("PrintGenomeGraftButton");
            var export = window.FindControl<GenomeDeckButton>("ExportGenomeButton");
            Assert.That(print.Parent, Is.SameAs(export.Parent));
            var buttons = print.Parent!.Children.ToArray();
            Assert.That(buttons, Is.EqualTo(new Control[]
            {
                export, window.FindControl<Label>("DiskCount"), print, window.FindControl<Label>("SyringeCount"),
            }));
            for (var i = 1; i < buttons.Length; i++)
            {
                Assert.That(buttons[i].Position.X, Is.GreaterThanOrEqualTo(buttons[i - 1].Position.X + buttons[i - 1].Width));
                Assert.That(buttons[i].Position.X + buttons[i].Width, Is.LessThanOrEqualTo(print.Parent.Width + 1));
            }
            Assert.That(print.Disabled && export.Disabled, Is.True);
            Click(Button(window, "TransferSlots", 1));
            var modes = window.FindControl<BoxContainer>("TransferModes");
            Assert.That(modes.ChildCount, Is.EqualTo(4));
            var expected = new[] { GenomeTransfer.Species, GenomeTransfer.Appearance, GenomeTransfer.Structural, GenomeTransfer.Full };
            for (var index = 0; index < expected.Length; index++)
            {
                var mode = expected[index];
                var button = Button(window, "TransferModes", index);
                Assert.That(button.Text, Is.EqualTo(Loc.GetString($"genetics-transfer-{mode.ToString().ToLowerInvariant()}")));
                Click(button);
                Assert.That(print.ToolTip, Does.Contain(button.Text));
                Assert.That(modes.Children.Cast<GenomeDeckButton>().Count(b => b.Pressed), Is.EqualTo(1));
                Click(print);
                var message = commands.Last();
                Assert.That(message.Buffer, Is.EqualTo(1));
                Assert.That(message.Transfer, Is.EqualTo(mode));
                Assert.That(message.Action, Is.EqualTo(GeneticsAction.PrintGenomeGraft));
                window.UpdateState(State(2 + index, syringes: 3 - index));
            }

            Assert.That(print.Disabled, Is.True);
            Assert.That(export.Disabled, Is.False);
            Assert.That(window.FindControl<Label>("SyringeCount").Text,
                Is.EqualTo(Loc.GetString("genetics-syringe-count", ("count", 0))));
            Click(print);
            Click(export);
            Assert.That(commands, Has.Count.EqualTo(5));
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.ExportGenome));
            window.UpdateState(State(5, syringes: 0, disks: 0));
            Assert.That(export.Disabled, Is.True);
            Assert.That(window.FindControl<Label>("DiskCount").Text,
                Is.EqualTo(Loc.GetString("genetics-disk-count", ("count", 0))));
            window.UpdateState(State(6, syringes: 1, disks: 0, ready: false));
            Assert.That(print.Disabled, Is.True);
            window.UpdateState(State(7, syringes: 1, disks: 0));
            Assert.That(print.Disabled, Is.False);
            Assert.That(export.Disabled, Is.True);
            Click(Button(window, "TransferSlots", 2));
            Click(print);
            Click(window.FindControl<GenomeDeckButton>("ScanGenomeButton"));
            Assert.That(commands, Has.Count.EqualTo(6));
            Assert.That(commands.Last().Buffer, Is.EqualTo(2));
            Assert.That(commands.Last().Action, Is.EqualTo(GeneticsAction.ScanGenome));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StatusOnlyOffersAvailableDosesAndServiceModeHidesTreatment()
    {
        await using var pair = await PoolManager.GetServerClient();
        await pair.Client.WaitAssertion(() =>
        {
            using var window = new GeneticsWindow();
            window.Initialize(false);
            var commands = new List<GeneticsMessage>();
            window.Command += commands.Add;
            window.UpdateState(State(dose: 4));
            Layout(window);
            Click(Button(window, "WorkspaceRail", 2));
            Layout(window);
            var inject = window.FindControl<GenomeDeckButton>("InjectButton");
            Assert.That(window.FindControl<TabContainer>("Views").CurrentTab, Is.EqualTo(2));
            foreach (var removed in new[] { "TranscriptPanel", "DiagnosticsGroup", "PinSequence", "ComparisonPanel" })
                Assert.Throws<ArgumentException>(() => window.FindControl<Control>(removed));
            Assert.That(inject.Disabled, Is.True);
            Click(inject);
            window.UpdateState(State(2, dose: 5));
            Assert.That(inject.Disabled, Is.False);
            Click(inject);
            Assert.That(commands.Single().Dose, Is.EqualTo(5));
            Assert.That(commands.Single().Action, Is.EqualTo(GeneticsAction.InjectMedication));
            window.UpdateState(State(3, pulse: new GeneticsPulseFeedback(Guid.NewGuid(), true)));
            Assert.That(inject.Disabled, Is.True);

            using var hidden = new GeneticsWindow();
            hidden.Initialize(true);
            hidden.UpdateState(State());
            Assert.That(Button(hidden, "WorkspaceRail", 2).Visible, Is.False);
            Assert.That(hidden.FindControl<Control>("MedicationPanel").Visible, Is.False);
            Assert.That(hidden.FindControl<Control>("ResonanceButton").Visible, Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
