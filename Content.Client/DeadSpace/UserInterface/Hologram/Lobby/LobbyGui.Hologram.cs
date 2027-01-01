// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.NewYear;
using Content.Shared.DeadSpace.NewYear;
using Robust.Client.ResourceManagement;
using Content.Client.DeadSpace.Stylesheets;
using Content.Client.DeadSpace.UserInterface.Hologram.Lobby;
using Content.Client.DeadSpace.UserInterface.Library;
using Content.Client.Lobby;
using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.Lobby;
using Content.Shared.Preferences;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Client.Lobby.UI;

/// <summary>
/// The "Dead Space" lobby, "shuttle cabin": the toolbar on top; on the left the round and readiness panel; on the right
/// the lobby chat with the server information on a second tab; between them the title and the cabin scene with the
/// player's character in a seat. It is only a second arrangement of the same controls: while the style is active they
/// are moved into <see cref="_hologramLayout"/>, and put back exactly where they were when it is switched off, so
/// everything the lobby state and controllers do with them keeps working and nothing is lost.
/// </summary>
public sealed partial class LobbyGui
{
    [Dependency] private IPlayerManager _hologramPlayers = default!;
    [Dependency] private IClientPreferencesManager _hologramPreferences = default!;
    [Dependency] private IPrototypeManager _hologramPrototypes = default!;
    [Dependency] private IEntityManager _hologramEntities = default!;
    [Dependency] private IConfigurationManager _hologramCfg = default!;

    private readonly ControlRelocator _hologramMoved = new();
    private HoloPage _hologramPage = default!;
    private BoxContainer _hologramLayout = default!;
    private BoxContainer _hologramBody = default!;
    private HoloCharacterStage _hologramStage = default!;
    private HologramLobbyArt _hologramArt = default!;

    private Label _hologramRoundNumber = default!;
    private Label _hologramMode = default!;
    private Label _hologramMap = default!;
    private Label _hologramPlayersValue = default!;
    private Label _hologramCharacter = default!;

    // Slots of the hologram layout the existing controls move into.
    private BoxContainer _hologramTop = default!;
    private BoxContainer _hologramRoundExtra = default!;
    private BoxContainer _hologramStatus = default!;
    private BoxContainer _hologramNotice = default!;
    private BoxContainer _hologramReady = default!;
    private BoxContainer _hologramSecondary = default!;
    private BoxContainer _hologramActions = default!;
    private BoxContainer _hologramChat = default!;

    private NewYearBackdrop? _newYearSky;
    private Label? _newYearGreeting;
    private bool _newYearActive;
    private bool _hologramActive;
    private LobbyCrowdSnapshotEvent? _hologramShownSnapshot;
    private bool _hologramRoundShown;
    private string? _hologramShownStart;
    private int _hologramShownPlayers = -1;

    private void InitializeHologram()
    {
        // A flat page in the projection's darkest tone: the cabin fades into exactly this colour.
        _hologramPage = new HoloPage { Visible = false };
        AddChild(_hologramPage);
        SetAnchorPreset(_hologramPage, LayoutPreset.Wide);
        _hologramPage.SetPositionInParent(MainContainer.GetPositionInParent());

        // The classic layout shows the lobby background setting: the projected parallax, or the lobby arts.
        _hologramArt = new HologramLobbyArt { Visible = false };
        AddChild(_hologramArt);
        SetAnchorPreset(_hologramArt, LayoutPreset.Wide);
        _hologramArt.SetPositionInParent(MainContainer.GetPositionInParent());

        BuildHologramLayout();
        MainContainer.AddChild(_hologramLayout);
        InitializeClassicLobby();
        _newYearGreeting = new Label
        {
            Text = Loc.GetString("new-year-lobby-hello"),
            FontColorOverride = Color.FromHex("#F7CE91"),
            Margin = new Thickness(0, 0, 12, 0),
            Visible = false,
            MouseFilter = MouseFilterMode.Ignore,
        };
        _classicSubtitle.AddChild(_newYearGreeting);

        StationTime.AddStyleClass(HologramLobbyStyleClass.Caption);

        // The seated character is the same doll as the stock preview, whenever that one changes.
        CharacterPreview.PreviewChanged += RefreshHologramCharacter;

        UpdateHologram();
    }

    /// <summary>Called every frame: follows the interface style and keeps the round lines fresh.</summary>
    private void UpdateHologram()
    {
        // Two layouts, the shuttle cabin and the classic hologram, move the same controls: whichever goes away is
        // left first, then the other is entered.
        var cabinLobby = _hologramCfg.GetCVar(CCCCVars.HologramLobbyCabin);
        var cabin = DeadSpaceStylePalette.Hologram && cabinLobby;
        var classic = DeadSpaceStylePalette.Hologram && !cabinLobby;

        if (!cabin && _hologramActive)
        {
            _hologramActive = false;
            LeaveHologramLayout();
        }

        if (!classic && _classicActive)
        {
            _classicActive = false;
            LeaveClassicLayout();
        }

        if (cabin && !_hologramActive)
        {
            _hologramActive = true;
            EnterHologramLayout();
        }

        if (classic && !_classicActive)
        {
            _classicActive = true;
            EnterClassicLayout();
        }

        UpdateHologramVisibility();

        if (_hologramActive || _classicActive)
            RefreshHologramRound();

        if (_classicActive)
            UpdateClassicLobby();
    }

    /// <summary>Which arrangement is shown, the character editor and the hide-interface toggle included.</summary>
    private void UpdateHologramVisibility()
    {
        var setup = CharacterSetupState.Visible;
        var festive = _hologramCfg.GetCVar(NewYearDisplay.Active);
        if (_newYearActive != festive)
        {
            _newYearActive = festive;
            RoundStartTitle.Text = Loc.GetString(festive ? "new-year-lobby-title" : "lobby-state-round-start-title");
            if (_newYearGreeting != null)
                _newYearGreeting.Visible = festive;

            if (festive && _newYearSky == null)
            {
                _newYearSky = new NewYearBackdrop(_hologramCfg, IoCManager.Resolve<IResourceCache>(), false);
                AddChild(_newYearSky);
                SetAnchorPreset(_newYearSky, LayoutPreset.Wide);
                _newYearSky.SetPositionInParent(MainContainer.GetPositionInParent());
            }
        }

        if (_newYearSky != null)
            _newYearSky.Visible = festive && !setup && !ShowGUI.Pressed;

        var art = _hologramCfg.GetCVar(CCCCVars.Background) == nameof(BackgroundType.Image);
        _hologramPage.Visible = _hologramActive;
        _hologramArt.Visible = _classicActive && art;
        _hologramLayout.Visible = _hologramActive && !setup;
        _hologramBody.Visible = !ShowGUI.Pressed;
        UpdateClassicVisibility(art);
        // No server logo on the toolbar in the "Dead Space" lobby.
        LobbyLogo.Visible = !(_hologramActive || _classicActive);

        if (_hologramActive || _classicActive)
            SplitContainer.Visible = false;
        else
            SplitContainer.Visible = !setup;
    }

    private void EnterHologramLayout()
    {
        // The toolbar keeps every link and admin button; vote popups stay under it.
        _hologramMoved.Move(TopPanel, _hologramTop);
        _hologramMoved.Move(VoteContainer, _hologramTop);

        _hologramMoved.Move(StationTime, _hologramRoundExtra);
        _hologramMoved.Move(LobbySong, _hologramRoundExtra);

        _hologramMoved.Move(StripeBack, _hologramStatus, c => c.HorizontalAlignment = HAlignment.Stretch);
        // The playtime note concerns joining, so it sits by the ready button.
        _hologramMoved.Move(PlaytimeComment, _hologramNotice);

        _hologramMoved.Move(ReadyButton, _hologramReady);
        _hologramMoved.Move(AshWalkerCancelButton, _hologramReady, HoloUi.Compact);
        _hologramMoved.Move(ObserveButton, _hologramSecondary, c =>
        {
            HoloUi.Compact(c);
            c.HorizontalExpand = true;
        });
        _hologramMoved.Move(CallVoteButton, _hologramSecondary, c =>
        {
            HoloUi.Compact(c);
            c.HorizontalExpand = true;
        });
        _hologramMoved.Move(CharacterSetup, _hologramActions, HoloUi.Compact);
        _hologramMoved.Move(DonateButton, _hologramActions, HoloUi.Compact);
        _hologramMoved.Move(OptionsButton, _hologramActions, HoloUi.Compact);
        _hologramMoved.Move(LeaveButton, _hologramActions, HoloUi.Compact);

        _hologramMoved.Move(Chat, _hologramChat);
        ApplyHologramChat();

        _hologramShownSnapshot = null;
        _hologramRoundShown = false;
        _hologramShownStart = null;
        _hologramShownPlayers = -1;
        RefreshHologramCharacter();
        _hologramStage.Refresh();
    }

    private void LeaveHologramLayout()
    {
        ResetHologramChat();
        LobbyLogo.Visible = true;

        _hologramMoved.Restore();
        _hologramStage.Release();
    }

    /// <summary>
    /// The chat already sits in a projected panel in both layouts: no frame of its own, the messages set off on a
    /// darker inset.
    /// </summary>
    private void ApplyHologramChat()
    {
        Chat.ChatWindowPanel.PanelOverride = new StyleBoxEmpty
        {
            ContentMarginLeftOverride = 8,
            ContentMarginRightOverride = 8,
            ContentMarginTopOverride = 6,
            ContentMarginBottomOverride = 8,
        };
        var inset = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#02090F").WithAlpha(0.9f),
            BorderColor = DeadSpaceStylePalette.BorderControl,
            BorderThickness = new Thickness(1),
        };
        inset.SetContentMarginOverride(StyleBox.Margin.All, 6);
        Chat.SetOutputBackground(inset);
    }

    private void ResetHologramChat()
    {
        Chat.ChatWindowPanel.PanelOverride = null;
        Chat.SetOutputBackground(null);
    }

    /// <summary>The seated character, and the name with the job they want most.</summary>
    private void RefreshHologramCharacter()
    {
        if (!_hologramActive)
            return;

        _hologramStage.SetCharacter(CharacterPreview.PreviewDummy);

        if (_hologramPreferences.Preferences?.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _hologramCharacter.Text = _hologramPreferences.ServerDataLoaded
                ? string.Empty
                : Loc.GetString("lobby-character-preview-panel-unloaded-preferences-label");
            return;
        }

        var job = LobbyTopJob.TryGet(profile, _hologramPrototypes, out var top)
            ? top.LocalizedName
            : Loc.GetString("hologram-lobby-no-job");
        _hologramCharacter.Text = Loc.GetString("hologram-lobby-character", ("name", profile.Name), ("job", job));
    }

    /// <summary>Round lines from the server's lobby snapshot, and the arrival line under the title.</summary>
    private void RefreshHologramRound()
    {
        var snapshot = _hologramEntities.System<HologramLobbyCrowdSystem>().Latest;
        var start = StartTime.Text;
        var players = _hologramPlayers.PlayerCount;

        if (_hologramRoundShown
            && ReferenceEquals(snapshot, _hologramShownSnapshot)
            && start == _hologramShownStart
            && (snapshot != null || players == _hologramShownPlayers))
        {
            return;
        }

        _hologramRoundShown = true;
        _hologramShownSnapshot = snapshot;
        _hologramShownStart = start;
        _hologramShownPlayers = players;

        var unknown = Loc.GetString("hologram-lobby-unknown");
        _hologramRoundNumber.Text = snapshot is { RoundId: > 0 } ? $"#{snapshot.RoundId}" : unknown;
        _hologramMode.Text = snapshot?.Mode ?? unknown;
        _hologramMap.Text = snapshot?.Map ?? unknown;
        _hologramPlayersValue.Text = snapshot != null
            ? Loc.GetString("hologram-lobby-players-ready", ("players", snapshot.PlayerCount), ("ready", snapshot.ReadyCount))
            : players.ToString();
        SetClassicRound(_hologramRoundNumber.Text, _hologramMode.Text, _hologramMap.Text, _hologramPlayersValue.Text);

    }

    private void BuildHologramLayout()
    {
        _hologramTop = HoloUi.Column();
        _hologramRoundExtra = HoloUi.Column(6);
        _hologramStatus = HoloUi.Column();
        _hologramNotice = HoloUi.Column();
        _hologramReady = HoloUi.Column(10);
        _hologramSecondary = HoloUi.Row(10);
        _hologramActions = HoloUi.Column(10);
        _hologramChat = HoloUi.Column();
        _hologramChat.HorizontalExpand = true;
        _hologramChat.VerticalExpand = true;

        _hologramRoundNumber = HoloUi.Value();
        _hologramMode = HoloUi.Value();
        _hologramMap = HoloUi.Value();
        _hologramPlayersValue = HoloUi.Value();
        _hologramCharacter = HoloUi.CenteredLine(HologramLobbyStyleClass.CharacterName);

        // Left: the round, then readiness.
        var leftColumn = HoloUi.Column(HoloUi.PanelSeparation);
        leftColumn.AddChild(HoloUi.Header(Loc.GetString("hologram-lobby-round-panel")));
        leftColumn.AddChild(HoloUi.StatRow(Loc.GetString("hologram-lobby-round-number"), _hologramRoundNumber));
        leftColumn.AddChild(HoloUi.StatRow(Loc.GetString("hologram-lobby-round-mode"), _hologramMode));
        leftColumn.AddChild(HoloUi.StatRow(Loc.GetString("hologram-lobby-round-map"), _hologramMap));
        leftColumn.AddChild(HoloUi.StatRow(Loc.GetString("hologram-lobby-round-players"), _hologramPlayersValue));
        leftColumn.AddChild(_hologramRoundExtra);
        leftColumn.AddChild(HoloUi.Header(Loc.GetString("hologram-lobby-ready-panel")));
        leftColumn.AddChild(_hologramStatus);
        leftColumn.AddChild(_hologramCharacter);
        leftColumn.AddChild(_hologramNotice);
        leftColumn.AddChild(_hologramReady);
        leftColumn.AddChild(_hologramSecondary);
        leftColumn.AddChild(_hologramActions);
        var left = HoloUi.Panel(leftColumn);
        left.MinWidth = HoloUi.SideWidth;
        left.VerticalExpand = true;

        // Right: the lobby chat.
        var right = HoloUi.Panel(HoloUi.Tabs(Loc.GetString("hologram-lobby-chat-panel"), _hologramChat));
        right.MinWidth = HoloUi.SideWidth;
        right.VerticalExpand = true;

        // Centre: the title and the cabin, the focus of the page.
        _hologramStage = new HoloCharacterStage(Loc.GetString("hologram-lobby-title"));

        _hologramBody = HoloUi.Row(12);
        _hologramBody.HorizontalExpand = true;
        _hologramBody.VerticalExpand = true;
        _hologramBody.Margin = new Thickness(12, 14, 12, 12);
        _hologramBody.AddChild(left);
        _hologramBody.AddChild(_hologramStage);
        _hologramBody.AddChild(right);

        _hologramLayout = HoloUi.Column();
        _hologramLayout.HorizontalExpand = true;
        _hologramLayout.VerticalExpand = true;
        _hologramLayout.Visible = false;
        _hologramLayout.AddChild(_hologramTop);
        _hologramLayout.AddChild(_hologramBody);
    }
}
