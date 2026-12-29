// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWorkshop
{
    private BoxContainer _soundTools = default!;
    private TimeSpan _listenAt;

    private void BuildSounds(BoxContainer row)
    {
        var search = new LineEdit { PlaceHolder = L("sounds"), HorizontalExpand = true };
        var menu = new OptionButton { MinWidth = 155 };
        var gain = new LineEdit { Text = "80", MinWidth = 40, MaxWidth = 54, ToolTip = L("gain") };
        row.AddChild(search);
        row.AddChild(menu);
        row.AddChild(gain);
        GizmoAudioCatalog.Entry[] results = [];
        void Refresh()
        {
            var query = search.Text.Trim();
            results = GizmoAudioCatalog.Entries.Where(x =>
                x.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            menu.Clear();
            for (var i = 0; i < results.Length; i++)
                menu.AddItem(results[i].Id, i);
            if (results.Length > 0)
                menu.SelectId(0);
            else
                menu.AddItem(L("noaudio"), 0);
        }

        byte Volume() => byte.TryParse(gain.Text, out var value) && value <= 100 ? value : (byte) 80;
        menu.OnItemSelected += e => menu.SelectId(e.Id);
        search.OnTextChanged += _ => Refresh();
        Refresh();
        Key(row, "listen", () =>
        {
            var now = IoCManager.Resolve<IGameTiming>().RealTime;
            if (now < _listenAt || (uint) menu.SelectedId >= results.Length || Volume() == 0)
                return;
            _listenAt = now + TimeSpan.FromSeconds(0.25);
            IoCManager.Resolve<IEntityManager>().System<SharedAudioSystem>()
                .PlayGlobal(new SoundPathSpecifier(results[menu.SelectedId].Path), Filter.Local(), false,
                    AudioParams.Default.WithVolume(GizmoAudioCatalog.Decibels(Volume())));
        });
        Key(row, "insert", () =>
        {
            if ((uint) menu.SelectedId >= results.Length)
                return;
            if (_section is 1 or 2)
                SelectSection(0);
            _code.InsertAtCursor($"sound {results[menu.SelectedId].Id} {Volume()}\n");
        });
    }
}
