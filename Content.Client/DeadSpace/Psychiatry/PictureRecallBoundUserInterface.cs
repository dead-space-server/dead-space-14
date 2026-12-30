// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.IoC;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed class PictureRecallBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    internal PictureRecallWindow? Window { get; private set; }

    protected override void Open()
    {
        base.Open();
        Window ??= this.CreateWindow<PictureRecallWindow>();
        Window.Picture = EntMan.GetComponent<MemoryCardComponent>(Owner).Picture;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            Window = null;
    }
}

public sealed class PictureRecallWindow : GizmoLabWindow
{
    private readonly CardFace _face = new();
    internal byte Picture { set => _face.Picture = value; }
    internal byte Displayed => _face.Displayed;

    public PictureRecallWindow()
    {
        Title = Loc.GetString("ent-BaseMemoryCard");
        Resizable = false;
        MinSize = SetSize = new Vector2(268, 292);
        Contents.AddChild(_face);
    }

    private sealed class CardFace : Control
    {
        private readonly PsychiatryClientSystem _perception = IoCManager.Resolve<IEntityManager>().System<PsychiatryClientSystem>();
        private readonly SpriteSystem _sprites = IoCManager.Resolve<IEntityManager>().System<SpriteSystem>();
        private Texture? _texture;
        private byte? _loaded;
        public byte Picture;
        private (PictureRecall, byte)? _last;
        private byte _displayed;

        public byte Displayed
        {
            get
            {
                var current = _perception.LocalCardPerception();
                if (_last != (current, Picture))
                {
                    _last = (current, Picture);
                    _displayed = current.Show(Picture);
                }
                return _displayed;
            }
        }

        protected override void Draw(DrawingHandleScreen h)
        {
            var id = Displayed;
            if (id != _loaded)
            {
                _texture = _sprites.GetPrototypeIcon(PictureRecall.Pictures[id].Id).Default;
                _loaded = id;
            }

            var size = (Vector2) PixelSize;
            h.DrawRect(UIBox2.FromDimensions(Vector2.Zero, size), Color.FromHex("#F3EFDF"));
            var inset = new Vector2(6f * UIScale);
            h.DrawRect(UIBox2.FromDimensions(inset, size - inset * 2), Color.FromHex("#7C9699"), false);
            if (_texture == null)
                return;

            var scale = MathF.Max(1f, MathF.Floor(MathF.Min((size.X - 20) / _texture.Width, (size.Y - 20) / _texture.Height)));
            var extent = new Vector2(_texture.Width, _texture.Height) * scale;
            var pos = (size - extent) / 2;
            h.DrawTextureRect(_texture, UIBox2.FromDimensions(new Vector2(MathF.Floor(pos.X), MathF.Floor(pos.Y)), extent));
        }
    }
}
