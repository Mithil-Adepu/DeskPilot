using System.Text.Json;
namespace DeskPilot;

public static class ProviderErrors
{
    public static async Task Check(HttpResponseMessage response, string provider, CancellationToken token)
    {
        if (response.IsSuccessStatusCode) return;
        int code = (int)response.StatusCode;
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            void Visit(JsonElement node)
            {
                if (node.ValueKind == JsonValueKind.Array) foreach (var child in node.EnumerateArray()) Visit(child);
                if (node.ValueKind != JsonValueKind.Object) return;
                foreach (var p in node.EnumerateObject())
                {
                    if (p.Name is "code" or "type" or "reason" or "status" && p.Value.ValueKind == JsonValueKind.String) tags.Add(p.Value.GetString()!);
                    else if (p.Name is "error" or "details") Visit(p.Value);
                }
            }
            Visit(body.RootElement);
        }
        catch (JsonException) { }
        var hint = code switch
        {
            >= 500 => code is 503 or 504 ? "Service unavailable or timed out. Try later." : "Provider server error. Try later.",
            _ when tags.Overlaps(["API_KEY_INVALID", "invalid_api_key"]) || code == 401 => "Authentication failed. Check the selected provider key.",
            _ when tags.Overlaps(["insufficient_quota", "billing_hard_limit_reached", "BILLING_DISABLED"]) || code == 402 => "Quota or billing limit. Review your account limits.",
            _ when tags.Overlaps(["model_not_found", "NOT_FOUND"]) || code == 404 => "Check model availability and access.",
            403 => "Permission denied. Check project and model access.",
            408 => "Request timed out.",
            429 => "Rate or quota limit. Check available quota and retry later.",
            400 or 422 => "Request rejected. Check model and input compatibility.",
            _ => "Provider request failed."
        };
        throw new InvalidDataException($"{provider} HTTP {code} · {hint}");
    }

    public static async Task<Turn> Request(Func<Task<Turn>> send, CancellationToken token)
    {
        try { return await send(); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new InvalidDataException("Provider request timed out. Check your connection."); }
        catch (HttpRequestException ex)
        {
            throw new InvalidDataException(ex.HttpRequestError == HttpRequestError.NameResolutionError ?
            "Cannot resolve provider address. Check DNS." : "Cannot connect to provider. Check your network.");
        }
        catch (JsonException) { throw new InvalidDataException("Provider returned invalid JSON. No action taken."); }
        catch (Exception ex) when (ex is KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or ArgumentNullException or FormatException or OverflowException or NullReferenceException)
        { throw new InvalidDataException("Provider response is incomplete or has an invalid action. No action taken."); }
    }
}
