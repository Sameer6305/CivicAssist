using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using CivicAssist.Api.Services.Triage;

namespace CivicAssist.Api.Services;

public sealed class AiServiceOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public string ServiceKey { get; set; } = string.Empty;
}

/// <summary>Typed HttpClient for the Python AI service. Base address, key header and timeout are set in Program.cs.</summary>
public sealed class AiServiceClient(HttpClient http, ILogger<AiServiceClient> logger) : ITriageAgent
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<AskResponse> AskAsync(string question, CancellationToken ct)
    {
        using var response = await SendAsync(() => http.PostAsJsonAsync("/ask", new { question }, Json, ct), ct);
        return (await response.Content.ReadFromJsonAsync<AskResponse>(Json, ct))!;
    }

    public async Task<AgentTriageResponse> TriageAsync(AgentTriageRequest request, CancellationToken ct)
    {
        using var response = await SendAsync(() => http.PostAsJsonAsync("/triage", request, Json, ct), ct);
        return (await response.Content.ReadFromJsonAsync<AgentTriageResponse>(Json, ct))!;
    }

    public async Task<List<DocumentDto>> ListDocumentsAsync(CancellationToken ct)
    {
        using var response = await SendAsync(() => http.GetAsync("/documents", ct), ct);
        return (await response.Content.ReadFromJsonAsync<List<DocumentDto>>(Json, ct))!;
    }

    public async Task<DocumentDto> UploadDocumentAsync(Stream pdf, string fileName, CancellationToken ct)
    {
        using var content = new MultipartFormDataContent();
        var file = new StreamContent(pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", fileName);

        using var response = await SendAsync(() => http.PostAsync("/documents", content, ct), ct);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(Json, ct))!;
    }

    /// <summary>Maps transport failures and AI-service errors onto the API's own exception types.</summary>
    private async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "AI service unreachable");
            throw new ServiceUnavailableException("The AI assistant is currently unavailable. Please try again later.",
                $"AI service unreachable: {ex.Message}");
        }

        if (response.IsSuccessStatusCode)
            return response;

        var detail = await ReadDetailAsync(response, ct);
        var status = response.StatusCode;
        response.Dispose();

        logger.LogWarning("AI service returned {Status}: {Detail}", (int)status, detail);
        throw status switch
        {
            HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge
                => new BusinessRuleException(detail ?? "The AI service rejected the request."),
            _ => new ServiceUnavailableException("The AI assistant is currently unavailable. Please try again later.",
                $"AI service returned {(int)status}: {detail}")
        };
    }

    /// <summary>FastAPI errors look like {"detail": "..."} or {"detail": [{"msg": "..."}]}.</summary>
    private static async Task<string?> ReadDetailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("detail", out var detail)) return null;
            return detail.ValueKind switch
            {
                JsonValueKind.String => detail.GetString(),
                JsonValueKind.Array => string.Join(" ", detail.EnumerateArray()
                    .Select(e => e.TryGetProperty("msg", out var m) ? m.GetString() : null)
                    .Where(m => m is not null)),
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
