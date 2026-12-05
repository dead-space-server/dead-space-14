// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.DeadSpace.TTS;
using Content.Shared.Preferences;
using Content.Shared.DeadSpace.TTS;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class NttsSpeechRequestTest
{
    [TestCase("Привет… Ты здесь?! Да!")]
    [TestCase("Да, ... конечно?")]
    [TestCase("Тест & + <слово>")]
    [TestCase("Хахахаха! GPS 3.5")]
    [TestCase("Он забега́л к вам на кухню.")]
    public void RequestPreservesPlainText(string message)
    {
        using var request = NttsSpeechRequest.Create("https://example.invalid/tts?version=1", "test-token",
            "MiXeD + &", message);
        var query = request.RequestUri!.Query.TrimStart('?').Split('&')
            .Select(part => part.Split('=', 2))
            .ToDictionary(part => part[0], part => Uri.UnescapeDataString(part[1]));
        Assert.Multiple(() =>
        {
            Assert.That(request.Method, Is.EqualTo(HttpMethod.Get));
            Assert.That(request.Headers.Authorization!.Scheme, Is.EqualTo("Bearer"));
            Assert.That(request.Headers.Authorization.Parameter, Is.EqualTo("test-token"));
            Assert.That(request.Headers.UserAgent.ToString(), Is.EqualTo("DeadSpace14/1.0"));
            Assert.That(query["text"], Is.EqualTo(message));
            Assert.That(query["speaker"], Is.EqualTo("MiXeD + &"));
            Assert.That(query["ext"], Is.EqualTo("ogg"));
            Assert.That(query["version"], Is.EqualTo("1"));
        });
    }

    [TestCase("СБ,откройте шлюз! GPS показывает 3,5 км; кислород 98%.",
        "Эс Бэ. откройте шлюз! Джи Пи Эс показывает три целых пять десятых километра; кислород девяносто восемь процентов.")]
    [TestCase("Код 007, время 12:30, версия 2.1.9", "Код 007. время 12:30. версия 2.1.9")]
    [TestCase("Keep GPS online", "Keep GPS online.")]
    [TestCase("За́мок, зам+ок, температура +23°C", "За́мок. замок. температура плюс двадцать три градуса Цельсия.")]
    [TestCase(" \t...", "")]
    [TestCase("Да, конечно.", "Да. конечно.")]
    [TestCase("Distance 3,5, go.", "Distance 3,5. go.")]
    [TestCase("Да, ... осторожно!!", "Да, ... осторожно!!")]
    [TestCase("Откройте шлюз,", "Откройте шлюз.")]
    [TestCase("Шлюз.Закрыт!", "Шлюз. Закрыт!")]
    [TestCase("Шлюз\r\nЗакрыт!", "Шлюз. Закрыт!")]
    [TestCase("да😊нет", "да нет.")]
    [TestCase("[color=red]Тревога[/color]!", "Тревога!")]
    [TestCase("Код [007] и R2/D2", "Код 007 и R2/D2")]
    [TestCase("Он забега́л к вам на кухню.", "Он забега́л к вам на кухню.")]
    [TestCase("Он забег+ал к вам на кухню.", "Он забегал к вам на кухню.")]
    [TestCase("+окна", "окна.")]
    [TestCase("Это она́\nОна́", "Это она́. Она́.")]
    [TestCase("Сумма 12+30", "Сумма 12 плюс 30")]
    [TestCase("Temperature +23", "Temperature plus 23")]
    [TestCase("ь", "")]
    [TestCase("ь-ь--ь!", "")]
    [TestCase("Ждать ь-ь--ь у подъезда.", "Ждать у подъезда.")]
    [TestCase("Открой дверь-Ь-Ь!", "Открой дверь!")]
    [TestCase("Съешь Ъ ъ ещё булочку.", "Съешь ещё булочку.")]
    public void NttsPreparationProducesOnePlainText(string message, string expected)
    {
        Assert.That(NttsTextSanitizer.Prepare(message), Is.EqualTo(expected));
    }

    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.UnsupportedMediaType)]
    public void RejectedRequestIsSentOnce(HttpStatusCode status)
    {
        using var handler = new FixedResponseHandler(status);
        using var client = new HttpClient(handler);

        var error = Assert.ThrowsAsync<HttpRequestException>(() =>
            NttsSpeechSynthesis.RequestAsync(client, "https://example.invalid/tts", "token", "voice",
                "Шлюз. Экипаж возвращается…", CancellationToken.None));

        Assert.That(error!.StatusCode, Is.EqualTo(status));
        Assert.That(handler.Requests, Is.EqualTo(1));
    }

    [Test]
    public void SuccessfulHttpResponseMustContainAudio()
    {
        using var handler = new FixedResponseHandler(HttpStatusCode.OK);
        using var client = new HttpClient(handler);

        Assert.ThrowsAsync<InvalidDataException>(() =>
            NttsSpeechSynthesis.RequestAsync(client, "https://example.invalid/tts", "token", "voice",
                "Шлюз.", CancellationToken.None));

        Assert.That(handler.Requests, Is.EqualTo(1));
    }

    [Test]
    public void EditingProfilePreservesBothProviderSelections()
    {
        var original = new HumanoidCharacterProfile { Voice = "Eugene" }.WithTtsVoice(TTSVoices.Ntts, "NTTSKleiner");
        var renamed = original.WithName("Новое имя");
        var nttsChanged = renamed.WithTtsVoice(TTSVoices.Ntts, "NTTSPapich");
        var sileroChanged = nttsChanged.WithVoice("Noble");
        Assert.Multiple(() =>
        {
            Assert.That(renamed.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSKleiner"));
            Assert.That(nttsChanged.Voice, Is.EqualTo(original.Voice));
            Assert.That(sileroChanged.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSPapich"));
            Assert.That(original.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSKleiner"));
            Assert.That(original.MemberwiseEquals(original.WithTtsVoice(TTSVoices.Ntts, "NTTSPapich")), Is.False);
            Assert.That(original.MemberwiseEquals(original.WithVoice("Noble")), Is.False);
        });
    }

    private sealed class FixedResponseHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{}") });
        }
    }
}
