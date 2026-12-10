-- Synthetic, non-PHI test rows covering valid records, duplicate idempotency,
-- missing identifiers, out-of-range vitals, and unsupported risk tiers.
INSERT INTO dbo.AssessmentStaging (
    SubmissionId, SourceChannel, MemberSyntheticId, ClinicianSyntheticId,
    SubmittedAtUtc, SystolicBp, DiastolicBp, RiskTier
)
VALUES
    ('SUB-1001', 'FLAT_FILE_BATCH', 'MEM-9001', 'CLN-402', '2026-12-10T10:00:00Z', 128, 82, 'MODERATE'),
    ('SUB-1001', 'FLAT_FILE_BATCH', 'MEM-9001', 'CLN-402', '2026-12-10T10:05:00Z', 128, 82, 'MODERATE'), -- Duplicate submission
    ('SUB-1002', 'REST_API',        'MEM-9002', 'CLN-405', '2026-12-10T10:15:00Z', 164, 98, 'HIGH'),
    ('SUB-1003', 'EVENT_STREAM',    'MEM-9003', '',        '2026-12-10T10:20:00Z', 118, 76, 'LOW'),      -- Missing clinician ID
    ('SUB-1004', 'FLAT_FILE_BATCH', 'MEM-9004', 'CLN-409', '2026-12-10T10:25:00Z', 132, 84, 'URGENT'),   -- Invalid risk tier
    ('SUB-1005', 'REST_API',        'MEM-9005', 'CLN-402', '2026-12-10T10:30:00Z', 310, 80, 'CRITICAL'); -- Out-of-range systolic BP

-- Promote first valid deduplicated submissions into accepted table
INSERT INTO dbo.AssessmentAccepted (
    SubmissionId, SourceChannel, MemberSyntheticId, ClinicianSyntheticId,
    SubmittedAtUtc, SystolicBp, DiastolicBp, RiskTier
)
SELECT
    s.SubmissionId,
    s.SourceChannel,
    s.MemberSyntheticId,
    s.ClinicianSyntheticId,
    s.SubmittedAtUtc,
    s.SystolicBp,
    s.DiastolicBp,
    UPPER(TRIM(s.RiskTier))
FROM dbo.AssessmentStaging s
WHERE s.SubmissionId IN ('SUB-1001', 'SUB-1002')
  AND NOT EXISTS (
      SELECT 1 FROM dbo.AssessmentAccepted a WHERE a.SubmissionId = s.SubmissionId
  )
  AND s.StagingId IN (
      SELECT MIN(StagingId)
      FROM dbo.AssessmentStaging
      WHERE SubmissionId IN ('SUB-1001', 'SUB-1002')
      GROUP BY SubmissionId
  );

-- Route invalid staging records to quarantine
INSERT INTO dbo.AssessmentQuarantine (
    SubmissionId, SourceChannel, MemberSyntheticId, ClinicianSyntheticId,
    SubmittedAtUtc, RiskTier, FailureReason
)
SELECT
    s.SubmissionId,
    s.SourceChannel,
    NULLIF(TRIM(s.MemberSyntheticId), ''),
    NULLIF(TRIM(s.ClinicianSyntheticId), ''),
    s.SubmittedAtUtc,
    s.RiskTier,
    CASE
        WHEN NULLIF(TRIM(s.MemberSyntheticId), '') IS NULL OR NULLIF(TRIM(s.ClinicianSyntheticId), '') IS NULL
            THEN 'Missing required synthetic identifier'
        WHEN UPPER(TRIM(s.RiskTier)) NOT IN ('LOW', 'MODERATE', 'HIGH', 'CRITICAL')
            THEN CONCAT('Unsupported risk tier: ', s.RiskTier)
        WHEN s.SystolicBp IS NOT NULL AND (s.SystolicBp < 70 OR s.SystolicBp > 260)
            THEN CONCAT('SystolicBp out of expected bounds: ', s.SystolicBp)
        ELSE 'Validation failure'
    END
FROM dbo.AssessmentStaging s
WHERE s.SubmissionId IN ('SUB-1003', 'SUB-1004', 'SUB-1005');