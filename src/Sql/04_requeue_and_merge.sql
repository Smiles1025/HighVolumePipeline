-- 1. Stage corrected synthetic rows (simulating remediated clinician ID, risk tier, and vitals)
INSERT INTO dbo.AssessmentStaging (
    SubmissionId, SourceChannel, MemberSyntheticId, ClinicianSyntheticId,
    SubmittedAtUtc, SystolicBp, DiastolicBp, RiskTier
)
VALUES
    ('SUB-1003', 'REQUEUED_FIX', 'MEM-9003', 'CLN-412', '2026-12-10T11:00:00Z', 118, 76, 'LOW'),
    ('SUB-1004', 'REQUEUED_FIX', 'MEM-9004', 'CLN-409', '2026-12-10T11:05:00Z', 132, 84, 'HIGH'),
    ('SUB-1005', 'REQUEUED_FIX', 'MEM-9005', 'CLN-402', '2026-12-10T11:10:00Z', 142, 88, 'CRITICAL');

-- 2. Deduplicate eligible staged rows and MERGE into AssessmentAccepted
WITH DeduplicatedSource AS (
    SELECT
        s.SubmissionId,
        s.SourceChannel,
        s.MemberSyntheticId,
        s.ClinicianSyntheticId,
        s.SubmittedAtUtc,
        s.SystolicBp,
        s.DiastolicBp,
        UPPER(TRIM(s.RiskTier)) AS RiskTier,
        ROW_NUMBER() OVER (
            PARTITION BY s.SubmissionId
            ORDER BY s.SubmittedAtUtc DESC, s.StagingId DESC
        ) AS RowNum
    FROM dbo.AssessmentStaging s
    WHERE NULLIF(TRIM(s.SubmissionId), '') IS NOT NULL
      AND NULLIF(TRIM(s.MemberSyntheticId), '') IS NOT NULL
      AND NULLIF(TRIM(s.ClinicianSyntheticId), '') IS NOT NULL
      AND UPPER(TRIM(s.RiskTier)) IN ('LOW', 'MODERATE', 'HIGH', 'CRITICAL')
      AND (s.SystolicBp IS NULL OR (s.SystolicBp BETWEEN 70 AND 260))
      AND (s.DiastolicBp IS NULL OR (s.DiastolicBp BETWEEN 40 AND 160))
),
EligibleLatest AS (
    SELECT
        SubmissionId,
        SourceChannel,
        MemberSyntheticId,
        ClinicianSyntheticId,
        SubmittedAtUtc,
        SystolicBp,
        DiastolicBp,
        RiskTier
    FROM DeduplicatedSource
    WHERE RowNum = 1
)
MERGE dbo.AssessmentAccepted AS target
USING EligibleLatest AS source
    ON target.SubmissionId = source.SubmissionId
WHEN MATCHED AND source.SubmittedAtUtc >= target.SubmittedAtUtc THEN
    UPDATE SET
        target.SourceChannel        = source.SourceChannel,
        target.MemberSyntheticId    = source.MemberSyntheticId,
        target.ClinicianSyntheticId = source.ClinicianSyntheticId,
        target.SubmittedAtUtc       = source.SubmittedAtUtc,
        target.SystolicBp           = source.SystolicBp,
        target.DiastolicBp          = source.DiastolicBp,
        target.RiskTier             = source.RiskTier,
        target.AcceptedAtUtc        = SYSDATETIMEOFFSET()
WHEN NOT MATCHED BY TARGET THEN
    INSERT (
        SubmissionId,
        SourceChannel,
        MemberSyntheticId,
        ClinicianSyntheticId,
        SubmittedAtUtc,
        SystolicBp,
        DiastolicBp,
        RiskTier
    )
    VALUES (
        source.SubmissionId,
        source.SourceChannel,
        source.MemberSyntheticId,
        source.ClinicianSyntheticId,
        source.SubmittedAtUtc,
        source.SystolicBp,
        source.DiastolicBp,
        source.RiskTier
    )
OUTPUT
    $action AS MergeAction,
    inserted.SubmissionId,
    inserted.SourceChannel,
    inserted.RiskTier,
    inserted.AcceptedAtUtc;