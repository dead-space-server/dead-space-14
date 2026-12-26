// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Linq;
using Content.Client.DeadSpace.Gizmo.UI;
using NUnit.Framework;
using Robust.Shared.Maths;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture, NonParallelizable]
public sealed class GizmoTermThemeTest
{
    private string _previous;

    [SetUp]
    public void SetUp() => _previous = GizmoTermTheme.Save();

    [TearDown]
    public void TearDown() => GizmoTermTheme.Restore(_previous);

    [Test]
    public void TextRemainsReadableAcrossThemesAndSwatches()
    {
        Assert.That(GizmoTermTheme.Presets.Count(p => GizmoTermTheme.Light(p.Background)), Is.GreaterThan(1));
        for (var preset = 0; preset < GizmoTermTheme.Presets.Length; preset++)
        {
            GizmoTermTheme.ApplyPreset(preset);
            for (var bg = -1; bg < GizmoTermTheme.SwatchCount; bg++)
            {
                GizmoTermTheme.Choose(GizmoInk.Background, bg);
                foreach (var ink in Enum.GetValues<GizmoInk>())
                {
                    if (ink == GizmoInk.Background)
                        continue;

                    for (var i = -1; i < GizmoTermTheme.SwatchCount; i++)
                    {
                        var color = GizmoTermTheme.Swatch(ink, i);
                        Check(color, GizmoTermTheme.Background);
                        Check(color, GizmoTermTheme.Wash);
                        Check(color, GizmoTermTheme.Selection);
                    }
                }
            }
        }

        static float Brightness(Color color)
        {
            var c = Color.FromSrgb(color);
            return 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B + 0.05f;
        }

        static void Check(Color text, Color surface)
        {
            var a = Brightness(text);
            var b = Brightness(surface);
            if (Math.Max(a, b) / Math.Min(a, b) < 4.5f)
                Assert.Fail($"{text.ToHexNoAlpha()} on {surface.ToHexNoAlpha()}");
        }
    }

    [Test]
    public void OversizedSettingsResetThemeAndOverrides()
    {
        GizmoTermTheme.ApplyPreset(0);
        var defaults = GizmoTermTheme.Save();
        GizmoTermTheme.ApplyPreset(1);
        GizmoTermTheme.Choose(GizmoInk.Text, 4);
        GizmoTermTheme.Restore(GizmoTermTheme.Save() + new string(',', 4096));
        Assert.That(GizmoTermTheme.Save(), Is.EqualTo(defaults));
    }

    [Test]
    public void CustomInkSurvivesReloadAndCanBeReset()
    {
        var paper = Array.FindIndex(GizmoTermTheme.Presets, p => p.Name == "paper");
        GizmoTermTheme.ApplyPreset(paper);
        var keyword = GizmoTermTheme.Get(GizmoInk.Keyword);
        var number = GizmoTermTheme.Get(GizmoInk.Numbers);
        GizmoTermTheme.Choose(GizmoInk.Keyword, 5);
        var chosen = GizmoTermTheme.Get(GizmoInk.Keyword);
        Assert.That(chosen, Is.Not.EqualTo(keyword));
        Assert.That(GizmoTermTheme.Get(GizmoInk.Numbers), Is.EqualTo(number));
        var settings = GizmoTermTheme.Save();
        GizmoTermTheme.ApplyPreset(0);
        GizmoTermTheme.Restore(settings);
        Assert.That(GizmoTermTheme.Active, Is.EqualTo(paper));
        Assert.That(GizmoTermTheme.Get(GizmoInk.Keyword), Is.EqualTo(chosen));
        GizmoTermTheme.Choose(GizmoInk.Keyword, -1);
        Assert.That(GizmoTermTheme.Get(GizmoInk.Keyword), Is.EqualTo(keyword));
        GizmoTermTheme.Restore("unknown,999,broken");
        Assert.That(GizmoTermTheme.Active, Is.Zero);
        Assert.That(GizmoTermTheme.Choice(GizmoInk.Background), Is.EqualTo(-1));
    }
}
