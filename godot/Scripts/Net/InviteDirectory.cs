using System;
using System.Net.Http;
using System.Threading.Tasks;
using Kunio.Game.Net.Client;

namespace Kunio.Client.Net;

internal static class InviteDirectory
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 512
    };

    internal static string CustomAddress { get; set; } = "";
    internal static Uri? Address => Parse(CustomAddress.Length == 0
        ? Environment.GetEnvironmentVariable("KUNIO_INVITES_URL") : CustomAddress);

    internal static Uri? Parse(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback)
            && uri.UserInfo == "" && uri.AbsolutePath == "/" && uri.Query == "" && uri.Fragment == "" ? uri : null;
    }

    internal static async Task<string?> Exchange(string value, bool publish)
    {
        if (Address is not { } address) return null;
        if (publish && (!RoomInvite.TryParse(value, out var offered) || offered is not { Ticket: true })) return null;
        if (!publish && InviteCode.Normalize(value) == null) return null;
        try
        {
            using var body = new StringContent(value);
            using var response = await Http.PostAsync(new Uri(address, publish ? "/v1/publish" : "/v1/resolve"), body);
            if (!response.IsSuccessStatusCode) return null;
            string result = await response.Content.ReadAsStringAsync();
            if (publish) return InviteCode.Normalize(result);
            return RoomInvite.TryParse(result, out var found) && found is { Ticket: true } ? result : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { return null; }
    }
}
