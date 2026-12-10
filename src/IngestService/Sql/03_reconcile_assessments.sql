-- 1. Batch-level reconciliation summary across staging, accepted, and quarantine
SELECT
    (SELECT COUNT(DISTINCT SubmissionId) FROM dbo.AssessmentStaging)    AS DistinctStagingSubmissions,
    (SELECT COUNT(*)                     FROM dbo.AssessmentStaging)    AS TotalStagingRows,
    (SELECT COUNT(*)                     FROM dbo.AssessmentAccepted)   AS AcceptedCount,
    (SELECT COUNT(*)                     FROM dbo.AssessmentQuarantine) AS QuarantinedCount,
    (SELECT COUNT(*)                     FROM dbo.AssessmentStaging)
      - (SELECT COUNT(*)                  FROM dbo.AssessmentAccepted)
      - (SELECT COUNT(*)                  FROM dbo.AssessmentQuarantine) AS UnaccountedRows;

-- 2. Duplicate submissions detected in staging
SELECT
    SubmissionId,
    COUNT(*)                     AS StagingRowCount,
    COUNT(DISTINCT RiskTier)     AS DistinctRiskTierCount,
    MIN(SubmittedAtUtc)          AS FirstSubmittedAtUtc,
    MAX(SubmittedAtUtc)          AS LastSubmittedAtUtc
FROM dbo.AssessmentStaging
GROUP BY SubmissionId
HAVING COUNT(*) > 1;

-- 3. Unreconciled distinct submissions (present in staging, neither accepted nor quarantined)
SELECT DISTINCT
    s.SubmissionId,
    s.SourceChannel,
    s.MemberSyntheticId,
    s.SubmittedAtUtc
FROM dbo.AssessmentStaging s
WHERE NOT EXISTS (SELECT 1 FROM dbo.AssessmentAccepted a   WHERE a.SubmissionId = s.SubmissionId)
  AND NOT EXISTS (SELECT 1 FROM dbo.AssessmentQuarantine q WHERE q.SubmissionId = s.SubmissionId);

-- 4. Quarantine breakdown by failure reason and source channel
SELECT
    SourceChannel,
    FailureReason,
    COUNT(*) AS QuarantinedSubmissions
FROM dbo.AssessmentQuarantine
GROUP BY SourceChannel, FailureReason
ORDER BY QuarantinedSubmissions DESC, SourceChannel;