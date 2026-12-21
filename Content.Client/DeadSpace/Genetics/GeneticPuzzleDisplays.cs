// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using static Content.Client.DeadSpace.Genetics.GenomeConsoleSkin;

namespace Content.Client.DeadSpace.Genetics;

public sealed class FragmentDisplay : Control
{
    public FragmentAlignment Alignment;
    private static readonly Color Trace = Color.FromHex("#F7C071");

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var step = PixelSize.X / (float) FragmentAlignment.Columns;
        var unit = UIScale;
        if (step < 8 * unit)
            return;

        void Rect(float x, float y, float w, float h, Color color) =>
            handle.DrawRect(new UIBox2(MathF.Round(x), MathF.Round(y), MathF.Round(x + w), MathF.Round(y + h)), color);

        var height = PixelSize.Y / 3f;
        for (var row = 0; row < 3; row++)
        {
            var shift = row == 0 ? Alignment.Top : row == 2 ? Alignment.Bottom : 0;
            var top = row * height;
            var color = row == 1 ? MonitorBlue : Trace;
            Rect(0, top + unit, PixelSize.X, height - 2 * unit, row == 1 ? BlueSteelShadow : Cavity);
            var anchor = Alignment.Pattern % FragmentAlignment.Columns;
            for (var slot = 0; slot < FragmentAlignment.Columns; slot++)
            {
                var index = (slot - shift + FragmentAlignment.Columns) % FragmentAlignment.Columns;
                var center = (slot + 0.5f) * step;
                var level = (Alignment.Pattern >> (2 * index)) & 3;
                var size = height * (index == anchor ? 0.82f : 0.22f + level * 0.14f);
                var y = top + (height - size) / 2;
                Rect(center - unit, top + unit, unit * 2, height - 2 * unit, BlueSteel);
                if (index == anchor)
                {
                    Rect(center - 0.24f * step, y, step * 0.18f, size, color);
                    Rect(center + 0.06f * step, y, step * 0.18f, size, color);
                }
                else
                    Rect(center - step * 0.12f, y, step * 0.24f, size, color);
            }
        }
    }
}

public sealed class PlantStrandDisplay : Control
{
    private static readonly Color[] Colors =
    [
        Color.FromHex("#FFD592"), Color.FromHex("#85D1F8"),
        Color.FromHex("#88E3BA"), Color.FromHex("#D7AFF8"),
    ];

    private static readonly byte[][] Glyphs =
    [
        [14, 17, 17, 31, 17, 17, 17],
        [31, 4, 4, 4, 4, 4, 4],
        [14, 17, 16, 16, 16, 17, 14],
        [14, 17, 16, 23, 17, 17, 14],
    ];

    internal string Strand = string.Empty;
    internal string Preview = string.Empty;
    internal bool Choice;
    internal bool Rejected;
    internal int Mismatch = -1;

    public PlantStrandDisplay()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        if (Strand.Length != PlantProbe.Length || PixelSize.X <= 0 || PixelSize.Y <= 0)
            return;

        var step = MathF.Min(PixelSize.X / (float) PlantProbe.Length, (Choice ? 31 : 58) * UIScale);
        var left = (PixelSize.X - step * PlantProbe.Length) / 2f;
        var unit = MathF.Max(1f, MathF.Floor(MathF.Min(step / 11f, PixelSize.Y / (Choice ? 11f : 30f))));
        var half = MathF.Min(step * 0.43f, 6 * unit);
        void Rect(float x, float y, float w, float h, Color color) =>
            handle.DrawRect(new UIBox2(MathF.Round(x), MathF.Round(y), MathF.Round(x + w), MathF.Round(y + h)), color);

        void Letter(float x, float y, int index, bool marked)
        {
            var edge = marked ? GenomeTraceControl.Red : BlueSteel;
            Rect(x - half, y - 5.5f * unit, 2 * half, 11 * unit, edge);
            Rect(x - half + UIScale, y - 5.5f * unit + UIScale, 2 * (half - UIScale), 11 * unit - 2 * UIScale, Cavity);
            if (index < 0)
            {
                Rect(x - 2 * unit, y - unit / 2, 4 * unit, unit, Metal);
                return;
            }

            var color = Rejected ? Metal : Colors[index];
            for (var row = 0; row < 7; row++)
            for (var col = 0; col < 5; col++)
            {
                if ((Glyphs[index][row] & 1 << (4 - col)) != 0)
                    Rect(x + (col - 2.5f) * unit, y + (row - 3.5f) * unit, unit, unit, color);
            }
        }

        var middle = PixelSize.Y / 2f;
        if (!Choice)
            Rect(0, 0, PixelSize.X, PixelSize.Y, Cavity);
        for (var i = 0; i < PlantProbe.Length; i++)
        {
            var x = left + (i + 0.5f) * step;
            var index = PlantProbe.Bases.IndexOf(Strand[i]);
            if (Choice)
            {
                Letter(x, middle, index, false);
                continue;
            }

            var offset = 8 * unit;
            if (i < PlantProbe.Length - 1)
            {
                Rect(x, middle - offset, step, unit, BlueSteel);
                Rect(x, middle + offset, step, unit, BlueSteel);
            }
            Rect(x - 1.5f * unit, middle - 2.5f * unit, unit, 5 * unit, BlueSteelLight);
            Rect(x + 0.5f * unit, middle - 2.5f * unit, unit, 5 * unit, BlueSteelLight);
            Letter(x, middle - offset, index, i == Mismatch);
            Letter(x, middle + offset, Preview.Length == PlantProbe.Length ? PlantProbe.Bases.IndexOf(Preview[i]) : -1, false);
        }
    }
}
