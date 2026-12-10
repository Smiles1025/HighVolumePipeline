using System;

namespace IngestService.Models;

public sealed record AssessmentBatchRecord(
    string SubmissionId,
    string SourceChannel,
    string MemberSyntheticId,
    string ClinicianSyntheticId,
    DateTimeOffset SubmittedAtUtc,
    int? SystolicBp,
    int? DiastolicBp,
    string RiskTier,
    int AttemptCount = 0
);

public sealed record IngestOutcome(
    string SubmissionId,
    string Status,
    string Reason
);