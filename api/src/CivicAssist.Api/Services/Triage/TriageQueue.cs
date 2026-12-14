using System.Threading.Channels;

namespace CivicAssist.Api.Services.Triage;

/// <summary>Hands request ids from the HTTP request that created them to the background triage worker.</summary>
public interface ITriageQueue
{
    void Enqueue(int requestId);
    IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct);
}

/// <summary>
/// In-process queue (System.Threading.Channels). Not durable: items queued when the process stops are lost,
/// which is why the worker re-queues every request still 'Pending' at startup.
/// </summary>
public sealed class TriageQueue : ITriageQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new UnboundedChannelOptions
    {
        SingleReader = true // one worker: triage runs one request at a time (friendly to free LLM rate limits)
    });

    public void Enqueue(int requestId) => _channel.Writer.TryWrite(requestId);

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
