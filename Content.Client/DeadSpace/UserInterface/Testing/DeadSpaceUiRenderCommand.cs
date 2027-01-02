// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

#if DEBUG

using System.IO;
using System.Linq;
using System.Numerics;
using Content.Client.Administration.UI.Bwoink;
using Content.Client.Administration.UI.Tabs.AdminTab;
using Content.Client.Cargo.UI;
using Content.Client.Chemistry.UI;
using Content.Client.Communications.UI;
using Content.Client.DeadSpace.CentComm;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DeadSpace.CentComm;
using Content.Shared.Weather;
using Content.Client.Communications.UI.Widgets;
using Content.Client.DeadSpace.Photocopier.UI;
using Content.Client.DeadSpace.Stylesheets;
using Content.Client.DeadSpace.Vampire;
using Content.Shared.DeadSpace.Vampire;
using Content.Client.DeadSpace.UserInterface.Controls;
using Content.Client.Fax.UI;
using Content.Client.LateJoin;
using Content.Client.Lobby.UI;
using Content.Client.Lobby.UI.Roles;
using Content.Client.Options.UI;
using Content.Client.Options.UI.Tabs;
using Content.Client.PDA;
using Content.Client.Power.APC.UI;
using Content.Client.SmartFridge;
using Content.Client.Store.Ui;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Client.VendingMachines.UI;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.Photocopier;
using Content.Shared.Fax;
using Content.Shared.Preferences;
using Content.Shared.SmartFridge;
using Content.Shared.StatusIcon;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Client.Utility;
using Robust.Shared.Console;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace Content.Client.DeadSpace.UserInterface.Testing;

/// <summary>
/// Developer-only deterministic UI fixture renderer. The runner launches one fixture per client process.
/// </summary>
[AnyCommand]
public sealed partial class DeadSpaceUiRenderCommand : IConsoleCommand
{
    private static readonly ResPath OutputDirectory = new("/Screenshots/DS14UI");

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameController _gameController = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IResourceManager _resourceManager = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private BaseWindow? _window;
    private IConsoleShell? _shell;
    private string _outputName = string.Empty;
    private int _layoutFrames;
    private bool _capturing;

    public string Command => "ds14_ui_render";
    public string Description => "Render a deterministic DS14 UI fixture to user data and quit.";
    public string Help => "ds14_ui_render <gizmo-wiki|gizmo-wiki-example|gizmo-wiki-hub|gizmo-dispatch|gizmo-batch|gizmo-pilot|gizmo-wall|gizmo-wall-size|gizmo-panel|gizmo-med|gizmo-beacon|gizmo-demo|gizmo-arcade|gizmo-sprites|gizmo-crew|gizmo-ian|gizmo-rescue|gizmo-picnic|gizmo-pairs|gizmo-snake|gizmo-sudoku|gizmo-config|gizmo-dashboard|gizmo-workshop|gizmo-codepage|gizmo-logic|gizmo-actors|gizmo-uipage|gizmo-mappage|gizmo-topmap|gizmo-stations|gizmo-featured|gizmo-learn|gizmo-issues|gizmo-about|gizmo-hub|gizmo-repo|gizmo-nuggets|gizmo-scouts|gizmo-factory|gizmo-sidepage|gizmo-platform|gizmo-platformedit|gizmo-blast|gizmo-rooms|gizmo-hangaredit|gizmo-firstroom|gizmo-mapedit|gizmo-scenario|gizmo-game|gizmo-bench|gizmo-solder|gizmo-vim|gizmo-blocks|gizmo-help|gizmo-button|gizmo-make|gizmo-git|gizmo-files|gizmo-save|gizmo-layout|gizmo-save-help|gizmo-library|gizmo-compare|palette|dropdowns|list-container|vending|smart-fridge|store|lathe|reagent-dispenser|cargo|atmos-power|pda|pda-overflow|photocopier|admin|ahelp|debug-console|appearance-traits|server-list|late-join|role-priorities|options-general|options-footer|ert-admin|ert-admin-pending|ert-admin-manual|ert-admin-codes|fax|communications|centcomm-transfer|chat|vampire-clans|vampire-grimoire|vampire-grimoire-wards|vampire-grimoire-brujah|vampire-grimoire-nosferatu> [output-name]";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (_window != null || args.Length is < 1 or > 2)
        {
            shell.WriteError(Help);
            return;
        }

        var fixture = args[0].ToLowerInvariant();
        _outputName = SanitizeFileName(args.Length == 2 ? args[1] : fixture);
        _shell = shell;

        try
        {
            _window = CreateFixture(fixture);
            // The root is not arranged yet when a startup console command runs, so centering here can place
            // the window off-screen. Open first and recenter from the first post-draw callback.
            _window.Open();
            _ui.OnPostDrawUIRoot += OnPostDrawUiRoot;
            shell.WriteLine($"DS14 UI fixture '{fixture}' opened; waiting for layout.");
        }
        catch (Exception exception)
        {
            shell.WriteError($"Unable to create fixture '{fixture}': {exception}");
            _gameController.Shutdown("DS14 UI render fixture failed");
        }
    }

    private BaseWindow CreateFixture(string fixture)
    {
        // Keep factories explicit: content assemblies run in the Robust sandbox and cannot use Activator.
        return fixture switch
        {
            "gizmo-wiki" => new GizmoWikiWindow(),
            "gizmo-wiki-scheme" => new GizmoWikiWindow((_, _) => { }, topic: "lesson-0-alarm"),
            "gizmo-wiki-guard" => new GizmoWikiWindow(topic: "lesson-0-guard"),
            "gizmo-wiki-oop" => new GizmoWikiWindow(topic: "oop"),
            "gizmo-wiki-nuggets" => new GizmoWikiWindow(topic: "nuggets"),
            "gizmo-wiki-hit" => new GizmoWikiWindow(topic: "hit()"),
            "gizmo-wiki-part" => new GizmoWikiWindow(topic: "part-wifi"),
            "gizmo-wiki-parts" => new GizmoWikiWindow(topic: "parts"),
            "gizmo-wiki-math" => new GizmoWikiWindow(topic: "math"),
            "gizmo-wiki-round" => new GizmoWikiWindow(topic: "round()"),
            "gizmo-wiki-widget" => new GizmoWikiWindow(topic: "widget-screen"),
            "gizmo-wiki-first" => new GizmoWikiWindow(topic: "first"),
            "gizmo-wiki-search" => new GizmoWikiWindow(topic: "пульт"),
            "gizmo-wiki-small" => new GizmoWikiWindow { SetSize = new Vector2(824, 560) },
            "gizmo-wiki-example" => new GizmoWikiWindow(topic: "delay"),
            "gizmo-wiki-hub" => new GizmoWikiWindow((_, _) => { }, topic: "lesson-1-remote"),
            "palette" or "dropdowns" or "list-container" => new DeadSpaceUiFixtureWindow(fixture),
            "gizmo-wall" or "gizmo-wall-size" or "gizmo-panel" or "gizmo-med" or "gizmo-game" or "gizmo-bench" or "gizmo-solder" or "gizmo-vim" or "gizmo-blocks" or
                "gizmo-dispatch" or "gizmo-batch" or "gizmo-pilot" or "gizmo-remote" or "gizmo-pda" or
                "gizmo-stations" or "gizmo-featured" or "gizmo-learn" or "gizmo-issues" or "gizmo-about" or "gizmo-hub" or "gizmo-repo" or "gizmo-nuggets" or "gizmo-beacon" or "gizmo-crew" or "gizmo-dashboard" or "gizmo-ian" or "gizmo-rescue" or "gizmo-picnic" or "gizmo-pairs" or "gizmo-snake" or "gizmo-sudoku" or "gizmo-config" or "gizmo-workshop" or "gizmo-codepage" or "gizmo-logic" or "gizmo-actors" or "gizmo-uipage" or "gizmo-mappage" or "gizmo-topmap" or "gizmo-sidepage" or "gizmo-scouts" or "gizmo-factory" or "gizmo-platform" or "gizmo-platformedit" or "gizmo-blast" or "gizmo-rooms" or "gizmo-hangaredit" or "gizmo-firstroom" or "gizmo-mapedit" or "gizmo-scenario" or "gizmo-arcade" or "gizmo-sprites" or "gizmo-help" or "gizmo-demo" or "gizmo-button" or "gizmo-make" or "gizmo-git" or "gizmo-files" or "gizmo-save" or "gizmo-layout" or "gizmo-save-help" or
                "gizmo-library" or "gizmo-compare" => CreateGizmoFixture(fixture),
            "vending" => CreateVendingFixture(),
            "smart-fridge" => CreateSmartFridgeFixture(),
            "store" => new StoreMenu(),
            "lathe" => CreateLatheFixture(),
            "reagent-dispenser" => new ReagentDispenserWindow(),
            "cargo" => new CargoShuttleMenu(),
            "atmos-power" => CreateApcFixture(),
            "pda" => CreatePdaFixture(),
            "pda-overflow" => CreatePdaOverflowFixture(),
            "photocopier" => CreatePhotocopierFixture(),
            "admin" => CreateAdminFixture(),
            "ahelp" => CreateAHelpFixture(),
            "debug-console" => CreateDebugConsoleFixture(),
            "appearance-traits" => CreateAppearanceTraitsFixture(),
            "server-list" => CreateServerListFixture(),
            "late-join" => CreateLateJoinFixture(),
            "role-priorities" => CreateRolePriorityFixture(),
            "options-general" => CreateOptionsGeneralFixture(),
            "options-footer" => CreateOptionsFooterFixture(),
            "ert-admin" => CreateErtAdminFixture(mainTab: 0, requestTab: 1),
            "ert-admin-pending" => CreateErtAdminFixture(mainTab: 0, requestTab: 0),
            "ert-admin-manual" => CreateErtAdminFixture(mainTab: 0, requestTab: 2),
            "ert-admin-codes" => CreateErtAdminFixture(mainTab: 1, requestTab: 0),
            "fax" => CreateFaxFixture(),
            "communications" => CreateCommunicationsFixture(),
            "centcomm-transfer" => CreateCentCommTransferFixture(),
            "chat" => CreateChatFixture(),
            "vampire-clans" => CreateVampireFixture(null),
            "vampire-grimoire" => CreateVampireFixture("Tremere", VampireBranch.Thaumaturgy, "VampireBloodTithe"),
            "vampire-grimoire-wards" => CreateVampireFixture("Tremere", VampireBranch.Wards, "VampireWard"),
            "vampire-grimoire-dominion" => CreateVampireFixture("Nosferatu", VampireBranch.Dominion, "VampireKeeperMend", insight: 0),
            "vampire-grimoire-brujah" => CreateVampireFixture("Brujah", VampireBranch.Potence, "VampireFrenzy"),
            "vampire-grimoire-nosferatu" => CreateVampireFixture("Nosferatu", VampireBranch.Obfuscation, "VampireShadowStep"),
            _ => throw new ArgumentException($"Unknown fixture '{fixture}'.", nameof(fixture)),
        };
    }

    private static VampireCodexWindow CreateVampireFixture(ProtoId<VampireClanPrototype>? clan,
        VampireBranch branch = VampireBranch.Vitality, ProtoId<VampireLessonPrototype>? selection = null, int insight = 42)
    {
        var window = new VampireCodexWindow();
        window.Present(clan.HasValue
            ? new VampireCodexState(clan, 51, 65, insight,
                new List<ProtoId<VampireLessonPrototype>> { "VampireRiteBind", "VampireBloodHex", "VampireEruption",
                    "VampireStrike", "VampireObfuscate" },
                false, 3, clanThralls: 8, clanFollowers: 2, personalThralls: 3)
            : new VampireCodexState(null, 35, 0, 0, new List<ProtoId<VampireLessonPrototype>>(), false));
        if (clan.HasValue)
            window.SelectBranch(branch, selection);
        return window;
    }

    private static BaseWindow CreateCentCommTransferFixture()
    {
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        var window = new CentCommTransferWindow();
        window.SetState(new CentCommTransferState(
            prototypes.EnumeratePrototypes<Content.Client.Parallax.Data.ParallaxPrototype>().Select(proto => proto.ID).Order().ToArray(),
            prototypes.EnumeratePrototypes<WeatherPrototype>().Select(proto => proto.ID).Order().ToArray(),
            true, Loc.GetString("centcomm-transfer-ready")));
        window.FindControl<OptionButton>("TemperatureSelector").SelectId((int) CentCommTemperature.Custom);
        window.FindControl<BoxContainer>("CustomTemperatureRow").Visible = true;
        window.FindControl<FloatSpinBox>("CelsiusInput").Value = -20;
        return window;
    }

    private static BaseWindow CreateVendingFixture()
    {
        var window = new VendingMachineMenu();
        window.PopulateRenderFixture(
        [
            new VendingMachineRenderListData("[4] Банка колы - выдача в правую руку", false),
            new VendingMachineRenderListData("[1] Очень длинное название товара для проверки сжатия", false),
            new VendingMachineRenderListData("[0] Товар закончился", true),
        ]);
        return window;
    }

    private static BaseWindow CreateSmartFridgeFixture()
    {
        var window = new SmartFridgeMenu();
        window.PopulateRenderFixture(
        [
            new SmartFridgeListData(EntityUid.Invalid, new SmartFridgeEntry("Пакет донорской крови O−"), 4),
            new SmartFridgeListData(
                EntityUid.Invalid,
                new SmartFridgeEntry("Очень длинное название предмета для проверки сжатия"),
                1),
            new SmartFridgeListData(EntityUid.Invalid, new SmartFridgeEntry("Пустая позиция"), 0),
        ]);
        return window;
    }

    private static BaseWindow CreateLatheFixture()
    {
        var window = FixtureWindow("Протолат - производственный интерфейс", new Vector2(750, 500));
        var root = Horizontal(8);
        root.VerticalExpand = true;

        var recipes = Vertical(6);
        recipes.SizeFlagsStretchRatio = 1.15f;
        var search = Horizontal(6);
        search.AddChild(new LineEdit
        {
            PlaceHolder = "Поиск чертежей",
            HorizontalExpand = true,
        });
        var filter = new OptionButton { MinWidth = 140 };
        filter.AddItem("Все категории");
        filter.AddItem("Инструменты");
        filter.AddItem("Электроника");
        search.AddChild(filter);
        recipes.AddChild(search);
        recipes.AddChild(SectionLabel("Рецепты: доступный и недоступный"));
        var recipeStates = Vertical(3);
        recipeStates.AddChild(MachineRecipeRow("Батарея малой ёмкости", false));
        recipeStates.AddChild(MachineRecipeRow("Батарея средней ёмкости", true));
        recipeStates.AddChild(MachineRecipeRow(
            "Очень длинное название недоступного производственного рецепта",
            true));
        recipes.AddChild(recipeStates);
        var amount = Horizontal(6);
        amount.AddChild(new Label { Text = "Количество" });
        amount.AddChild(new LineEdit { Text = "1", HorizontalExpand = true });
        amount.AddChild(new Button { Text = "Изготовить" });
        recipes.AddChild(amount);

        var queue = Vertical(6);
        queue.AddChild(SectionLabel("Очередь производства"));
        queue.AddChild(new PanelContainer
        {
            StyleClasses = { StyleClass.Positive },
            Children = { new Label { Text = "Изготавливается: лист стали", Margin = new Thickness(8, 5) } },
        });
        queue.AddChild(InsetList("2× стекло - ожидает", "1× кабель - ожидает"));
        queue.AddChild(SectionLabel("Материалы"));
        queue.AddChild(new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Inset },
            VerticalExpand = true,
            Children =
            {
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Vertical,
                    Margin = new Thickness(8),
                    SeparationOverride = 6,
                    Children =
                    {
                        new Label { Text = "Сталь: 1250" },
                        new Label { Text = "Стекло: 640" },
                        new Label { Text = "Плазма: 80" },
                    },
                },
            },
        });

        root.AddChild(recipes);
        root.AddChild(queue);
        window.Contents.AddChild(root);
        return window;
    }

    private static BaseWindow CreateApcFixture()
    {
        var window = new ApcMenu();
        window.FindControl<SwitchButton>("BreakerButton").Pressed = true;
        return window;
    }

    private static BaseWindow CreatePdaFixture()
    {
        var window = new PdaWindow
        {
            SetSize = new Vector2(576, 450),
            MinSize = new Vector2(576, 450),
            BorderColor = DeadSpaceStylePalette.SurfaceStatus.ToHex(),
            AccentHColor = DeadSpaceStylePalette.AccentDim.ToHex(),
        };
        var root = Vertical(6);
        var navigation = Horizontal(0);
        navigation.AddChild(new PdaNavigationButton
        {
            LabelText = "Домой",
            IsCurrent = true,
            MinWidth = 88,
        });
        navigation.AddChild(new PdaNavigationButton
        {
            LabelText = "Программы",
            MinWidth = 112,
        });
        navigation.AddChild(new PdaNavigationButton
        {
            LabelText = "Настройки",
            MinWidth = 112,
        });
        navigation.AddChild(new Control { HorizontalExpand = true });
        root.AddChild(navigation);

        var body = Horizontal(6);
        body.VerticalExpand = true;
        var home = Vertical(2);
        home.AddStyleClass("PdaHomeSummary");
        home.AddChild(BareRow("Владелец: Айзек Кларк", ContainerButton.StylePseudoClassHover));
        home.AddChild(BareRow("ID: инженер"));
        home.AddChild(BareRow("Станция: Ишимура"));
        home.AddChild(BareRow("Тревога: зелёный уровень"));
        home.AddChild(BareRow("Смена: 00:42:17 · 26.08.2710"));
        home.AddChild(BareRow("Инструкции: выполняйте свою работу"));

        var programs = Vertical(4);
        programs.HorizontalExpand = false;
        programs.MinWidth = 285;
        programs.MaxWidth = 285;
        programs.AddChild(new PdaSettingsButton
        {
            Text = "Экипаж станции",
            Description = "Состав и состояние экипажа",
        });
        programs.AddChild(new PdaSettingsButton
        {
            Text = "Беззвучный режим",
            Description = "Отключает звуки уведомлений КПК",
        });
        programs.AddChild(new PdaSettingsButton
        {
            Text = "Мелодия звонка",
            Description = "Сигнал входящих сообщений",
        });

        body.AddChild(home);
        body.AddChild(programs);
        root.AddChild(body);
        window.ContentsContainer.AddChild(root);
        return window;
    }

    private static BaseWindow CreatePdaOverflowFixture()
    {
        var window = new PdaWindow
        {
            SetSize = new Vector2(576, 450),
            MinSize = new Vector2(576, 450),
            BorderColor = "#6F6958",
        };
        var root = Vertical(0);

        var navigation = Horizontal(0);
        navigation.MinHeight = 32;
        navigation.AddChild(new PdaNavigationButton { LabelText = "Домой", IsCurrent = true, MinWidth = 36 });
        navigation.AddChild(new PdaNavigationButton { LabelText = "Программы", MinWidth = 112 });
        navigation.AddChild(new PdaNavigationButton { LabelText = "Настройки", MinWidth = 112 });
        navigation.AddChild(new Control { HorizontalExpand = true });
        root.AddChild(navigation);

        var home = Vertical(2);
        home.VerticalExpand = false;
        home.Margin = new Thickness(8);
        home.AddStyleClass("PdaHomeSummary");
        home.AddChild(PdaSummaryRow("Владелец: Грин Хейтблад"));
        home.AddChild(PdaSummaryRow("ID: Грин Хейтблад, Инженер-стажёр"));
        home.AddChild(PdaSummaryRow("Станция: NTB Fland NX-132"));
        home.AddChild(PdaSummaryRow("Уровень угрозы: Красный"));
        home.AddChild(PdaSummaryRow("Смена: 01:02:57 · 28.08.2710"));
        home.AddChild(PdaSummaryRow(
            "Инструкции: Весь экипаж, за исключением должностных лиц и тех персонала, не может посещать технические тоннели и обязан находиться в пределах коридоров станции на протяжении Красного кода. Экипаж обязан подчиняться правомерным приказам сотрудников службы безопасности. Посетители и гости станции обязаны находиться в баре, библиотеке или жилых отсеках. Весь персонал обязан носить свои ID-карты в своих КПК и хранить при себе в специально отведённом месте на поясе."));

        root.AddChild(new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
            VScrollEnabled = true,
            Children = { home },
        });

        var footer = new BoxContainer
        {
            SetHeight = 28,
            HorizontalExpand = true,
            Children =
            {
                new StripeBack
                {
                    HasBottomEdge = false,
                    HasMargins = false,
                    HorizontalExpand = true,
                    Children =
                    {
                        new Label
                        {
                            Text = "Robust#OS ™",
                            Margin = new Thickness(6, 0),
                            VerticalAlignment = Control.VAlignment.Center,
                            StyleClasses = { "PdaContentFooterText" },
                        },
                        new Label
                        {
                            Text = "КОНС-3B9A-89D4",
                            Margin = new Thickness(6, 0),
                            VerticalAlignment = Control.VAlignment.Center,
                            HorizontalAlignment = Control.HAlignment.Right,
                            StyleClasses = { "PdaContentFooterText" },
                        },
                    },
                },
            },
        };
        root.AddChild(footer);
        window.ContentsContainer.AddChild(root);
        return window;
    }

    private static ContainerButton PdaSummaryRow(string text)
    {
        var label = new RichTextLabel
        {
            HorizontalExpand = true,
            Margin = new Thickness(6, 3),
        };
        label.SetMessage(text);
        return new ContainerButton
        {
            HorizontalExpand = true,
            Children = { label },
        };
    }

    private static BaseWindow CreatePhotocopierFixture()
    {
        var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
        var window = new PhotocopierWindow(prototypeManager);
        var forms = window.PaperworkFormPrototypes.ToList();
        if (forms.Count == 0)
            return window;

        var selected = forms[0];
        var categories = new HashSet<PhotocopierFormCategory>(forms.Select(form => form.Category));
        window.UpdateState(new PhotocopierUiState(
            canPrint: true,
            isPaperInserted: false,
            chosenForm: selected.ID,
            mode: PhotocopierMode.Print,
            allowedFormCategories: categories,
            wasEmagged: false,
            tonerLeft: 80,
            maxTonerAmount: 100));
        return window;
    }

    private static BaseWindow CreateAdminFixture()
    {
        var window = FixtureWindow("Администрирование", new Vector2(780, 430));
        var tabs = new TabContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        var players = Horizontal(8);
        players.VerticalExpand = true;
        var playerList = Vertical(6);
        playerList.AddChild(new LineEdit { PlaceHolder = "Поиск игрока", HorizontalExpand = true });
        playerList.AddChild(InsetList("JoeGenero", "Dead Space Engineer", "Наблюдатель"));
        var details = Vertical(6);
        details.AddChild(SectionLabel("Карточка игрока"));
        details.AddChild(new Label { Text = "Статус: подключён" });
        details.AddChild(new Label { Text = "Роль: инженер" });
        details.AddChild(new Label { Text = "Время в раунде: 00:31:08" });
        var actions = Horizontal(6);
        actions.AddChild(new Button { Text = "Сообщение", HorizontalExpand = true });
        actions.AddChild(new Button
        {
            Text = "Кик",
            HorizontalExpand = true,
            StyleClasses = { StyleClass.Negative },
        });
        details.AddChild(actions);
        players.AddChild(playerList);
        players.AddChild(new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Inset },
            HorizontalExpand = true,
            Children = { details },
        });

        tabs.AddChild(players);
        tabs.AddChild(new Label { Text = "Управление раундом", Margin = new Thickness(12) });
        tabs.AddChild(new Label { Text = "Объекты и сущности", Margin = new Thickness(12) });
        tabs.SetTabTitle(0, "Игроки");
        tabs.SetTabTitle(1, "Раунд");
        tabs.SetTabTitle(2, "Объекты");
        window.Contents.AddChild(tabs);
        return window;
    }

    private static BaseWindow CreateAHelpFixture()
    {
        var window = FixtureWindow("AHelp - transcript, ввод и действия", new Vector2(760, 500));
        var root = Vertical(8);
        var panel = new BwoinkPanel(_ => { })
        {
            Margin = new Thickness(10),
            VerticalExpand = true,
        };
        var sentAt = new DateTime(2710, 8, 26, 14, 31, 0);
        panel.ReceiveLine(new SharedBwoinkSystem.BwoinkTextMessage(
            SharedBwoinkSystem.SystemUserId,
            SharedBwoinkSystem.SystemUserId,
            "[bold][color=#8CB7E8]Игрок:[/color][/bold] Не могу открыть шлюз инженерного отдела.",
            sentAt));
        panel.ReceiveLine(new SharedBwoinkSystem.BwoinkTextMessage(
            SharedBwoinkSystem.SystemUserId,
            SharedBwoinkSystem.SystemUserId,
            "[bold][color=#FFB347]Администратор:[/color][/bold] Проверяю доступ и логи взаимодействия.",
            sentAt.AddMinutes(1)));
        panel.FindControl<LineEdit>("SenderLineEdit").Text = "Поле ответа должно отличаться от истории сообщений";
        root.AddChild(panel);

        var actions = Horizontal(6);
        actions.AddChild(new Button { Text = "Заметки", HorizontalExpand = true });
        actions.AddChild(new ConfirmButton
        {
            Text = "Кикнуть",
            ConfirmationText = "Подтвердить",
            HorizontalExpand = true,
            StyleClasses = { DeadSpaceStyleClass.ControlDanger },
        });
        actions.AddChild(new Button
        {
            Text = "Забанить",
            HorizontalExpand = true,
            StyleClasses = { DeadSpaceStyleClass.ControlDanger },
        });
        actions.AddChild(new Button { Text = "Респаун", HorizontalExpand = true });
        root.AddChild(actions);
        window.Contents.AddChild(root);
        return window;
    }

    private static BaseWindow CreateDebugConsoleFixture()
    {
        var window = FixtureWindow("F1-консоль - служебные цвета", new Vector2(900, 420));
        var console = new DebugConsole
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        console.AddLine(
            FormattedMessage.FromUnformatted("[INFO] cfg: config saved to client_config.toml"),
            Robust.Shared.Maths.Color.Cyan);
        console.AddLine(
            FormattedMessage.FromUnformatted("> delaystart"),
            Robust.Shared.Maths.Color.Yellow);
        console.AddLine(
            FormattedMessage.FromUnformatted("Command delaystart with args: []"),
            Robust.Shared.Maths.Color.Red);
        console.AddLine(
            FormattedMessage.FromUnformatted("Начало раунда было приостановлено."),
            Robust.Shared.Maths.Color.Orange);
        window.Contents.AddChild(console);
        return window;
    }

    private static BaseWindow CreateAppearanceTraitsFixture()
    {
        var window = FixtureWindow("Черты внешности", new Vector2(920, 520));
        var columns = Horizontal(8);
        columns.VerticalExpand = true;

        var unusedColumn = Vertical(4);
        unusedColumn.HorizontalExpand = true;
        unusedColumn.AddChild(SectionLabel("Неиспользуемые черты"));
        var category = new OptionButton { HorizontalExpand = true };
        category.AddItem("Грудь");
        category.AddItem("Голова");
        unusedColumn.AddChild(category);
        unusedColumn.AddChild(new LineEdit { PlaceHolder = "Поиск", HorizontalExpand = true });
        var unused = new ItemList
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        unused.AddItem("Унатх, грудь (Подбрюшье)");
        unused.AddItem("Унатх, грудь (Тигр)");
        var unavailable = unused.AddItem("Унатх, грудь, шипы на спине (Четыре)");
        unavailable.Disabled = true;
        unusedColumn.AddChild(unused);

        var usedColumn = Vertical(4);
        usedColumn.HorizontalExpand = true;
        usedColumn.AddChild(SectionLabel("Используемые черты"));
        var used = new ItemList
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        used.AddItem("Унатх, грудь (Обычная)");
        usedColumn.AddChild(used);

        columns.AddChild(unusedColumn);
        columns.AddChild(usedColumn);
        window.Contents.AddChild(columns);
        return window;
    }

    private static BaseWindow CreateServerListFixture()
    {
        var window = FixtureWindow("Серверы Dead Space 14", new Vector2(900, 420));
        window.Contents.AddChild(new ServerListBox
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        });
        return window;
    }

    private static BaseWindow CreateRolePriorityFixture()
    {
        var window = FixtureWindow("Приоритеты должностей", new Vector2(1120, 460));
        var root = Vertical(8);
        root.AddChild(SectionLabel("Центральное командование"));

        var selections = new[]
        {
            ("Офицер «Синий Щит»", JobPriority.Never),
            ("Капитан", JobPriority.Low),
            ("Глава персонала", JobPriority.Medium),
            ("Старший инженер", JobPriority.High),
        };
        var items = new[]
        {
            ("humanoid-profile-editor-job-priority-never-button", (int) JobPriority.Never),
            ("humanoid-profile-editor-job-priority-low-button", (int) JobPriority.Low),
            ("humanoid-profile-editor-job-priority-medium-button", (int) JobPriority.Medium),
            ("humanoid-profile-editor-job-priority-high-button", (int) JobPriority.High),
        };

        foreach (var (title, selected) in selections)
        {
            var selector = new RequirementsSelector
            {
                UseJobPriorityColors = true,
                HorizontalExpand = true,
            };
            selector.Setup(items, title, 250, null);
            selector.Select((int) selected);
            root.AddChild(selector);
        }

        window.Contents.AddChild(root);
        return window;
    }

    private static BaseWindow CreateOptionsFooterFixture()
    {
        var window = FixtureWindow("Настройки - состояния нижней панели", new Vector2(1040, 300));
        var root = Vertical(14);
        root.AddChild(SectionLabel("Без изменений - кнопки отключены"));

        var disabled = new OptionsTabControlRow();
        SetOptionsFooterDisabled(disabled, true);
        root.AddChild(disabled);

        root.AddChild(SectionLabel("После изменения - кнопки включены, высота не меняется"));
        var enabled = new OptionsTabControlRow();
        SetOptionsFooterDisabled(enabled, false);
        root.AddChild(enabled);

        window.Contents.AddChild(root);
        return window;
    }

    private static void SetOptionsFooterDisabled(OptionsTabControlRow row, bool disabled)
    {
        row.FindControl<Button>("DefaultButton").Disabled = disabled;
        row.FindControl<Button>("ResetButton").Disabled = disabled;
        row.FindControl<Button>("ApplyButton").Disabled = disabled;
    }

    private static BaseWindow CreateErtAdminFixture(int mainTab, int requestTab)
    {
        var window = new ERTCallWindow(renderFixture: true);
        window.FindControl<TabContainer>("MainTabContainer").CurrentTab = mainTab;
        window.FindControl<TabContainer>("RequestsTabContainer").CurrentTab = requestTab;
        return window;
    }

    private static BaseWindow CreateLateJoinFixture()
    {
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        var window = FixtureWindow("Позднее присоединение", new Vector2(500, 620));
        var root = Vertical(8);

        var station = new OptionButton { HorizontalExpand = true };
        station.AddItem("NTVG Packed PR-499");
        root.AddChild(station);
        root.AddChild(new Button { Text = "Манифест экипажа", HorizontalExpand = true });

        var list = Vertical(0);
        AddLateJoinDepartment(list, prototypes, "Центральное Командование",
            new[]
            {
                ("Офицер «Синий Щит»", "JobIconBlueShieldOfficer"),
            });
        AddLateJoinDepartment(list, prototypes, "Командование",
            new[]
            {
                ("Капитан", "JobIconCaptain"),
                ("Глава персонала", "JobIconHeadOfPersonnel"),
                ("Старший инженер", "JobIconSeniorEngineer"),
                ("Главный врач", "JobIconChiefMedicalOfficer"),
                ("Глава службы безопасности", "JobIconHeadOfSecurity"),
                ("Квартирмейстер", "JobIconQuarterMaster"),
                ("Научный руководитель", "JobIconResearchDirector"),
                ("Агент внутренних дел", "JobIconIAA"),
            });

        root.AddChild(new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Inset },
            HorizontalExpand = true,
            VerticalExpand = true,
            Children =
            {
                new ScrollContainer
                {
                    HorizontalExpand = true,
                    VerticalExpand = true,
                    HScrollEnabled = false,
                    Children = { list },
                },
            },
        });
        window.Contents.AddChild(root);
        return window;
    }

    private static void AddLateJoinDepartment(
        BoxContainer list,
        IPrototypeManager prototypes,
        string title,
        IReadOnlyList<(string Name, string Icon)> entries)
    {
        var department = Vertical(0);
        department.VerticalExpand = false;
        department.Margin = new Thickness(0, 0, 0, 12);
        department.AddChild(new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.ListHeader },
            Margin = new Thickness(0, 0, 0, 4),
            Children =
            {
                new Label
                {
                    Text = title,
                    Align = Label.AlignMode.Center,
                    HorizontalExpand = true,
                    StyleClasses = { DeadSpaceStyleClass.ListHeader },
                },
            },
        });

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var label = new Label
            {
                Text = $"{entry.Name} (1 доступна)",
                Margin = new Thickness(5, 0, 0, 0),
                VerticalAlignment = Control.VAlignment.Center,
            };
            var button = new JobButton(label, $"FixtureJob{index}", entry.Name, 1)
            {
                HorizontalExpand = true,
            };
            button.AddStyleClass(LateJoinGui.GetJobRowStyleClass(index));

            var row = Horizontal(6);
            var iconPrototype = prototypes.Index<JobIconPrototype>(entry.Icon);
            row.AddChild(LateJoinGui.CreateJobIcon(iconPrototype.Icon.Frame0()));
            row.AddChild(label);
            button.AddChild(row);
            department.AddChild(button);
        }

        list.AddChild(department);
    }

    private static BaseWindow CreateOptionsGeneralFixture()
    {
        var window = FixtureWindow("Настройки - общие", new Vector2(720, 620));
        window.Contents.AddChild(new MiscTab
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        });
        return window;
    }

    private static BaseWindow CreateFaxFixture()
    {
        var window = new FaxWindow();
        // Keep this as explicit Add calls. Collection expressions for tuple lists are lowered to
        // CollectionsMarshal.SetCount by .NET 10, which is intentionally unavailable in the Robust sandbox.
        var history = new List<(string, string)>();
        history.Add(("00:00:00", "Получено: Неизвестно"));
        history.Add(("00:04:18", "Отправлено: Медицинский отдел"));

        window.UpdateState(new FaxUiState(
            "Офис капитана",
            new Dictionary<string, string>
            {
                ["medical"] = "Медицинский отдел",
                ["security"] = "Служба безопасности",
            },
            canSend: true,
            canCopy: true,
            isPaperInserted: false,
            destAddress: "medical",
            historyList: history));
        return window;
    }

    private BaseWindow CreateCommunicationsFixture()
    {
        var window = FixtureWindow("Консоль связи - экран", new Vector2(500, 460));
        var messaging = new MessagingControls(renderFixture: true)
        {
            CurrentTab = 1,
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        messaging.FindControl<TextEdit>("ScreenMessageInput").TextRope =
            new Rope.Leaf("ПРОВЕРКА\nЭКРАНА");

        // A live SpriteView requires entity systems that do not exist in the standalone main-menu renderer.
        // Replace only the fixture preview with the exact RSI state used by ScreenDummy.
        var spriteView = messaging.FindControl<SpriteView>("BroadcastEntityDisplay");
        var spriteParent = spriteView.Parent!;
        var spritePosition = spriteView.GetPositionInParent();
        spriteParent.RemoveChild(spriteView);

        var screenRsi = _resourceCache
            .GetResource<RSIResource>(new ResPath("/Textures/Structures/Wallmounts/screen.rsi"))
            .RSI;
        var preview = new TextureRect
        {
            Texture = screenRsi["screen"].Frame0,
            TextureScale = new Vector2(5, 5),
            Stretch = TextureRect.StretchMode.KeepCentered,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        spriteParent.AddChild(preview);
        preview.SetPositionInParent(spritePosition);

        messaging.Margin = new Thickness(8);
        window.Contents.AddChild(messaging);
        return window;
    }

    private static BaseWindow CreateChatFixture()
    {
        var window = FixtureWindow("Чат - прозрачность transcript 22%", new Vector2(650, 520));
        var stage = new LayoutContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        var backdrop = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Robust.Shared.Maths.Color.FromHex("#394A5C"),
            },
            Children =
            {
                new Label
                {
                    Text = "ФОН ПОД ТЕКСТОМ ДОЛЖЕН БЫТЬ ВИДЕН",
                    HorizontalAlignment = Control.HAlignment.Center,
                    VerticalAlignment = Control.VAlignment.Center,
                },
            },
        };
        LayoutContainer.SetAnchorPreset(backdrop, LayoutContainer.LayoutPreset.Wide);
        stage.AddChild(backdrop);

        var chat = new ResizableChatBox
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(10),
        };
        chat.ChatWindowPanel.PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = DeadSpaceStylePalette.SurfaceTranscript.WithAlpha(0.22f),
        };
        chat.AddLine("АДМИН: Проверка важного системного сообщения", Robust.Shared.Maths.Color.FromHex("#FF4A4A"));
        chat.AddLine("Добро пожаловать на Космическую Станцию 14!", Robust.Shared.Maths.Color.FromHex("#FFB347"));
        chat.AddLine("[bold][color=#DA8BC9]Капитан Айзек Кларк:[/color][/bold] Работа продолжается в штатном режиме.", Robust.Shared.Maths.Color.FromHex("#D7DEE8"));
        chat.AddLine("[bold][color=#8BDA8E]Николь Бреннан:[/color][/bold] Цвет ника остаётся читаемым в обеих темах.", Robust.Shared.Maths.Color.FromHex("#D7DEE8"));
        chat.AddLine("[bold][color=#8CB7E8]Кендра Дэниелс:[/color][/bold] Ещё один цвет из ChatNames.", Robust.Shared.Maths.Color.FromHex("#D7DEE8"));
        LayoutContainer.SetAnchorPreset(chat, LayoutContainer.LayoutPreset.Wide);
        stage.AddChild(chat);
        window.Contents.AddChild(stage);
        return window;
    }

    private static DefaultWindow CreateGizmoFixture(string fixture)
    {
        if (fixture is "gizmo-stations" or "gizmo-featured" or "gizmo-learn" or "gizmo-issues" or "gizmo-about" or "gizmo-hub" or "gizmo-repo" or "gizmo-nuggets")
        {
            GizmoHubRequest request = new("mine");
            var hub = new GizmoHubWindow("code", "patrol", q => request = q, _ => null, _ => false);
            if (fixture == "gizmo-learn")
            {
                hub.Start("learn");
                return hub;
            }
            var library = fixture == "gizmo-nuggets";
            var panelView = fixture == "gizmo-repo";
            var cards = new GizmoHubCard[]
            {
                new("1", "Диспетчерская", "Вызов машин и табло с очередью заказов", "Engineer", true, true, 28, false, 9, 3, ",board,ui,code,"),
                new("2", "Фабрика", "Конвейеры, сортировка и сборка механизмов", "Engineer", true, true, 14, false, 5, 2, ",game,map,"),
                new("3", "Сигнализация", "Панель для лаборатории и схема датчиков", "Engineer", true, false, 0, false, 2, 2, ",scheme,ui,"),
                new("4", "Гонки у шлюза", "Заезд на двоих", "Engineer", true, false, 0, false, 1, 1, ",game,"),
                new("5", "Маршруты", "Навигация", "Engineer", true, true, 11, false, 3, 1, ",lib,"),
                new("6", "Робот-судья", "Судья для дуэлей", "Engineer", true, true, 23, false, 8, 2, ",board,code,"),
            };
            var sampleBoard = new GizmoBoardLayout();
            sampleBoard.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 2, 1));
            sampleBoard.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 2, 3));
            sampleBoard.Parts.Add(new GizmoPlacedPart("Arm", "arm1", 8, 4) { QuarterTurns = 2 });
            sampleBoard.Parts.Add(new GizmoPlacedPart("Conveyor", "belt1", 8, 7) { QuarterTurns = 2 });
            Wire(sampleBoard, (2, 3), (2, 0), (10, 0), (10, 7));
            Wire(sampleBoard, (3, 1), (9, 1), (9, 7));
            Wire(sampleBoard, (4, 1), (4, 3));
            Wire(sampleBoard, (4, 4), (8, 4));
            Wire(sampleBoard, (4, 5), (5, 5), (5, 7), (8, 7));
            GizmoHubFile[] files = [new("board", "Ровер", 9, 540), new("ui", "Табло", 7, GizmoExamples.Library["dispatch"].Layout.Length),
                new("code", "patrol", 5, 332), new("board", "Ровер", 4, 223)];
            if (library)
            {
                cards = [new("a", "Математика", "Очки, бонусы и ограничение значений", "Astra", false, true, 41, true, 3, 1, ",lib,"),
                    new("b", "Маршруты", "", "Engineer", false, true, 23, false, 2, 1, ",lib,"),
                    new("c", "Таймеры", "", "Astra", false, true, 14, false, 4, 1, ",lib,")];
                files = [new("lib", "points", 3, 150), new("lib", "points", 2, 80)];
            }
            if (fixture is "gizmo-issues" or "gizmo-about")
                cards[0] = cards[0] with
                {
                    OpenIssues = 1,
                    Description = "Вызов машин и табло с очередью заказов.\n\nКак собрать\nНа монтажном столе выберите «Ровер» и возьмите схему. Для сборки нужны батарея, процессор, захват и конвейер.\n\nВ терминале загрузите код и UI с той же платы. Панель «Табло» можно поставить на отдельный настенный экран в диспетчерской.",
                };
            hub.Start(library ? "lib" : "");
            var initial = new GizmoHubResult(request.Action)
            {
                Token = request.Token,
                Cards = cards,
                Curator = library,
                Files = files,
                Item = files[panelView ? 1 : 0],
                Text = library ? "function bonus(n)\n  return n * 2\nend\n\nfunction score(n, limit)\n  if n > limit\n    return limit\n  end\n  return n\nend" :
                    panelView ? GizmoExamples.Library["dispatch"].Layout : GizmoExamples.Library["dispatch"].Source,
                Layout = library || panelView ? null : sampleBoard,
                Panel = library || panelView ? "" : GizmoExamples.Library["dispatch"].Layout,
            };
            hub.Receive(initial);
            if (fixture == "gizmo-stations")
            {
                hub.OpenSection("stations", cards[0], initial);
                hub.Receive(new("stations")
                {
                    Token = request.Token,
                    Map = "Omega", Station = "Omega", Stations = ["Omega", "Packed", "Spectrum"],
                    Points =
                    [
                        new("Бар", -8.5f, 5.5f), new("Ботаника", -13.5f, -7.5f), new("Бриг", -48.5f, 25.5f),
                        new("Генератор гравитации", -53.5f, -12.5f), new("Инженерный отдел", -31.5f, -6.5f),
                        new("Приёмная карго", 15.5f, 18.5f), new("Криосон", 5.5f, -6.5f),
                        new("Кухня", -16.5f, 0.5f), new("Медотсек", -19.5f, -21.5f), new("Мостик", -2.5f, 31.5f),
                        new("Прибытие", -11.5f, -46.5f), new("Робототехника", 6.5f, -26.5f),
                        new("Служба безопасности", -32.5f, 23.5f), new("Суд", -18.5f, 16.5f),
                        new("Театр", 6.5f, 3.5f), new("Химия", -10.5f, -16.5f), new("Эвакуация", 52.5f, -2.5f),
                    ],
                });
            }
            if (fixture == "gizmo-featured")
            {
                hub.OpenSection("featured", cards[0], initial);
                hub.Receive(new("featured")
                {
                    Token = request.Token,
                    Curator = true,
                    Cards =
                    [
                        cards[0] with { Featured = true, Mine = false, Files = 1, Kinds = ",ui," },
                        cards[4] with { Featured = true, Mine = false },
                        cards[5] with { Featured = true, Mine = false, Files = 1, Kinds = ",board," },
                    ],
                    Files = [files[1]], Item = files[1], Text = GizmoExamples.Library["dispatch"].Layout,
                });
            }
            if (fixture is "gizmo-issues" or "gizmo-about")
                hub.OpenSection(fixture == "gizmo-issues" ? "issues" : "about", cards[0], initial);
            if (fixture == "gizmo-issues")
            {
                hub.Receive(new GizmoHubResult(request.Action)
                {
                    Token = request.Token, Cards = cards,
                    Issues =
                    [
                        new(3, "Двойной вызов в бар", "После двух нажатий в очереди появляются одинаковые заказы. Можно оставить один, пока машина в пути?", "Astra", "open", 1),
                        new(2, "Слишком тихий сигнал", "Из медотсека не слышно, что машина приехала.", "Nikki", "closed", 2),
                        new(1, "Добавить плату за проезд", "Предлагаю брать по пять кредитов за поездку.", "West", "rejected", 2),
                    ],
                });
            }
            return hub;
        }
        if (fixture is "gizmo-workshop" or "gizmo-codepage" or "gizmo-logic" or "gizmo-actors" or "gizmo-uipage" or "gizmo-mappage" or "gizmo-topmap" or "gizmo-sidepage")
        {
            var workshop = new GizmoWorkshop();
            workshop.State(new(false, default, [], "", "", [], false, false, false, default, false,
                false, "", true, [], [], 0, "", "", false), true);
            if (fixture == "gizmo-codepage")
                workshop.Begin(GizmoStudioExamples.Platforms, "orbit");
            if (fixture is "gizmo-logic" or "gizmo-actors")
            {
                workshop.Begin(GizmoStudioExamples.Blackout, "blackout");
                if (fixture == "gizmo-actors")
                    workshop.SelectSection(1);
            }
            if (fixture == "gizmo-uipage")
                workshop.Begin(GizmoStudioExamples.Snake, "snake", 1);
            if (fixture == "gizmo-mappage")
                workshop.Begin(GizmoArcadeLevel.RoomExample, "rooms", 2);
            if (fixture == "gizmo-topmap")
                workshop.Begin(GizmoStudioExamples.Factory, "copper", 2);
            if (fixture == "gizmo-sidepage")
                workshop.Begin(GizmoStudioExamples.Platforms, "orbit", 2);
            return workshop;
        }
        if (fixture == "gizmo-platformedit")
            return new GizmoMapWindow(GizmoStudioExamples.Platforms);
        if (fixture == "gizmo-rooms")
            return new GizmoMapWindow(GizmoArcadeLevel.RoomExample);
        if (fixture == "gizmo-hangaredit")
            return new GizmoMapWindow(GizmoArcadeLevel.Template(GizmoArcadeMap.Hangar, IoCManager.Resolve<IResourceCache>()));
        if (fixture == "gizmo-mapedit")
            return new GizmoMapWindow(GizmoStudioExamples.Sample);
        if (fixture == "gizmo-crew")
        {
            var people = new GizmoCrewWindow();
            people.Receive(new GizmoCrewMenu(1, [new(1, "Мария Соколова", "Врач")], []));
            return people;
        }
        if (fixture == "gizmo-config")
            return new Content.Client.DeadSpace.Gizmo.GizmoConfigWindow(new GizmoConfigSheet(1,
                [new("low", "number", "10", "10"), new("middle", "number", "40", "40"),
                    new("high", "number", "70", "70"), new("alarm", "bool", "1", "0")], ""));
        if (fixture is "gizmo-scouts" or "gizmo-factory" or "gizmo-platform" or "gizmo-blast" or "gizmo-firstroom" or "gizmo-scenario" or "gizmo-ian" or "gizmo-rescue" or "gizmo-picnic" or "gizmo-pairs" or "gizmo-snake" or "gizmo-sudoku" or "gizmo-dashboard")
        {
            var preview = FixtureWindow("Gizmo   /   LAB 07", new Vector2(1020, 705));
            var board = new GizmoGameBoard();
            preview.Contents.AddChild(board);
            var error = board.Play(fixture switch
            {
                "gizmo-rescue" or "gizmo-ian" => GizmoStudioExamples.Rescue,
                "gizmo-scouts" => GizmoStudioExamples.Scouts,
                "gizmo-factory" => GizmoStudioExamples.Factory,
                "gizmo-picnic" => GizmoStudioExamples.Picnic,
                "gizmo-pairs" => GizmoStudioExamples.Pairs,
                "gizmo-snake" => GizmoStudioExamples.Snake,
                "gizmo-sudoku" => GizmoStudioExamples.Sudoku,
                "gizmo-platform" or "gizmo-blast" => GizmoStudioExamples.Platforms,
                "gizmo-firstroom" => GizmoArcadeLevel.RoomExample,
                "gizmo-dashboard" => "loadmap \"E1M1\"\n:hud\n" + GizmoStudioExamples.Dashboard,
                _ => GizmoStudioExamples.Sample,
            });
            if (error.Length > 0)
                throw new InvalidOperationException(error);
            if (fixture == "gizmo-ian")
            {
                var demo = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Rescue));
                void Walk(int ticks, string input)
                {
                    for (var i = 0; i < ticks; i++)
                        demo.Advance(new HashSet<string> { input });
                }
                Walk(8, "up");
                Walk(4, "sl");
                Walk(8, "sr");
                Walk(1, "use");
                Walk(4, "sl");
                Walk(18, "up");
                board.Receive(new GizmoMatchView(0, 1, demo.Score, 0, false, false, [], [], demo.Snapshot()));
                board.Pause(true);
            }
            if (fixture == "gizmo-scouts")
            {
                var demo = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Scouts));
                var empty = new HashSet<string>();
                demo.BoardInput(0, "box", "2,3,5,7");
                demo.Advance(empty);
                demo.BoardInput(0, "go", "17,5");
                for (var i = 0; i < 29; i++)
                    demo.Advance(empty);
                board.Receive(new GizmoMatchView(0, 1, demo.Score, 0, false, false, [], [], demo.Snapshot()));
                board.Pause(true);
            }
            if (fixture == "gizmo-factory")
            {
                var demo = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Factory));
                demo.BoardInput(0, "add", "7,8");
                for (var i = 0; i < 55; i++)
                    demo.Advance(new HashSet<string>());
                board.Receive(new GizmoMatchView(0, 1, demo.Score, 0, false, false, [], [], demo.Snapshot()));
                board.Pause(true);
            }
            if (fixture == "gizmo-blast")
            {
                var demo = new GizmoArcadeGame(GizmoArcadeLevel.Compile(GizmoStudioExamples.Platforms));
                demo.Advance(new HashSet<string> { "act" });
                demo.Advance(new HashSet<string> { "up", "sr" });
                demo.Advance(new HashSet<string> { "sr" });
                board.Receive(new GizmoMatchView(0, 1, demo.Score, 0, false, false, [], [], demo.Snapshot()));
                board.Pause(true);
            }
            return preview;
        }
        if (fixture is "gizmo-arcade" or "gizmo-sprites" or "gizmo-help" or "gizmo-demo" or "gizmo-button" or "gizmo-make" or "gizmo-git" or "gizmo-files" or "gizmo-save" or "gizmo-layout" or "gizmo-save-help")
            return GizmoTerminalFixture(fixture);

        if (fixture is "gizmo-wall" or "gizmo-wall-size")
        {
            var tile = fixture == "gizmo-wall" ? 96 : 32;
            var wall = FixtureWindow($"GizmoUI   {tile} px", new Vector2(tile * 11 + 20, tile * 6 + 56));
            wall.Contents.AddChild(new GizmoWallFixture(tile));
            return wall;
        }
        if (fixture == "gizmo-game")
        {
            var game = new GizmoPanelWindow();
            game.Display(new GizmoMatchView(1, 1, 4, 12, false, false,
                [new GizmoFigure(46, 114, "hamster"), new GizmoFigure(88, 52, "apple")], []), default);
            return game;
        }

        if (fixture is "gizmo-dispatch" or "gizmo-batch" or "gizmo-pilot" or "gizmo-remote" or "gizmo-pda")
        {
            var sample = GizmoExamples.Library[fixture[6..]];
            var panelWindow = new GizmoPanelWindow();
            if (fixture == "gizmo-pda")
            {
                var rsi = IoCManager.Resolve<Robust.Client.ResourceManagement.IResourceCache>()
                    .GetResource<Robust.Client.ResourceManagement.RSIResource>(
                        new Robust.Shared.Utility.ResPath("/Textures/_DeadSpace/Objects/Gizmo/cases.rsi"));
                panelWindow.SetPreviewIcon("GizmoCaseController", rsi.RSI["controller"].Frame0);
            }
            panelWindow.Display(new GizmoPanelView(sample.Layout, "", new Dictionary<string, string>
            {
                ["ready"] = "1", ["area"] = "Грузовой", ["jobs"] = "Склад|Утилизация|Ангар",
                ["chosen"] = "Ангар", ["picked"] = "1", ["entry"] = "В работе / Склад",
                ["qty"] = "5", ["boxes"] = "12", ["total"] = "60", ["hint"] = "Итого 60 шт.",
                ["served"] = "23",
                ["order"] = "left",
                ["@owner"] = "1", ["$pilot"] = "1", ["count"] = "8", ["last"] = "Кликните по области управления",
            }, false, 1));
            return panelWindow;
        }

        if (fixture is "gizmo-panel" or "gizmo-med" or "gizmo-beacon")
        {
            var panel = new GizmoPanelWindow();
            var source = fixture == "gizmo-beacon" ? GizmoExamples.BeaconPanel : fixture == "gizmo-panel" ? """
                <screen theme="engineering" mode="shared">
                  <column>
                    <row>
                      <heading size="22" color="white">Грузовой отсек</heading>
                      <text value="{state}" size="18" color="green"/>
                    </row>
                    <row>
                      <text>ШАГОХОД 04</text>
                      <text>ПЛАТФОРМА 2</text>
                      <text>ЗАРЯД</text>
                    </row>
                    <row>
                      <text value="{task}" color="white" size="18"/>
                      <text value="{load}" color="white" size="18"/>
                      <text value="{battery}" color="green" size="18"/>
                    </row>
                    <progress value="{level}" max="100"/>
                    <text size="14">Маршрут</text>
                    <row>
                      <text value="{route}" size="18" color="white"/>
                      <button id="dock">На зарядку</button>
                    </row>
                    <row>
                      <button id="go" color="green">Отправить</button>
                      <button id="waitbot">Приостановить</button>
                      <button id="back">Вернуть на склад</button>
                    </row>
                  </column>
                </screen>
                """ : """
                <screen theme="medical" mode="shared">
                  <column>
                    <heading size="22" color="white">Медблок / приёмный покой</heading>
                    <row>
                      <text>НОСИЛКИ 01</text>
                      <text>НОСИЛКИ 02</text>
                      <text>ВЫЗОВОВ</text>
                    </row>
                    <row>
                      <text value="{first}" size="18" color="green"/>
                      <text value="{second}" size="18" color="gold"/>
                      <text value="{calls}" size="18" color="red"/>
                    </row>
                    <text size="16">Следующий вызов</text>
                    <text value="{where}" size="20" color="white"/>
                    <row>
                      <button id="accept" color="green">Отправить санитара</button>
                      <button id="dismiss">Снять вызов</button>
                    </row>
                    <text value="{message}" size="14"/>
                  </column>
                </screen>
                """;
            if (!GizmoLayout.TryParse(source, out _, out var line))
                throw new InvalidOperationException($"GizmoUI {line}");
            panel.Display(new GizmoPanelView(source, "", new Dictionary<string, string>
            {
                ["state"] = "В пути",
                ["lamps"] = "medical",
                ["sound"] = "security",
                ["task"] = "Доставка",
                ["load"] = "7 из 10 мест",
                ["battery"] = "78 %",
                ["level"] = "78",
                ["route"] = "Склад / Медблок",
                ["first"] = "Свободны",
                ["second"] = "В пути",
                ["calls"] = "2",
                ["where"] = "Инженерный отдел, мастерская",
                ["message"] = "Ожидает подтверждения оператора",
            }, false, 1));
            return panel;
        }

        if (fixture == "gizmo-blocks")
        {
            var window = FixtureWindow("Gizmo", new Vector2(1100, 620));
            var editor = new GizmoBlockEditor();
            editor.SetParts(new List<GizmoTerminalPartInfo>
            {
                new("arm1", "Arm", GizmoPartRole.Arm, true, false),
                new("belt1", "Conveyor", GizmoPartRole.Conveyor, true, false),
            }, false);
            editor.Load(GizmoBlocks.Serialize(new GizmoBlock[]
            {
                new() { Kind = GizmoBlockKind.Event, A = "start" },
                new() { Kind = GizmoBlockKind.Out, A = "arm1", B = "\"take\"", Depth = 1 },
                new() { Kind = GizmoBlockKind.Out, A = "belt1", B = "\"forward\"", Depth = 1 },
                new() { Kind = GizmoBlockKind.Write, A = "belt1", B = "face", C = "\"east\"", Depth = 1 },
            }));
            window.Contents.AddChild(editor);
            return window;
        }

        if (fixture == "gizmo-vim")
        {
            var window = FixtureWindow("Vim", new Vector2(700, 420));
            var editor = new GizmoCodeEdit();
            editor.SetText("on start\n  out arm1 \"east\"\nend\n\non rotated arm1\n  out arm1 \"take\"\nend\n\non grabbed arm1\n  out arm1 \"north\"\nend");
            window.Contents.AddChild(editor);
            return window;
        }

        var layout = new GizmoBoardLayout();
        layout.Parts.Add(new GizmoPlacedPart("Battery", "bat1", 2, 1));
        layout.Parts.Add(new GizmoPlacedPart("Processor", "cpu1", 2, 3));
        layout.Parts.Add(new GizmoPlacedPart("Arm", "arm1", 8, 4) { QuarterTurns = 2 });
        layout.Parts.Add(new GizmoPlacedPart("Conveyor", "belt1", 8, 7) { QuarterTurns = 2 });
        Wire(layout, (2, 3), (2, 0), (10, 0), (10, 7));
        Wire(layout, (3, 1), (9, 1), (9, 7));
        Wire(layout, (4, 1), (4, 3));
        Wire(layout, (4, 4), (8, 4));
        Wire(layout, (4, 5), (5, 5), (5, 7), (8, 7));
        var bench = new GizmoWorkbenchWindow();
        var stage = fixture == "gizmo-solder" ? GizmoBoardStage.Soldering : GizmoBoardStage.Drawn;
        bench.UpdateState(new GizmoWorkbenchBoundUserInterfaceState(true, 16, 12, 120, 8, stage, layout,
            new Dictionary<string, float>(), new Dictionary<string, int>
            {
                ["Battery"] = 1, ["Processor"] = 1, ["Arm"] = 2, ["Conveyor"] = 2,
                ["Light"] = 2, ["Button"] = 3, ["Presence"] = 1, ["Display"] = 1,
            }, true, 24));
        if (fixture == "gizmo-compare")
        {
            var next = layout.Clone();
            next.Parts.Add(new GizmoPlacedPart("Siren", "siren1", 8, 10) { QuarterTurns = 2 });
            Wire(next, (10, 7), (10, 10));
            Wire(next, (9, 7), (9, 10));
            Wire(next, (3, 5), (3, 10), (8, 10));
            return new GizmoInspectionWindow(next, layout, IoCManager.Resolve<IPrototypeManager>());
        }
        if (fixture == "gizmo-library")
        {
        }
        return bench;

        static void Wire(GizmoBoardLayout board, params (int X, int Y)[] path)
        {
            var (x, y) = path[0];
            for (var i = 1; i < path.Length; i++)
            {
                var (endX, endY) = path[i];
                while (x != endX || y != endY)
                {
                    var nextX = x + Math.Sign(endX - x);
                    var nextY = y + Math.Sign(endY - y);
                    board.Traces.Add(new GizmoTrace(0, x, y, nextX, nextY));
                    x = nextX;
                    y = nextY;
                }
            }
        }
    }

    private static GizmoTerminalWindow GizmoTerminalFixture(string fixture)
    {
        const string program = GizmoExamples.BeaconProgram;
        const string panel = GizmoExamples.BeaconPanel;
        var parts = new List<GizmoTerminalPartInfo>
        {
            new("button1", "Button", GizmoPartRole.Button, true, false),
            new("siren1", "Siren", GizmoPartRole.Automation, true, false),
            new("light1", "Light", GizmoPartRole.Light, true, false),
        };
        var machine = new GizmoTerminalComponent { Booted = true };
        var log = new List<string>();
        if (fixture == "gizmo-files")
        {
            log.Add("> help parts");
            log.AddRange(GizmoPartHelp.Shell("parts", parts, IoCManager.Resolve<IPrototypeManager>()));
            log.Add("> help save");
            log.AddRange(GizmoPartHelp.Shell("save", parts, IoCManager.Resolve<IPrototypeManager>()));
        }

        GizmoTerminalBoundUserInterfaceState State() => new(true, GizmoBoardStage.Soldered, parts, program, "", [],
            false, false, false, default, false, false, "", true, machine.Files.ConvertAll(file => file.Name), log,
            machine.LoadEpoch, machine.LoadedName, GizmoOs.Find(machine, machine.LoadedName), machine.LoadedGame)
        {
            Interface = panel,
        };
        var terminal = new GizmoTerminalWindow();
        terminal.UpdateState(State(), false);
        if (fixture is "gizmo-arcade" or "gizmo-sprites")
        {
            terminal.OnEditor(fixture == "gizmo-arcade" ? "map! E1M1" : "map!");
            terminal.OnEditor("run");
            if (fixture == "gizmo-sprites")
                terminal.OnEditor("sprites animals");
            return terminal;
        }
        if (fixture == "gizmo-make")
        {
            const string sample = "# import old\nimport math\non start\n  a = bonus(5) + @\nend\n\n:lib math\nfunction bonus(n)\n  return n * 2\nend\n:endlib";
            terminal.LoadHubFile(new("take") { Item = new("code", "test", 1, sample.Length), Text = sample });
            terminal.OnEditor("make");
            return terminal;
        }
        if (fixture == "gizmo-git")
        {
            terminal.GitCommand("git help");
            return terminal;
        }
        if (fixture == "gizmo-files")
            return terminal;

        terminal.OnEditor(fixture switch
        {
            "gizmo-help" => "help siren1",
            "gizmo-demo" => "help beacon-demo",
            "gizmo-button" => "help button1",
            "gizmo-save-help" => "help save",
            _ => fixture == "gizmo-layout" ? "ui" : "board",
        });
        return terminal;
    }

    private static DefaultWindow FixtureWindow(string title, Vector2 size)
    {
        return new DefaultWindow
        {
            Title = title,
            MinSize = size,
            SetSize = size,
        };
    }

    private static BoxContainer Vertical(int separation)
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = separation,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
    }

    private static BoxContainer Horizontal(int separation)
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = separation,
            HorizontalExpand = true,
        };
    }

    private static Label SectionLabel(string text)
    {
        return new Label
        {
            Text = text,
            StyleClasses = { DeadSpaceStyleClass.SectionTitle },
        };
    }

    private static Button MachineRecipeRow(string text, bool disabled)
    {
        var content = Horizontal(4);
        content.AddChild(new Label { Text = "▣", MinWidth = 24 });
        content.AddChild(new Label
        {
            Text = text,
            HorizontalExpand = true,
            ClipText = true,
        });

        return new Button
        {
            StyleClasses = { StyleClass.ButtonSquare },
            HorizontalExpand = true,
            Disabled = disabled,
            Children = { content },
        };
    }

    private static PanelContainer InsetList(params string[] rows)
    {
        var content = Vertical(3);
        content.Margin = new Thickness(5);
        foreach (var row in rows)
            content.AddChild(BareRow(row));

        return new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.Inset },
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = { content },
        };
    }

    private static ContainerButton BareRow(string text, string? pseudo = null)
    {
        var button = new FixtureContainerButton
        {
            HorizontalExpand = true,
            Children =
            {
                new Label
                {
                    Text = text,
                    Margin = new Thickness(7, 4),
                    ClipText = true,
                },
            },
        };
        if (pseudo != null)
            button.ForcePseudo(pseudo);
        return button;
    }

    private void OnPostDrawUiRoot(PostDrawUIRootEventArgs args)
    {
        if (_window == null || args.Root != _window.Root || _capturing)
            return;

        if (_layoutFrames++ == 0)
        {
            _window.RecenterWindow(new Vector2(0.5f, 0.5f));
            return;
        }

        // Let styles, fonts and nested XAML controls settle after the deferred recenter.
        if (_layoutFrames < 4)
            return;

        _capturing = true;
        _ui.OnPostDrawUIRoot -= OnPostDrawUiRoot;

        var crop = UIBox2i.FromDimensions(_window.GlobalPixelPosition, _window.PixelSize);
        var rootSize = _window.Root?.PixelSize ?? crop.Size;
        _shell?.WriteLine($"DS14_UI_RENDER_CROP pos={crop.TopLeft} size={crop.Size} root={rootSize}");

        // Clyde currently ignores a screenshot sub-region's offset and only applies its size.
        // Capture the whole framebuffer, then translate the UI-root rectangle and crop it here.
        _clyde.Screenshot(ScreenshotType.Final, image => SaveAndQuit(image, crop, rootSize));
    }

    private void SaveAndQuit<T>(Image<T> image, UIBox2i crop, Vector2i rootSize)
        where T : unmanaged, SixLabors.ImageSharp.PixelFormats.IPixel<T>
    {
        try
        {
            var scaleX = rootSize.X > 0 ? (float) image.Width / rootSize.X : 1f;
            var scaleY = rootSize.Y > 0 ? (float) image.Height / rootSize.Y : 1f;
            var left = Math.Clamp((int) MathF.Floor(crop.Left * scaleX), 0, image.Width - 1);
            var top = Math.Clamp((int) MathF.Floor(crop.Top * scaleY), 0, image.Height - 1);
            var right = Math.Clamp((int) MathF.Ceiling(crop.Right * scaleX), left + 1, image.Width);
            var bottom = Math.Clamp((int) MathF.Ceiling(crop.Bottom * scaleY), top + 1, image.Height);
            var rectangle = Rectangle.FromLTRB(left, top, right, bottom);

            _resourceManager.UserData.CreateDir(OutputDirectory);
            var path = OutputDirectory / $"{_outputName}.png";
            using var stream = _resourceManager.UserData.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
            using var cropped = image.Clone(context => context.Crop(rectangle));
            cropped.SaveAsPng(stream);
            _shell?.WriteLine(
                $"DS14_UI_RENDER_OK {path} {cropped.Width}x{cropped.Height} framebuffer={image.Width}x{image.Height}");
        }
        catch (Exception exception)
        {
            _shell?.WriteError($"DS14_UI_RENDER_FAILED {exception}");
        }
        finally
        {
            _window?.Close();
            _window = null;
            _gameController.Shutdown("DS14 UI render complete");
        }
    }

    private static string SanitizeFileName(string name)
    {
        var safe = new string(name.Select(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '-').ToArray());
        return string.IsNullOrWhiteSpace(safe) ? "fixture" : safe;
    }

    private sealed partial class FixtureContainerButton : ContainerButton
    {
        public void ForcePseudo(string pseudo)
        {
            SetOnlyStylePseudoClass(pseudo);
        }
    }
}

internal sealed partial class DeadSpaceUiFixtureWindow : DefaultWindow
{
    public DeadSpaceUiFixtureWindow(string fixture)
    {
        Title = $"DS14 UI fixture - {fixture}";
        MinSize = new Vector2(720, 520);
        SetSize = new Vector2(760, 620);

        Contents.AddChild(fixture switch
        {
            "palette" => CreatePaletteFixture(),
            "dropdowns" => CreateDropdownFixture(),
            "list-container" => CreateListFixture(),
            _ => throw new ArgumentOutOfRangeException(nameof(fixture)),
        });
    }

    private static Control CreatePaletteFixture()
    {
        var root = VerticalRoot();
        root.AddChild(Section("Surfaces"));

        var surfaces = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
        surfaces.AddChild(Surface("Surface", DeadSpaceStyleClass.Surface));
        surfaces.AddChild(Surface("Surface dark", DeadSpaceStyleClass.SurfaceDark));
        surfaces.AddChild(Surface("Inset", DeadSpaceStyleClass.Inset));
        root.AddChild(surfaces);

        root.AddChild(Section("Base button pseudo-states"));
        root.AddChild(StateRow(null));
        root.AddChild(Section("Action pseudo-states"));
        root.AddChild(StateRow(DeadSpaceStyleClass.Action));

        root.AddChild(Section("Top actions on section header"));
        var header = new PanelContainer
        {
            StyleClasses = { DeadSpaceStyleClass.SectionHeader },
            HorizontalExpand = true,
        };
        var headerActions = HorizontalRow();
        headerActions.Margin = new Thickness(8);
        headerActions.AddChild(Button("Статистика", DeadSpaceStyleClass.TopAction));
        headerActions.AddChild(Button("Правила", DeadSpaceStyleClass.TopAction));
        headerActions.AddChild(Button("Закрыть", DeadSpaceStyleClass.TopAction));
        header.AddChild(headerActions);
        root.AddChild(header);

        root.AddChild(Section("Semantic states"));
        var semantic = HorizontalRow();
        semantic.AddChild(Button("Accent", DeadSpaceStyleClass.ControlAccent));
        semantic.AddChild(Button("Positive", DeadSpaceStyleClass.ControlPositive));
        semantic.AddChild(Button("Warning", DeadSpaceStyleClass.ControlWarning));
        semantic.AddChild(Button("Negative", DeadSpaceStyleClass.ControlDanger));
        root.AddChild(semantic);

        return Scroll(root);
    }

    private static Control CreateDropdownFixture()
    {
        var root = VerticalRoot();
        root.AddChild(Section("Closed dropdown controls"));

        var option = new OptionButton { HorizontalExpand = true };
        option.AddItem("Long ru-RU option: инженер атмосферного отдела");
        option.AddItem("Second option");
        root.AddChild(option);

        var headed = new HeadedOptionButton { HorizontalExpand = true };
        headed.AddItem("Headed option - обычная строка");
        headed.AddItem("Headed option - длинная строка локализации");
        root.AddChild(headed);

        root.AddChild(Section("Popup row states (same global Button baseline)"));
        root.AddChild(StateRow(null));

        root.AddChild(Section("Input controls"));
        root.AddChild(new LineEdit
        {
            Text = "Обычное поле ввода",
            HorizontalExpand = true,
        });
        root.AddChild(new TextEdit
        {
            TextRope = new Rope.Leaf("Многострочное поле\nс длинной ru-RU локализацией без отдельного style class."),
            MinHeight = 100,
            HorizontalExpand = true,
        });

        root.AddChild(Section("Options rows (4 px vertical rhythm)"));
        var optionRow = new OptionDropDown { Title = "Тема HUD:" };
        optionRow.Button.AddItem("По умолчанию");
        root.AddChild(optionRow);
        root.AddChild(new OptionSlider { Title = "Громкость интерфейса:" });

        root.AddChild(Section("Checkbox values (same neutral row surface)"));
        var checkBoxes = HorizontalRow();
        checkBoxes.AddChild(new CheckBox
        {
            Text = "False - выключено",
            HorizontalExpand = true,
        });
        checkBoxes.AddChild(new CheckBox
        {
            Text = "True - включено",
            Pressed = true,
            HorizontalExpand = true,
        });
        root.AddChild(checkBoxes);
        return root;
    }

    private static Control CreateListFixture()
    {
        var root = VerticalRoot();
        root.AddChild(Section("ListContainer target rows"));
        root.AddChild(new Label
        {
            Text = "Эти строки используют настоящий ListContainerButton и не должны становиться белыми.",
        });

        var list = new ListContainer
        {
            MinHeight = 300,
            HorizontalExpand = true,
            VerticalExpand = true,
            GenerateItem = (data, button) =>
            {
                var entry = (FixtureListData) data;
                button.AddChild(new Label
                {
                    Text = entry.Text,
                    HorizontalExpand = true,
                });
                button.Disabled = entry.Disabled;
            },
        };
        list.PopulateList(
        [
            new FixtureListData("Цель выдачи: правая рука", false),
            new FixtureListData("Цель выдачи: левый карман", false),
            new FixtureListData("Недоступная строка", true),
            new FixtureListData("Очень длинная строка цели для проверки сжатия и clipping", false),
        ]);
        root.AddChild(list);
        return root;
    }

    private static BoxContainer VerticalRoot()
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            HorizontalExpand = true,
            VerticalExpand = true,
        };
    }

    private static BoxContainer HorizontalRow()
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
    }

    private static Label Section(string text)
    {
        return new Label
        {
            Text = text,
            StyleClasses = { DeadSpaceStyleClass.SectionTitle },
        };
    }

    private static PanelContainer Surface(string text, string styleClass)
    {
        return new PanelContainer
        {
            StyleClasses = { styleClass },
            HorizontalExpand = true,
            Children =
            {
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Vertical,
                    Children =
                    {
                        new Label { Text = text },
                        new Label { Text = "Aa Бб 0123", StyleClasses = { DeadSpaceStyleClass.Subtitle } },
                    },
                },
            },
        };
    }

    private static BoxContainer StateRow(string? styleClass)
    {
        var row = HorizontalRow();
        row.AddChild(Button("Normal", styleClass));
        row.AddChild(Button("Hovered", styleClass, ContainerButton.StylePseudoClassHover));
        row.AddChild(Button("Pressed", styleClass, ContainerButton.StylePseudoClassPressed));
        row.AddChild(Button("Disabled", styleClass, ContainerButton.StylePseudoClassDisabled));
        return row;
    }

    private static FixtureButton Button(string text, string? styleClass, string? pseudo = null)
    {
        var button = new FixtureButton
        {
            Text = text,
            HorizontalExpand = true,
        };
        if (styleClass != null)
            button.AddStyleClass(styleClass);
        if (pseudo != null)
            button.ForcePseudo(pseudo);
        return button;
    }

    private static ScrollContainer Scroll(Control child)
    {
        return new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = { child },
        };
    }

    private sealed partial class FixtureButton : Button
    {
        public void ForcePseudo(string pseudo)
        {
            SetOnlyStylePseudoClass(pseudo);
        }
    }

    private sealed record FixtureListData(string Text, bool Disabled) : ListData;
}

#endif
