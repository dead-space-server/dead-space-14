// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using ImageColor = SixLabors.ImageSharp.Color;

namespace Content.Server.DeadSpace.Captcha;

internal static class CaptchaImage
{
    public const int Length = 5;
    private const int Width = 300;
    private const int Height = 100;

    // Letters that look the same in Latin and Cyrillic, so nobody has to switch the keyboard layout.
    private const string Latin = "ABCEHKMPTXY";
    private const string Cyrillic = "АВСЕНКМРТХУ";

    private static readonly Lazy<FontFamily> Font = new(() =>
    {
        // Server packages omit the Fonts directory, but this font is embedded for the round end manifest.
        using var stream = typeof(CaptchaImage).Assembly.GetManifestResourceStream("NotoSansDisplay-Bold.ttf")!;
        return new FontCollection().Add(stream);
    });

    public static (string Answer, byte[] Png) Create()
    {
        // Cryptographic: bots must not be able to predict the answer.
        var answer = RandomNumberGenerator.GetString(Latin, Length);
        var random = Random.Shared;

        using var image = new Image<Rgb24>(Width, Height, new Rgb24(24, 26, 32));
        image.Mutate(context =>
        {
            for (var i = 0; i < 60; i++)
            {
                var spot = new RectangleF(random.Next(Width), random.Next(Height), random.Next(2, 6), random.Next(2, 6));
                context.Fill(RandomColor(random), spot);
            }

            const float cell = (Width - 30f) / Length;
            for (var i = 0; i < Length; i++)
            {
                var font = Font.Value.CreateFont(random.Next(46, 63));
                var center = new Vector2(15 + cell * (i + 0.5f) + random.Next(-6, 7), Height / 2f + random.Next(-12, 13));
                var rotation = new DrawingOptions
                {
                    Transform = Matrix3x2.CreateRotation(random.Next(-30, 31) * MathF.PI / 180f, center),
                };
                var text = new RichTextOptions(font)
                {
                    Origin = center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                context.DrawText(rotation, text, answer[i].ToString(), new SolidBrush(RandomColor(random)), null);
            }

            // Lines in the same colors as the letters, so they cannot be filtered out by color.
            for (var i = 0; i < 4; i++)
            {
                context.DrawLine(RandomColor(random), random.Next(2, 4),
                    new PointF(0, random.Next(Height)),
                    new PointF(random.Next(Width / 4, Width * 3 / 4), random.Next(Height)),
                    new PointF(Width, random.Next(Height)));
            }
        });

        using var png = new MemoryStream();
        image.SaveAsPng(png);
        return (answer, png.ToArray());
    }

    /// <summary>
    /// Compares what the player typed, in any case and in either keyboard layout.
    /// </summary>
    public static bool IsRight(string answer, string typed)
    {
        var letters = typed.Trim().ToUpperInvariant().ToCharArray();
        for (var i = 0; i < letters.Length; i++)
        {
            var index = Cyrillic.IndexOf(letters[i]);
            if (index >= 0)
                letters[i] = Latin[index];
        }

        return answer == new string(letters);
    }

    private static ImageColor RandomColor(Random random)
    {
        return new Rgb24((byte) random.Next(150, 256), (byte) random.Next(150, 256), (byte) random.Next(150, 256));
    }
}
