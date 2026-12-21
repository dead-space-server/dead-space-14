// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Genetics;

public sealed partial class GeneticsWindow
{
    private const int DnaTab = 0;
    private const int TransferTab = 1;
    private const int PatientTab = 2;
    private const int IncubatorTab = 3;

    private void InitializeWorkspace()
    {
        string[] labels = ["genetics-tab-biogenesis", "genetics-tab-transfer", "genetics-tab-patient", "genetics-tab-incubator"];
        var buttons = new GenomeDeckButton[labels.Length];
        for (var index = 0; index < labels.Length; index++)
        {
            var tab = index;
            var title = Loc.GetString(labels[index]);
            Views.SetTabTitle(index, title);
            var button = new GenomeDeckButton(GenomeConsoleSkin.MonitorBlue)
            {
                Text = title,
                ToggleMode = true,
                Pressed = index == Views.CurrentTab,
                HorizontalExpand = true,
                MinHeight = 32,
                Visible = tab != IncubatorTab && (!_covert || tab != PatientTab),
            };
            button.OnPressed += _ =>
            {
                Views.CurrentTab = tab;
                button.Pressed = true;
            };
            buttons[index] = button;
            WorkspaceRail.AddChild(button);
        }

        Views.OnTabChanged += active =>
        {
            for (var index = 0; index < buttons.Length; index++)
                buttons[index].Pressed = index == active;

            if (_state is { } state)
                DrawVoices(state);
            DrawSequenceEditor();
        };

        ResonanceButton.Visible = !_covert;
        Views.CurrentTab = DnaTab;
    }
}
