using IngestService.BatchLoader;
using IngestService.Models;
using IngestService.Pipeline;
using IngestService.Queue;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IAssessmentQueue, InMemoryQueueChannel>();
builder.Services.AddSingleton<AssessmentIngestProcessor>();

var app = builder.Build();

app.MapPost("/ingest", async (AssessmentBatchRecord record, AssessmentIngestProcessor processor, CancellationToken ct) =>
{
    var outcome = await processor.ProcessRecordAsync(record, ct: ct);
    return Results.Ok(outcome);
});

app.MapPost("/load-batch", async (string? path, AssessmentIngestProcessor processor, IWebHostEnvironment env, CancellationToken ct) =>
{
    var filePath = string.IsNullOrWhiteSpace(path)
        ? Path.Combine(env.ContentRootPath, "samples", "synthetic_assessments.csv")
        : path;

    if (!File.Exists(filePath))
    {
        return Results.NotFound(new { Message = $"Batch file not found: {filePath}" });
    }

    var records = Path.GetExtension(filePath).Equals(".json", StringComparison.OrdinalIgnoreCase)
        ? SyntheticBatchLoader.LoadFromJson(filePath)
        : SyntheticBatchLoader.LoadFromCsv(filePath);

    var outcomes = new List<IngestOutcome>(records.Count);
    foreach (var record in records)
    {
        outcomes.Add(await processor.ProcessRecordAsync(record, ct: ct));
    }

    return Results.Ok(new
    {
        SourceFile = filePath,
        LoadedCount = records.Count,
        Outcomes = outcomes
    });
});

app.MapGet("/status", (IAssessmentQueue queue, AssessmentIngestProcessor processor) =>
{
    return Results.Ok(new
    {
        AcceptedCount = processor.AcceptedRecords.Count,
        PendingQueueCount = queue.PendingCount,
        DeadLetterCount = queue.DeadLetterRecords.Count,
        Outcomes = processor.Outcomes
    });
});

app.Run();