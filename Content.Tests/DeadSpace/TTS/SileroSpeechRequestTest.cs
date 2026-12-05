// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Corvax.TTS;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class SileroSpeechRequestTest
{
    [Test]
    public async Task SendsSsmlAndReturnsTheAudioAsReceived()
    {
        const string message = "GPS 2";
        const string speaker = "nano_muscle_suit/crysis/ru";
        var text = TTSSystem.PrepareSileroText(message);
        Assert.That(text, Is.EqualTo("<speak><prosody rate=\"fast\">Джи Пи Эс два.</prosody></speak>"));
        using var handler = new SileroHandler();
        using var client = new HttpClient(handler);

        var audio = await TTSManager.RequestSileroAsync(
            client, "https://example.invalid/tts", "token", speaker, text!, CancellationToken.None);

        Assert.That(audio, Is.EqualTo(new byte[] { 1, 2, 3 }));
        using var body = JsonDocument.Parse(handler.Body);
        Assert.Multiple(() =>
        {
            Assert.That(body.RootElement.GetProperty("text").GetString(), Is.EqualTo(text));
            Assert.That(body.RootElement.GetProperty("speaker").GetString(), Is.EqualTo(speaker));
            Assert.That(body.RootElement.GetProperty("ssml").GetBoolean(), Is.True);
            Assert.That(body.RootElement.GetProperty("put_accent").GetBoolean(), Is.True);
            Assert.That(body.RootElement.GetProperty("put_yo").GetBoolean(), Is.False);
            Assert.That(body.RootElement.GetProperty("format").GetString(), Is.EqualTo("ogg"));
        });
    }

    [Test]
    public void WhisperUsesLowPitch()
    {
        Assert.That(TTSSystem.PrepareSileroText("Тише!", isWhisper: true),
            Is.EqualTo("<speak><prosody pitch=\"x-low\">Тише!</prosody></speak>"));
    }

    [TestCase(300, false)]
    [TestCase(301, true)]
    public void SpeechUsesTheDefaultTextLimit(int length, bool expected)
    {
        Assert.That(TTSSystem.ExceedsSynthesisTextLimit(new string('а', length)), Is.EqualTo(expected));
    }

    [TestCase(256, false)]
    [TestCase(257, true)]
    public void AnnouncementsUseTheConfiguredTextLimit(int length, bool expected)
    {
        Assert.That(TTSSystem.ExceedsSynthesisTextLimit(new string('а', length), 256), Is.EqualTo(expected));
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
