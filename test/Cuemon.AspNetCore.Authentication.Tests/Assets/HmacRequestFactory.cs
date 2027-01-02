using System;
using System.Net.Http;
using System.Text;
using Cuemon.AspNetCore.Authentication.Hmac;
using Microsoft.Net.Http.Headers;

namespace Cuemon.AspNetCore.Authentication.Assets;

public static class HmacRequestFactory
{
    public static HttpRequestMessage CreateSignedPostRequest(
        string body,
        DateTimeOffset? date = null,
        string query = "?a=1",
        string scheme = HmacFields.Scheme,
        string path = "/echo",
        string clientId = "unit",
        string clientSecret = "secret")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"http://localhost{path}{query}")
        {
            Content = new StringContent(body, Encoding.UTF8)
        };
        request.Headers.Host = "localhost";
        request.Headers.Date = date ?? new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var header = new HmacAuthorizationHeaderBuilder(scheme)
            .AddFromRequest(request)
            .AddClientId(clientId)
            .AddClientSecret(clientSecret)
            .AddCredentialScope("scope")
            .Build();
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, header.ToString());
        return request;
    }
}
