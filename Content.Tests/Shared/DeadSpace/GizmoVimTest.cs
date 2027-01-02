// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Client.DeadSpace.Gizmo.UI;
using NUnit.Framework;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class GizmoVimTest
{
    [TestCase(false, 500, 8000)]
    [TestCase(true, 1600, 32000)]
    public void LimitsFollowEditorMode(bool game, int rows, int limit)
    {
        var buffer = new GizmoVimBuffer { Game = game };
        var line = new string('a', limit / rows - 1);
        var text = string.Join("\n", Enumerable.Repeat(line, rows)) + "x";
        Assert.That(text.Length, Is.EqualTo(limit));
        Assert.That(buffer.Load(text), Is.True);
        Assert.That(buffer.Load(text + "x"), Is.False);
        Assert.That(buffer.Load(new string('\n', rows)), Is.False);
        Assert.That(buffer.Load(new string('a', 201)), Is.False);
        Assert.That(buffer.Text, Is.EqualTo(text));
    }

    private static GizmoVimBuffer Run(string text, string keys)
    {
        var buffer = new GizmoVimBuffer();
        Assert.That(buffer.Load(text), Is.True);
        foreach (var key in keys)
        {
            if (key == '|')
                buffer.Escape();
            else
                buffer.Key(key);
        }
        return buffer;
    }

    [TestCase("one\ntwo\nthree", "2dd", "three")]
    [TestCase("one\ntwo\nthree", "dG", "")]
    [TestCase("one\ntwo\nthree", "Gdgg", "")]
    [TestCase("one\ntwo\nthree", "2GyyGp", "one\ntwo\nthree\ntwo")]
    [TestCase("one\ntwo\nthree", "Vjyp", "one\none\ntwo\ntwo\nthree")]
    [TestCase("one\ntwo\nthree", "Gdd", "one\ntwo")]
    [TestCase("one two", "wdaw", "one ")]
    [TestCase("one two", "cwnew|", "new two")]
    [TestCase("one two", "wciwnew|", "one new")]
    [TestCase("one two", "vex", " two")]
    [TestCase("one two", "ye$p", "one twoone")]
    [TestCase("one two", "2w0dw", "two")]
    [TestCase("one two", "2d3w", "")]
    [TestCase("one", "A two|u", "one")]
    [TestCase("one\n  two", "J", "one two")]
    [TestCase("one\ntwo", "Vj>", "  one\n  two")]
    [TestCase("  one", "otwo|", "  one\n  two")]
    [TestCase("one", "Otwo|", "two\none")]
    [TestCase("one", "3rZ", "ZZZ")]
    [TestCase("abc", "x.", "c")]
    [TestCase("one two", "ciwnew|w.", "new new")]
    [TestCase("a\nb", "A!|j.", "a!\nb!")]
    [TestCase("one", "ddp", "\none")]
    [TestCase("", "GggVdyyp", "\n")]
    public void NormalAndVisual(string text, string keys, string expected) =>
        Assert.That(Run(text, keys).Text, Is.EqualTo(expected));

    [Test]
    public void ReplacementSearchAndHistory()
    {
        var b = Run("one one\ntwo one", "");
        b.Find("one", false);
        Assert.That(b.Column, Is.EqualTo(4));
        b.Key('n');
        Assert.That(b.Row, Is.EqualTo(1));
        b.Key('N');
        Assert.That(b.Row, Is.EqualTo(0));
        b.Ex("%s/one/new/g");
        Assert.That(b.Text, Is.EqualTo("new new\ntwo new"));
        b.Key('u');
        Assert.That(b.Text, Is.EqualTo("one one\ntwo one"));
        b.Ex("redo");
        Assert.That(b.Text, Is.EqualTo("new new\ntwo new"));
        b.Ex("1");
        Assert.That(b.Row, Is.Zero);
    }

    [Test]
    public void PasteWikiExampleInInsertMode()
    {
        var buffer = Run("", "i");
        buffer.PasteExternal("on press button1\r\n  out light1 1\r\nend", true, 1);
        Assert.That(buffer.Text, Is.EqualTo("on press button1\n  out light1 1\nend"));
        buffer.PasteExternal("\nfire", true, 1);
        Assert.That(buffer.Text, Does.Not.Contain("fire"));
        buffer.Escape();
        buffer.Key('u');
        Assert.That(buffer.Text, Is.Empty);
    }

    [Test]
    public void PasteValidatesTheResult()
    {
        var b = Run("fi", "$");
        b.PasteExternal("re", false, 1);
        Assert.That(b.Text, Is.EqualTo("fi"));
        b.PasteExternal("next\r\n", false, 1);
        Assert.That(b.Text, Is.EqualTo("fi\nnext"));
        b.Key('u');
        Assert.That(b.Text, Is.EqualTo("fi"));
    }

    [Test]
    public void RestrictionsApplyToResultAndHistory()
    {
        var b = Run("fiXre", "llx");
        Assert.That(b.Text, Is.EqualTo("fiXre"));
        b.Ex("%s/X//g");
        Assert.That(b.Text, Is.EqualTo("fiXre"));
        b.CombatUnlocked = true;
        b.Ex("%s/X//g");
        Assert.That(b.Text, Is.EqualTo("fire"));
        b.Key('u');
        b.CombatUnlocked = false;
        b.Ex("redo");
        Assert.That(b.Text, Is.EqualTo("fiXre"));
        b.Type(new string('a', 201));
        Assert.That(b.Text, Is.EqualTo("fiXre"));
        b.Load("new file");
        b.Key('u');
        Assert.That(b.Text, Is.EqualTo("new file"));
    }
}
