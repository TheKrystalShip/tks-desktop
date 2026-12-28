using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using FluentAssertions;

using TheKrystalShip.Desktop.App;

using Xunit;

namespace Desktop.Tests;

/// <summary>The sign-in to OpenRouter, with the browser and the site played by the test.</summary>
public sealed class RouterSignInTests
{
    private sealed class Site(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        public string? Asked { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = $"{request.RequestUri} {await request.Content!.ReadAsStringAsync(cancellationToken)}";
            return new HttpResponseMessage(status) { Content = new StringContent(answer) };
        }
    }

    private static Dictionary<string, string> Of(string page) =>
        new Uri(page).Query[1..].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));

    [Fact]
    public async Task The_browser_brings_a_code_back_that_is_exchanged_for_a_key_with_the_proof()
    {
        using var asked = new RouterSignIn();
        var page = Of(asked.Page);
        asked.Page.Should().StartWith("https://openrouter.ai/auth?");
        using var site = new Site(HttpStatusCode.OK, """{"key":"sk-1","user_id":"u"}""");
        using var http = new HttpClient(site);
        using var browser = new HttpClient();

        var key = asked.KeyAsync(http, CancellationToken.None);
        var root = page["callback_url"].Replace("/signed-in", "", StringComparison.Ordinal);
        (await browser.GetAsync(root + "/favicon.ico")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await browser.GetAsync(page["callback_url"] + "?code=theirs&state=another")).StatusCode.Should().Be(HttpStatusCode.NotFound, "it answers no sign-in of ours");
        (await browser.GetStringAsync(page["callback_url"] + "?code=c1&state=" + page["state"])).Should().Contain("Signed in.");

        (await key).Should().Be("sk-1");
        site.Asked.Should().StartWith("https://openrouter.ai/api/v1/auth/keys {\"code\":\"c1\",\"code_verifier\":\"").And.EndWith("\",\"code_challenge_method\":\"S256\"}");
        var proof = site.Asked!.Split("\"code_verifier\":\"")[1].Split('"')[0];
        Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(proof))).TrimEnd('=').Replace('+', '-').Replace('/', '_').Should().Be(page["code_challenge"]);
    }

    [Fact]
    public async Task Refused_or_given_up_it_brings_no_key()
    {
        using var http = new HttpClient(new Site(HttpStatusCode.Forbidden, "{}"));
        using var browser = new HttpClient();
        using (var asked = new RouterSignIn())
        {
            var key = asked.KeyAsync(http, CancellationToken.None);
            await browser.GetAsync(Of(asked.Page)["callback_url"] + "?error=access_denied");
            (await key).Should().BeNull();
        }

        using var given = new RouterSignIn();
        using var up = new CancellationTokenSource();
        var waits = given.KeyAsync(http, up.Token);
        await up.CancelAsync();
        await FluentActions.Awaiting(() => waits).Should().ThrowAsync<OperationCanceledException>();
    }
}
