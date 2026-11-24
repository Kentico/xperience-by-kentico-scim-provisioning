#nullable enable

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace MockIdp;

/// <summary>
/// Sends raw SCIM requests the way the configured profile does (URL encoding, headers, Entra's
/// ?aadOptscim062020 flag) and records every exchange in the <see cref="ExchangeLog"/>.
/// </summary>
public sealed class ScimClient(HttpClient http, ExchangeLog log)
{
    private const int MaxErrorTextLength = 2000;

    public async Task<ScimExchange> SendAsync(MockIdpConfig config, HttpMethod method, string path, JsonNode? body, IReadOnlyList<(string Name, string Value)>? query = null)
    {
        var profile = config.Profile ?? Profiles.Okta;
        var exchange = new ScimExchange
        {
            Time = DateTimeOffset.UtcNow,
            Profile = profile,
            Method = method.Method,
            RequestBody = body?.DeepClone(),
        };

        if (string.IsNullOrWhiteSpace(config.ScimBaseUrl))
        {
            exchange.Url = path;
            exchange.Error = "No SCIM base URL configured (PUT /api/config).";
            log.Add(exchange);
            return exchange;
        }

        exchange.Url = BuildUrl(config, path, query);

        using var request = new HttpRequestMessage(method, exchange.Url);
        request.Headers.Accept.ParseAdd("application/scim+json");
        request.Headers.UserAgent.ParseAdd($"MockIdp/1.0 ({profile})");
        if (!string.IsNullOrEmpty(config.Token))
        {
            // Okta "HTTP Header" auth and Entra "Secret Token" both send a bearer token
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.Token);
        }
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8);
            // Okta adds a charset; Entra sends the bare SCIM media type
            request.Content.Headers.ContentType = profile == Profiles.Okta
                ? MediaTypeHeaderValue.Parse("application/scim+json; charset=utf-8")
                : MediaTypeHeaderValue.Parse("application/scim+json");
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var response = await http.SendAsync(request);
            exchange.Status = (int)response.StatusCode;
            var text = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    exchange.ResponseBody = JsonNode.Parse(text);
                }
                catch (System.Text.Json.JsonException)
                {
                    exchange.Error = "Non-JSON response: " + Truncate(text);
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            exchange.Error = ex.Message;
        }
        exchange.DurationMs = stopwatch.ElapsedMilliseconds;

        log.Add(exchange);
        return exchange;
    }

    private static string BuildUrl(MockIdpConfig config, string path, IReadOnlyList<(string Name, string Value)>? query)
    {
        var isEntra = config.Profile == Profiles.Entra;
        var parts = new List<string>();
        foreach (var (name, value) in query ?? [])
        {
            var encoded = Uri.EscapeDataString(value);
            // Okta percent-encodes spaces (%20); Entra form-encodes them (+)
            parts.Add($"{name}={(isEntra ? encoded.Replace("%20", "+") : encoded)}");
        }
        if (isEntra && config.AadOptscim062020)
        {
            parts.Add("aadOptscim062020");
        }

        var url = config.ScimBaseUrl!.TrimEnd('/') + path;
        return parts.Count == 0 ? url : url + "?" + string.Join('&', parts);
    }

    private static string Truncate(string text) => text.Length <= MaxErrorTextLength ? text : text[..MaxErrorTextLength] + "…";
}
