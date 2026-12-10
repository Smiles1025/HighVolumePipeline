using System.Collections.Concurrent;
using IngestService.Models;
using IngestService.Queue;

namespace IngestService.Pipeline;

public sealed class AssessmentIngestProcessor(IAssessmentQueue queue, int maxRetries = 2)
{
    private static readonly HashSet<string> ValidRiskTiers =
        ["LOW", "MODERATE", "HIGH", "CRITICAL"];

    private readonly ConcurrentDictionary<string, AssessmentBatchRecord> _acceptedBySubmissionId = new();
    private readonly List<IngestOutcome> _outcomes = [];
    private readonly Lock _outcomeLock = new();

    public IReadOnlyDictionary<string, AssessmentBatchRecord> AcceptedRecords => _acceptedBySubmissionId;

    public IReadOnlyList<IngestOutcome> Outcomes
    {
        get
        {
            lock (_outcomeLock)
            {
                return _outcomes.ToArray();
            }
        }
    }

    public async Task<IngestOutcome> ProcessRecordAsync(
        AssessmentBatchRecord record,
        bool simulateTransientFailure = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(record.SubmissionId) ||
            string.IsNullOrWhiteSpace(record.MemberSyntheticId) ||
            string.IsNullOrWhiteSpace(record.ClinicianSyntheticId))
        {
            var invalid = new IngestOutcome(record.SubmissionId ?? "(missing)", "QUARANTINED", "Missing required identifier");
            RecordOutcome(invalid);
            queue.MoveToDeadLetter(record, invalid.Reason);
            return invalid;
        }

        if (!ValidRiskTiers.Contains(record.RiskTier.Trim().ToUpperInvariant()))
        {
            var badTier = new IngestOutcome(record.SubmissionId, "QUARANTINED", $"Unsupported risk tier: {record.RiskTier}");
            RecordOutcome(badTier);
            queue.MoveToDeadLetter(record, badTier.Reason);
            return badTier;
        }

        if (!_acceptedBySubmissionId.TryAdd(record.SubmissionId, record))
        {
            var dup = new IngestOutcome(record.SubmissionId, "DUPLICATE_SKIPPED", "Idempotent duplicate submission");
            RecordOutcome(dup);
            return dup;
        }

        if (simulateTransientFailure)
        {
            _acceptedBySubmissionId.TryRemove(record.SubmissionId, out _);
            var nextAttempt = record.AttemptCount + 1;

            if (nextAttempt <= maxRetries)
            {
                var retryRecord = record with { AttemptCount = nextAttempt };
                await queue.EnqueueAsync(retryRecord, ct);
                var queuedRetry = new IngestOutcome(record.SubmissionId, "RETRY_QUEUED", $"Retry attempt {nextAttempt}/{maxRetries}");
                RecordOutcome(queuedRetry);
                return queuedRetry;
            }

            queue.MoveToDeadLetter(record, $"Exceeded {maxRetries} retries");
            var dlq = new IngestOutcome(record.SubmissionId, "DEAD_LETTER", $"Exceeded {maxRetries} retries");
            RecordOutcome(dlq);
            return dlq;
        }

        var accepted = new IngestOutcome(record.SubmissionId, "ACCEPTED", $"Ingested via {record.SourceChannel}");
        RecordOutcome(accepted);
        return accepted;
    }

    private void RecordOutcome(IngestOutcome outcome)
    {
        lock (_outcomeLock)
        {
            _outcomes.Add(outcome);
        }
    }
}