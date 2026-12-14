using System.Net;
using System.Text;
using CivicAssist.Api.Errors;
using CivicAssist.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace CivicAssist.Api.Tests.Unit;

public class AiServiceClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            return Task.FromResult(respond(request));
        }
    }

    private static (AiServiceClient Client, StubHandler Handler) Create(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://ai.test") };
        return (new AiServiceClient(http, NullLogger<AiServiceClient>.Instance), handler);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Ask_deserializes_camel_case_answer_with_citations()
    {
        var (client, handler) = Create(_ => Json(HttpStatusCode.OK, """
            {"found":true,"answer":"Fixed within 72 hours [1].","mode":"generative",
             "citations":[{"marker":1,"documentId":"2f9c8b0e-1a2b-4c3d-9e8f-001122334455","filename":"roads.pdf","page":2,"snippet":"...","score":0.79}]}
            """));

        var result = await client.AskAsync("How fast are streetlights fixed?", CancellationToken.None);

        Assert.True(result.Found);
        Assert.Equal("generative", result.Mode);
        var citation = Assert.Single(result.Citations);
        Assert.Equal(("roads.pdf", 2), (citation.Filename, citation.Page));
        Assert.Equal("/ask", handler.LastRequest!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Fastapi_422_detail_becomes_business_rule_exception()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.UnprocessableEntity, """{"detail":"File is not a PDF."}"""));

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            client.UploadDocumentAsync(new MemoryStream([1, 2, 3]), "x.pdf", CancellationToken.None));
        Assert.Equal("File is not a PDF.", ex.Message);
    }

    [Fact]
    public async Task Fastapi_validation_error_list_is_flattened()
    {
        var (client, _) = Create(_ => Json(HttpStatusCode.UnprocessableEntity,
            """{"detail":[{"msg":"String should have at least 3 characters"}]}"""));

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => client.AskAsync("hi", CancellationToken.None));
        Assert.Equal("String should have at least 3 characters", ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.Unauthorized)] // wrong service key is our misconfiguration, not the user's fault
    public async Task Server_side_failures_become_service_unavailable(HttpStatusCode status)
    {
        var (client, _) = Create(_ => Json(status, """{"detail":"boom"}"""));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => client.AskAsync("question", CancellationToken.None));
    }

    [Fact]
    public async Task Connection_failure_becomes_service_unavailable()
    {
        var (client, _) = Create(_ => throw new HttpRequestException("Connection refused"));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => client.ListDocumentsAsync(CancellationToken.None));
    }
}
