using System.Globalization;
using System.Text.Json;
using IngestService.Models;

namespace IngestService.BatchLoader;

public static class SyntheticBatchLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<AssessmentBatchRecord> LoadFromJson(string filePath)
    {
        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<List<AssessmentBatchRecord>>(json, JsonOptions) ?? [];
    }

    public static IReadOnlyList<AssessmentBatchRecord> LoadFromCsv(string filePath)
    {
        var lines = File.ReadAllLines(filePath)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToArray();

        if (lines.Length <= 1)
        {
            return [];
        }

        var records = new List<AssessmentBatchRecord>(lines.Length - 1);

        // Expected header:
        // SubmissionId,SourceChannel,MemberSyntheticId,ClinicianSyntheticId,SubmittedAtUtc,SystolicBp,DiastolicBp,RiskTier,AttemptCount
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split(',');
            if (cols.Length < 8)
            {
                continue;
            }

            var submittedAt = DateTimeOffset.TryParse(
                cols[4].Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var parsedDate)
                ? parsedDate
                : DateTimeOffset.UtcNow;

            int? systolic = int.TryParse(cols[5].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sys)
                ? sys
                : null;

            int? diastolic = int.TryParse(cols[6].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var dia)
                ? dia
                : null;

            var attempts = cols.Length >= 9 && int.TryParse(cols[8].Trim(), out var att)
                ? att
                : 0;

            records.Add(new AssessmentBatchRecord(
                SubmissionId: cols[0].Trim(),
                SourceChannel: cols[1].Trim(),
                MemberSyntheticId: cols[2].Trim(),
                ClinicianSyntheticId: cols[3].Trim(),
                SubmittedAtUtc: submittedAt,
                SystolicBp: systolic,
                DiastolicBp: diastolic,
                RiskTier: cols[7].Trim(),
                AttemptCount: attempts
            ));
        }

        return records;
    }
}