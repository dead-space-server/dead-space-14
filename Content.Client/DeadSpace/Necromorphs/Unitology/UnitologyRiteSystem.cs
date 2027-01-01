// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Player;

namespace Content.Client.DeadSpace.Necromorphs.Unitology;

/// <summary>Shows the words of the rite: to the performer as a phrase to type, to everyone as a bubble that grows letter by letter.</summary>
public sealed partial class UnitologyRiteSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private readonly Dictionary<EntityUid, UnitologyRiteSpeechBubble> _bubbles = new();
    private UnitologyRitePanel? _panel;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UnitologyRiteComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<UnitologyRiteComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<UnitologyRiteComponent, LocalPlayerDetachedEvent>(OnDetached);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        ClosePanel();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        // The bubble must not fade while the performer looks for a letter.
        foreach (var bubble in _bubbles.Values)
        {
            bubble.KeepAlive();
        }
    }

    private void OnState(Entity<UnitologyRiteComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Owner != _player.LocalEntity)
        {
            ShowBubble(ent, ent.Comp.Typed);
            return;
        }

        // The performer sees their own letters at once, without waiting for the server.
        if (_panel?.Phrase != ent.Comp.Phrase)
            OpenPanel(ent);
    }

    private void OnShutdown(Entity<UnitologyRiteComponent> ent, ref ComponentShutdown args)
    {
        _bubbles.Remove(ent); // fades on its own from now on

        if (ent.Owner == _player.LocalEntity)
            ClosePanel();
    }

    private void OnDetached(Entity<UnitologyRiteComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        ClosePanel();
    }

    private void OpenPanel(Entity<UnitologyRiteComponent> ent)
    {
        ClosePanel();

        _panel = new UnitologyRitePanel(ent.Comp.Phrase, ent.Comp.Typed);
        _panel.LetterTyped += (letter, typed) =>
        {
            RaiseNetworkEvent(new UnitologyRiteLetterEvent(letter));
            ShowBubble(ent, typed);
        };

        _ui.WindowRoot.AddChild(_panel);
        LayoutContainer.SetAnchorPreset(_panel, LayoutContainer.LayoutPreset.Wide);
        _panel.Focus();
    }

    private void ClosePanel()
    {
        _panel?.Orphan();
        _panel = null;
    }

    private void ShowBubble(Entity<UnitologyRiteComponent> ent, int typed)
    {
        if (typed <= 0)
            return;

        var text = ent.Comp.Phrase[..Math.Min(typed, ent.Comp.Phrase.Length)];
        if (_bubbles.TryGetValue(ent, out var bubble))
        {
            bubble.SetText(text);
            return;
        }

        bubble = new UnitologyRiteSpeechBubble(ent.Comp.Speaker, text, ent);
        _ui.GetUIController<ChatUIController>().ShowSpeechBubble(ent, bubble);
        bubble.OnDied += (uid, _) =>
        {
            if (_bubbles.GetValueOrDefault(uid) == bubble)
                _bubbles.Remove(uid);
        };
        _bubbles[ent] = bubble;
    }
}
