using IngestService.Models;
using IngestService.Pipeline;
using IngestService.Queue;
using Xunit;

namespace IngestService.Tests;

public sealed class AssessmentIngestProcessorTests
{
    private static AssessmentBatchRecord ValidRecord(string id = "SUB-1001", string tier = "MODERATE") =>
        new(
            SubmissionId: id,
            SourceChannel: "FLAT_FILE_BATCH",
            MemberSyntheticId: "MEM-9001",
            ClinicianSyntheticId: "CLN-402",
            SubmittedAtUtc: new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero),
            SystolicBp: 128,
            DiastolicBp: 82,
            RiskTier: tier
        );

    [Fact]
    public async Task ProcessRecordAsync_ValidRecord_AcceptsOnceAndDeduplicatesSecondCopy()
    {
        var queue = new InMemoryQueueChannel();
        var processor = new AssessmentIngestProcessor(queue);
        var record = ValidRecord("SUB-2001");

        var first = await processor.ProcessRecordAsync(record);
        var duplicate = await processor.ProcessRecordAsync(record);

        Assert.Equal("ACCEPTED", first.Status);
        Assert.Equal("DUPLICATE_SKIPPED", duplicate.Status);
        Assert.Single(processor.AcceptedRecords);
    }

    [Fact]
    public async Task ProcessRecordAsync_InvalidRiskTier_QuarantinesToDeadLetter()
    {
        var queue = new InMemoryQueueChannel();
        var processor = new AssessmentIngestProcessor(queue);
        var badRecord = ValidRecord("SUB-2002", tier: "UNKNOWN_TIER");

        var result = await processor.ProcessRecordAsync(badRecord);

        Assert.Equal("QUARANTINED", result.Status);
        Assert.Single(queue.DeadLetterRecords);
        Assert.Empty(processor.AcceptedRecords);
    }

    [Fact]
    public async Task ProcessRecordAsync_TransientFailure_RequeuesUntilRetryLimitThenDeadLetters()
    {
        var queue = new InMemoryQueueChannel();
        var processor = new AssessmentIngestProcessor(queue, maxRetries: 1);
        var record = ValidRecord("SUB-2003");

        var firstTry = await processor.ProcessRecordAsync(record, simulateTransientFailure: true);
        Assert.Equal("RETRY_QUEUED", firstTry.Status);
        Assert.Equal(1, queue.PendingCount);

        var retriedItem = await queue.DequeueAsync();
        Assert.NotNull(retriedItem);
        Assert.Equal(1, retriedItem!.AttemptCount);

        var secondTry = await processor.ProcessRecordAsync(retriedItem, simulateTransientFailure: true);
        Assert.Equal("DEAD_LETTER", secondTry.Status);
        Assert.Single(queue.DeadLetterRecords);
    }
}