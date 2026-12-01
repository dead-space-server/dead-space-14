// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Corvax.TTS;
using Content.Shared.DeadSpace.TTS;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class SileroSpeechRequestTest
{
    [Test]
    public async Task SendsPlainTextAndReturnsTheAudioAsReceived()
    {
        const string text = "Забега́л на кухню? GPS показывает +23°C.";
        using var handler = new SileroHandler();
        using var client = new HttpClient(handler);

        var audio = await TTSManager.RequestSileroAsync(
            client, "https://example.invalid/tts", "token", "voice", text, CancellationToken.None);

        Assert.That(audio, Is.EqualTo(new byte[] { 1, 2, 3 }));
        using var body = JsonDocument.Parse(handler.Body);
        Assert.Multiple(() =>
        {
            Assert.That(body.RootElement.GetProperty("text").GetString(), Is.EqualTo(text));
            Assert.That(body.RootElement.GetProperty("speaker").GetString(), Is.EqualTo("voice"));
            Assert.That(body.RootElement.GetProperty("ssml").GetBoolean(), Is.False);
            Assert.That(body.RootElement.GetProperty("put_accent").GetBoolean(), Is.False);
            Assert.That(body.RootElement.GetProperty("put_yo").GetBoolean(), Is.False);
            Assert.That(body.RootElement.GetProperty("format").GetString(), Is.EqualTo("ogg"));
        });
    }

    [TestCase(TTSVoices.Silero, 1000, 300, false)]
    [TestCase(TTSVoices.Silero, 1000, 256, false)]
    [TestCase(TTSVoices.Ntts, 300, 300, false)]
    [TestCase(TTSVoices.Ntts, 301, 300, true)]
    [TestCase(TTSVoices.Ntts, 257, 256, true)]
    public void TextLimitAppliesOnlyToNtts(string provider, int length, int limit, bool expected)
    {
        Assert.That(TTSSystem.ExceedsSynthesisTextLimit(provider, new string('а', length), limit), Is.EqualTo(expected));
    }

    private sealed class SileroHandler : HttpMessageHandler
    {
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"results":[{"audio":"AQID"}]}"""),
            };
        }
    }
}
