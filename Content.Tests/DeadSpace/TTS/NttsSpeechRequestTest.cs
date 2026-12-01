// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System;
using System.Linq;
using System.Net.Http;
using Content.Server.Corvax.TTS;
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
    public void RequestPreservesPlainText(string message)
    {
        using var request = NttsSpeechRequest.Create("https://example.invalid/tts?version=1", "test-token",
            "speaker + &", message);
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
            Assert.That(query["speaker"], Is.EqualTo("speaker + &"));
            Assert.That(query["ext"], Is.EqualTo("ogg"));
            Assert.That(query["version"], Is.EqualTo("1"));
        });
    }

    [Test]
    public void NttsPreparationExpandsCommonTermsWithoutSplittingCodesOrChangingEnglish()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TTSSystem.Sanitize("СБ,откройте шлюз! GPS показывает 3,5 км; кислород 98%.", TTSVoices.Ntts),
                Is.EqualTo("Эс Бэ, откройте шлюз! Джи Пи Эс показывает три целых пять десятых километра; кислород девяносто восемь процентов."));
            Assert.That(TTSSystem.Sanitize("Код 007, время 12:30, версия 2.1.9", TTSVoices.Ntts),
                Is.EqualTo("Код 007, время 12:30, версия 2.1.9"));
            Assert.That(TTSSystem.Sanitize("Keep GPS online", TTSVoices.Ntts), Is.EqualTo("Keep GPS online"));
            Assert.That(TTSSystem.Sanitize("За́мок, зам+ок, температура +23°C", TTSVoices.Ntts),
                Is.EqualTo("Замок, замок, температура плюс двадцать три градуса Цельсия"));
            Assert.That(TTSSystem.Sanitize(" \t...", TTSVoices.Ntts), Is.Empty);
        });
    }

    [Test]
    public void NttsPausesKeepShortRepliesTogetherAndPreferEllipses()
    {
        Assert.Multiple(() =>
        {
            Assert.That(NttsSpeechSynthesis.Split("Да, конечно."), Has.Count.EqualTo(1));
            Assert.That(NttsSpeechSynthesis.Split("Откройте внешний шлюз, ... экипаж возвращается на станцию!"),
                Is.EqualTo(new[]
                {
                    new NttsSpeechSynthesis.Part("Откройте внешний шлюз, ...", 0.65),
                    new NttsSpeechSynthesis.Part("экипаж возвращается на станцию!", 0),
                }));
            Assert.That(NttsSpeechSynthesis.Split("Откройте внешний шлюз, выведите шаттл на орбиту."),
                Is.EqualTo(new[]
                {
                    new NttsSpeechSynthesis.Part("Откройте внешний шлюз,", 0.2),
                    new NttsSpeechSynthesis.Part("выведите шаттл на орбиту.", 0),
                }));
        });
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
            Assert.That(renamed.TtsVoices[TTSVoices.Ntts], Is.EqualTo(original.TtsVoices[TTSVoices.Ntts]));
            Assert.That(nttsChanged.Voice, Is.EqualTo(original.Voice));
            Assert.That(sileroChanged.TtsVoices[TTSVoices.Ntts], Is.EqualTo(nttsChanged.TtsVoices[TTSVoices.Ntts]));
            Assert.That(original.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSKleiner"));
            Assert.That(original.MemberwiseEquals(original.WithTtsVoice(TTSVoices.Ntts, "NTTSPapich")), Is.False);
            Assert.That(original.MemberwiseEquals(original.WithVoice("Noble")), Is.False);
        });
    }
}
