// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.Net.Http;
using System.Net.Http.Headers;

namespace Content.Server.DeadSpace.TTS;

public static class NttsSpeechRequest
{
    public static HttpRequestMessage Create(string url, string token, string speaker, string text, string format = "ogg")
    {
        var separator = url.Contains('?') ? "&" : "?";
        var request = new HttpRequestMessage(HttpMethod.Get,
            $"{url}{separator}speaker={Uri.EscapeDataString(speaker)}&text={Uri.EscapeDataString(text)}&ext={Uri.EscapeDataString(format)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("DeadSpace14/1.0");
        return request;
    }
}
