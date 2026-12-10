using System.Threading.Channels;
using IngestService.Models;

namespace IngestService.Queue;

public interface IAssessmentQueue
{
    ValueTask EnqueueAsync(AssessmentBatchRecord record, CancellationToken ct = default);
    ValueTask<AssessmentBatchRecord?> DequeueAsync(CancellationToken ct = default);
    int PendingCount { get; }
    IReadOnlyCollection<AssessmentBatchRecord> DeadLetterRecords { get; }
    void MoveToDeadLetter(AssessmentBatchRecord record, string reason);
}

public sealed class InMemoryQueueChannel : IAssessmentQueue
{
    private readonly Channel<AssessmentBatchRecord> _channel =
        Channel.CreateUnbounded<AssessmentBatchRecord>(new UnboundedChannelOptions { SingleReader = false });

    private readonly List<AssessmentBatchRecord> _deadLetter = [];
    private readonly Lock _sync = new();

    public int PendingCount => _channel.Reader.CanCount ? _channel.Reader.Count : 0;

    public IReadOnlyCollection<AssessmentBatchRecord> DeadLetterRecords
    {
        get
        {
            lock (_sync)
            {
                return _deadLetter.ToArray();
            }
        }
    }

    public ValueTask EnqueueAsync(AssessmentBatchRecord record, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(record, ct);

    public async ValueTask<AssessmentBatchRecord?> DequeueAsync(CancellationToken ct = default)
    {
        while (await _channel.Reader.WaitToReadAsync(ct))
        {
            if (_channel.Reader.TryRead(out var item))
            {
                return item;
            }
        }
        return null;
    }

    public void MoveToDeadLetter(AssessmentBatchRecord record, string reason)
    {
        lock (_sync)
        {
            _deadLetter.Add(record);
        }
    }
}