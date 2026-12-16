using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trenova.Sdk;

public sealed class TrenovaException(int status, JsonElement? problem)
    : Exception($"Trenova returned HTTP {status}")
{
    public int Status { get; } = status;
    public JsonElement? Problem { get; } = problem;
}

internal sealed class Transport : IDisposable
{
    private readonly HttpClient client;
    private readonly int retries;
    private static readonly JsonSerializerOptions Json = new() {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal Transport(string baseUrl, string apiKey, TimeSpan? timeout, int retries)
    {
        var uri = new Uri(baseUrl, UriKind.Absolute);
        if (uri.UserInfo != "" || uri.PathAndQuery != "/" || uri.Fragment != "" ||
            !(uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback)))
            throw new ArgumentException("Expected an HTTPS origin or local development server");
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Any(char.IsWhiteSpace))
            throw new ArgumentException("Invalid API key");
        if (retries is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(retries));
        this.retries = retries;
        client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) {
            BaseAddress = uri, Timeout = timeout ?? TimeSpan.FromSeconds(30)
        };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    internal static string Segment(string id) =>
        string.IsNullOrEmpty(id) || id is "." or ".."
        ? throw new ArgumentException("Invalid path parameter") : Uri.EscapeDataString(id);

    private static string Query(object? query)
    {
        if (query is null) return "";
        var parts = new List<string>();
        foreach (var property in JsonSerializer.SerializeToElement(query, Json).EnumerateObject())
        {
            void Add(JsonElement value) {
                var text = value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
                parts.Add(property.Name + "=" + Uri.EscapeDataString(text));
            }
            if (property.Value.ValueKind == JsonValueKind.Array)
                foreach (var item in property.Value.EnumerateArray()) Add(item);
            else Add(property.Value);
        }
        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }

    internal async Task<T> Call<T>(string method, string path, object? query, object? body,
        bool keyed, string? key, CancellationToken ct)
    {
        var target = path + Query(query);
        var payload = body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body, Json);
        if (keyed && string.IsNullOrEmpty(key)) key = Guid.NewGuid().ToString();
        for (int attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), target);
            if (keyed) request.Headers.Add("Idempotency-Key", key);
            if (payload != null) {
                request.Content = new ByteArrayContent(payload);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }
            using var response = await client.SendAsync(request, ct);
            int status = (int)response.StatusCode;
            if (status == 204) return default!;
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (response.IsSuccessStatusCode) return JsonSerializer.Deserialize<T>(bytes, Json)!;
            var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMilliseconds(100 << attempt);
            if ((method == "GET" || keyed) && attempt < retries &&
                status is 429 or 502 or 503 or 504 && delay <= client.Timeout) {
                await Task.Delay(delay, ct);
                continue;
            }
            JsonElement? problem = null;
            try { problem = JsonSerializer.Deserialize<JsonElement>(bytes); }
            catch (JsonException) { /* A gateway can return non-JSON errors. */ }
            throw new TrenovaException(status, problem);
        }
    }

    public void Dispose() => client.Dispose();
}
