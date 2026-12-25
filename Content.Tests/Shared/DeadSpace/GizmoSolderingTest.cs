// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.UI;
using Moq;
using NUnit.Framework;
using Robust.Client.Graphics;
using Robust.Shared.Maths;

namespace Content.Tests.Shared.DeadSpace;

[TestFixture]
public sealed class GizmoSolderingTest
{
    [TestCase(-1, -1)]
    [TestCase(-2, 2)]
    [TestCase(3, -3)]
    [TestCase(4, 4)]
    public void MirroredIronKeepsTipOnPadAndRestoresTransform(int x, int y)
    {
        var texture = new Mock<Texture>(new Vector2i(32, 32)).Object;
        var handle = new Mock<DrawingHandleScreen>(texture) { CallBase = true };
        var previous = Matrix3x2.CreateScale(1.5f) * Matrix3x2.CreateTranslation(76, 43);
        handle.Setup(h => h.GetTransform()).Returns(previous);
        var tip = new Vector2(110, 97);

        PcbBoardControl.DrawIron(handle.Object, texture, tip, new Vector2(x, y));

        var draw = handle.Invocations.Single(i => i.Method.Name == nameof(DrawingHandleScreen.DrawTextureRectRegion));
        var rect = (UIBox2) draw.Arguments[1];
        Assert.That(rect.Size, Is.EqualTo(new Vector2(32, 32)));
        var transforms = handle.Invocations.Where(i => i.Method.Name == nameof(DrawingHandleScreen.SetTransform))
            .Select(i => (Matrix3x2) i.Arguments[0]).ToArray();
        Assert.That(transforms, Has.Length.EqualTo(2));
        Assert.That(Vector2.Transform(rect.TopLeft + new Vector2(24.5f, 10.5f), transforms[0]),
            Is.EqualTo(Vector2.Transform(tip, previous)));
        Assert.That(Vector2.TransformNormal(Vector2.One, transforms[0]),
            Is.EqualTo(Vector2.TransformNormal(new Vector2(x, y), previous)));
        Assert.That(transforms[1], Is.EqualTo(previous));
    }
}
