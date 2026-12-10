CREATE TABLE dbo.AssessmentStaging (
    StagingId            BIGINT IDENTITY(1,1) PRIMARY KEY,
    SubmissionId         VARCHAR(64)          NOT NULL,
    SourceChannel        VARCHAR(32)          NOT NULL,
    MemberSyntheticId    VARCHAR(64)          NOT NULL,
    ClinicianSyntheticId VARCHAR(64)          NOT NULL,
    SubmittedAtUtc       DATETIMEOFFSET(3)    NOT NULL,
    SystolicBp           INT                  NULL,
    DiastolicBp          INT                  NULL,
    RiskTier             VARCHAR(24)          NOT NULL,
    IngestedAtUtc        DATETIMEOFFSET(3)    NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

CREATE TABLE dbo.AssessmentAccepted (
    AssessmentKey        BIGINT IDENTITY(1,1) PRIMARY KEY,
    SubmissionId         VARCHAR(64)          NOT NULL,
    SourceChannel        VARCHAR(32)          NOT NULL,
    MemberSyntheticId    VARCHAR(64)          NOT NULL,
    ClinicianSyntheticId VARCHAR(64)          NOT NULL,
    SubmittedAtUtc       DATETIMEOFFSET(3)    NOT NULL,
    SystolicBp           INT                  NULL,
    DiastolicBp          INT                  NULL,
    RiskTier             VARCHAR(24)          NOT NULL,
    AcceptedAtUtc        DATETIMEOFFSET(3)    NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT UQ_AssessmentAccepted_SubmissionId UNIQUE (SubmissionId)
);

CREATE TABLE dbo.AssessmentQuarantine (
    QuarantineId         BIGINT IDENTITY(1,1) PRIMARY KEY,
    SubmissionId         VARCHAR(64)          NOT NULL,
    SourceChannel        VARCHAR(32)          NOT NULL,
    MemberSyntheticId    VARCHAR(64)          NULL,
    ClinicianSyntheticId VARCHAR(64)          NULL,
    SubmittedAtUtc       DATETIMEOFFSET(3)    NULL,
    RiskTier             VARCHAR(24)          NULL,
    FailureReason        VARCHAR(256)         NOT NULL,
    QuarantinedAtUtc     DATETIMEOFFSET(3)    NOT NULL DEFAULT SYSDATETIMEOFFSET()
);