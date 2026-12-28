// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Stylesheets;
using Content.Client.DeadSpace.UserInterface.Hologram.Lobby;
using Content.Client.DeadSpace.UserInterface.Library;
using Content.Shared.Preferences;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.Lobby.UI;

/// <summary>
/// The "Dead Space" lobby: a big title over a readiness panel (character portrait, name and wanted job) and a large
/// panel with the lobby chat and, on a second tab, the server information, on an animated backdrop. It is only a
/// second arrangement of the same controls: while the style is active they are moved into <see cref="_classicLayout"/>, and put back exactly where they were when it is switched off, so everything the lobby
/// state and controllers do with them keeps working and nothing is lost.
/// </summary>
public sealed partial class LobbyGui
{
    private readonly ControlRelocator _classicMoved = new();
    private HologramLobbyBackground _classicBackground = default!;
    private BoxContainer _classicLayout = default!;
    private BoxContainer _classicBody = default!;
    private Label _classicPlayersCount = default!;
    private readonly Label _classicRoundNumber = HoloUi.Value();
    private readonly Label _classicMode = HoloUi.Value();
    private readonly Label _classicMap = HoloUi.Value();
    private readonly Label _classicRoundPlayers = HoloUi.Value();
    private readonly HoloPortraitCard _classicPortrait = new();

    // Slots of the hologram layout the existing controls move into.
    private BoxContainer _classicTop = default!;
    private BoxContainer _classicSubtitle = default!;
    private BoxContainer _classicPreviewRow = default!;
    private BoxContainer _classicCharacterActions = default!;
    private BoxContainer _classicStatus = default!;
    private BoxContainer _classicReady = default!;
    private BoxContainer _classicSecondary = default!;
    private BoxContainer _classicLeave = default!;
    private BoxContainer _classicServer = default!;
    private BoxContainer _classicSong = default!;
    private BoxContainer _classicNotice = default!;
    private BoxContainer _classicChat = default!;

    private bool _classicActive;
    private int _classicLastPlayers = -1;

    private void InitializeClassicLobby()
    {
        _classicBackground = new HologramLobbyBackground { Visible = false };
        AddChild(_classicBackground);
        SetAnchorPreset(_classicBackground, LayoutPreset.Wide);
        // Above the stock parallax and picture, under the interface.
        _classicBackground.SetPositionInParent(MainContainer.GetPositionInParent());

        BuildClassicLayout();
        MainContainer.AddChild(_classicLayout);

        // The portrait shows the same dummy as the stock preview, whenever that one changes.
        CharacterPreview.PreviewChanged += RefreshClassicCharacter;
    }

    /// <summary>Called every frame: follows the interface style and keeps the player count fresh.</summary>
    private void UpdateClassicLobby()
    {
        if (_classicActive)
        {
            var players = _hologramPlayers.PlayerCount;
            if (players != _classicLastPlayers)
            {
                _classicLastPlayers = players;
                _classicPlayersCount.Text = players.ToString();
            }
        }
    }

    /// <summary>Which arrangement is shown, the character editor and the hide-interface toggle included.</summary>
    private void UpdateClassicVisibility(bool art)
    {
        var setup = CharacterSetupState.Visible;
        _classicBackground.Visible = _classicActive && !art;
        _classicLayout.Visible = _classicActive && !setup;
        _classicBody.Visible = !ShowGUI.Pressed;
    }

    private void EnterClassicLayout()
    {
        // The toolbar keeps every link and admin button; vote popups stay under it.
        _classicMoved.Move(TopPanel, _classicTop);
        _classicMoved.Move(VoteContainer, _classicTop);
        _classicMoved.Move(StationTime, _classicSubtitle);

        // The stock preview (full figure and description) stays behind; the portrait takes its place.
        RefreshClassicCharacter();
        _classicMoved.Move(CharacterSetup, _classicCharacterActions, HoloUi.Compact);
        _classicMoved.Move(DonateButton, _classicCharacterActions, HoloUi.Compact);
        _classicMoved.Move(OptionsButton, _classicCharacterActions, HoloUi.Compact);

        _classicMoved.Move(StripeBack, _classicStatus, c => c.HorizontalAlignment = HAlignment.Stretch);

        _classicMoved.Move(ReadyButton, _classicReady);
        _classicMoved.Move(AshWalkerCancelButton, _classicReady, HoloUi.Compact);
        _classicMoved.Move(ObserveButton, _classicSecondary, c =>
        {
            HoloUi.Compact(c);
            c.HorizontalExpand = true;
        });
        _classicMoved.Move(CallVoteButton, _classicSecondary, c =>
        {
            HoloUi.Compact(c);
            c.HorizontalExpand = true;
        });
        _classicMoved.Move(LeaveButton, _classicLeave, HoloUi.Compact);

        // The playtime note concerns joining, so it sits by the ready button; the song goes under the title.
        _classicMoved.Move(PlaytimeComment, _classicNotice);
        _classicMoved.Move(LobbySong, _classicSong);

        _classicMoved.Move(Chat, _classicChat);
        ApplyHologramChat();
    }

    /// <summary>The round lines, filled from the same snapshot as the cabin layout.</summary>
    private void SetClassicRound(string number, string mode, string map, string players)
    {
        _classicRoundNumber.Text = number;
        _classicMode.Text = mode;
        _classicMap.Text = map;
        _classicRoundPlayers.Text = players;
    }

    private void LeaveClassicLayout()
    {
        ResetHologramChat();

        _classicMoved.Restore();
        _classicPortrait.SetEntity(null);
    }

    /// <summary>Portrait, name and the job the selected character wants most.</summary>
    private void RefreshClassicCharacter()
    {
        if (!_classicActive)
            return;

        _classicPortrait.SetEntity(CharacterPreview.PreviewDummy);

        if (_hologramPreferences.Preferences?.SelectedCharacter is not HumanoidCharacterProfile profile)
        {
            _classicPortrait.SetText(
                _hologramPreferences.ServerDataLoaded
                    ? string.Empty
                    : Loc.GetString("lobby-character-preview-panel-unloaded-preferences-label"),
                string.Empty);
            return;
        }

        _classicPortrait.SetText(profile.Name, HologramLobbyJob.TryGetTopJob(profile, _hologramPrototypes, out var job)
            ? job.LocalizedName
            : Loc.GetString("hologram-lobby-no-job"));
    }

    private void BuildClassicLayout()
    {
        _classicTop = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _classicSubtitle = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        _classicCharacterActions = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 10,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };
        _classicPreviewRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 18,
            Children =
            {
                // Portrait in a projected frame, the name and the wanted job under it.
                _classicPortrait,
                _classicCharacterActions,
            },
        };
        _classicStatus = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _classicReady = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 10,
        };
        _classicSecondary = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 10,
        };
        _classicLeave = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _classicServer = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
        _classicSong = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _classicNotice = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        _classicChat = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        _classicPlayersCount = HoloUi.Value();

        var title = HoloUi.BigTitle(Loc.GetString("hologram-lobby-title"));

        var ready = HoloUi.Panel(
            new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                SeparationOverride = 12,
                Children =
                {
                    _classicPreviewRow,
                    HoloUi.Divider(),
                    _classicStatus,
                    // The round, as in the cabin layout.
                    HoloUi.StatRow(Loc.GetString("hologram-lobby-round-number"), _classicRoundNumber),
                    HoloUi.StatRow(Loc.GetString("hologram-lobby-round-mode"), _classicMode),
                    HoloUi.StatRow(Loc.GetString("hologram-lobby-round-map"), _classicMap),
                    HoloUi.StatRow(Loc.GetString("hologram-lobby-round-players"), _classicRoundPlayers),
                    HoloUi.Divider(),
                    _classicNotice,
                    _classicReady,
                    _classicSecondary,
                    _classicLeave,
                },
            },
            Loc.GetString("hologram-lobby-ready-panel"));
        ready.MinWidth = 520;

        // The big panel: the lobby chat.
        var chat = HoloUi.Panel(HoloUi.Tabs(Loc.GetString("hologram-lobby-chat-panel"), _classicChat));
        // The same width as the chat of the cabin layout; the page shows between the columns.
        chat.MinWidth = HoloUi.SideWidth;
        chat.VerticalExpand = true;

        _classicBody = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            Children =
            {
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Vertical,
                    Margin = new Thickness(36, 22, 36, 22),
                    SeparationOverride = 6,
                    Children = { title, _classicSubtitle, _classicSong },
                },
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    HorizontalExpand = true,
                    VerticalExpand = true,
                    SeparationOverride = 36,
                    Margin = new Thickness(36, 0, 36, 24),
                    Children =
                    {
                        // On a short screen the column scrolls instead of squeezing its buttons together.
                        new ScrollContainer
                        {
                            HScrollEnabled = false,
                            VerticalExpand = true,
                            MinWidth = 536,
                            Children =
                            {
                                new BoxContainer
                                {
                                    Orientation = BoxContainer.LayoutOrientation.Vertical,
                                    VerticalExpand = true,
                                    HorizontalExpand = true,
                                    SeparationOverride = 16,
                                    Children = { ready },
                                },
                            },
                        },
                        new Control { HorizontalExpand = true },
                        chat,
                    },
                },
            },
        };

        _classicLayout = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalExpand = true,
            Visible = false,
            Children = { _classicTop, _classicBody },
        };
    }
}
