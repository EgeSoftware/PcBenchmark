BEGIN TRANSACTION;
DROP INDEX [IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt] ON [BenchmarkResults];

ALTER TABLE [BenchmarkResults] DROP CONSTRAINT [CK_Benchmark_ValidMeasurement];

DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Hardware]') AND [c].[name] = N'ManufacturerId');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Hardware] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Hardware] ALTER COLUMN [ManufacturerId] int NULL;

DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BenchmarkResults]') AND [c].[name] = N'SampleCount');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [BenchmarkResults] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [BenchmarkResults] ALTER COLUMN [SampleCount] int NULL;

DECLARE @var2 nvarchar(max);
SELECT @var2 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BenchmarkResults]') AND [c].[name] = N'MeasuredAt');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [BenchmarkResults] DROP CONSTRAINT ' + @var2 + ';');
ALTER TABLE [BenchmarkResults] ALTER COLUMN [MeasuredAt] datetimeoffset NULL;

ALTER TABLE [BenchmarkResults] ADD [ExternalReferenceId] bigint NULL;

ALTER TABLE [BenchmarkResults] ADD [ImportBatchId] bigint NULL;

ALTER TABLE [BenchmarkResults] ADD [IsComparable] bit NOT NULL DEFAULT CAST(1 AS bit);

ALTER TABLE [BenchmarkResults] ADD [ObservedAt] datetimeoffset NULL;

ALTER TABLE [BenchmarkResults] ADD [Rank] int NULL;

DECLARE @var3 nvarchar(max);
SELECT @var3 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[BenchmarkMetrics]') AND [c].[name] = N'Unit');
IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [BenchmarkMetrics] DROP CONSTRAINT ' + @var3 + ';');
ALTER TABLE [BenchmarkMetrics] ALTER COLUMN [Unit] nvarchar(30) NULL;

CREATE TABLE [BenchmarkImportBatches] (
    [Id] bigint NOT NULL IDENTITY,
    [SourceId] int NOT NULL,
    [FileName] nvarchar(260) NOT NULL,
    [FileSha256] nvarchar(64) NOT NULL,
    [EncodingName] nvarchar(40) NOT NULL,
    [Delimiter] nvarchar(1) NOT NULL,
    [ImportedAt] datetimeoffset NOT NULL,
    [FirstLine] int NOT NULL,
    [LastLine] int NOT NULL,
    [ChangedRows] int NOT NULL,
    CONSTRAINT [PK_BenchmarkImportBatches] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_BenchmarkImportBatches_BenchmarkSources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [BenchmarkSources] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [HardwareExternalReferences] (
    [Id] bigint NOT NULL IDENTITY,
    [HardwareId] int NOT NULL,
    [SourceId] int NOT NULL,
    [IdentityKey] nvarchar(64) NOT NULL,
    [ProviderProductId] nvarchar(80) NOT NULL,
    [NormalizedBrand] nvarchar(100) NOT NULL,
    [NormalizedModel] nvarchar(160) NOT NULL,
    [SourceUrl] nvarchar(1000) NOT NULL,
    [LastFingerprint] nvarchar(64) NOT NULL,
    [FirstSeenAt] datetimeoffset NOT NULL,
    [LastSeenAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_HardwareExternalReferences] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_HardwareExternalReferences_BenchmarkSources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [BenchmarkSources] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_HardwareExternalReferences_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [HardwarePartNumbers] (
    [Id] bigint NOT NULL IDENTITY,
    [ExternalReferenceId] bigint NOT NULL,
    [Value] nvarchar(200) NOT NULL,
    [NormalizedValue] nvarchar(200) NOT NULL,
    CONSTRAINT [PK_HardwarePartNumbers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_HardwarePartNumbers_HardwareExternalReferences_ExternalReferenceId] FOREIGN KEY ([ExternalReferenceId]) REFERENCES [HardwareExternalReferences] ([Id]) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX [IX_BenchmarkResults_ExternalReferenceId_ImportBatchId] ON [BenchmarkResults] ([ExternalReferenceId], [ImportBatchId]) WHERE [ExternalReferenceId] IS NOT NULL AND [ImportBatchId] IS NOT NULL;

CREATE UNIQUE INDEX [IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt] ON [BenchmarkResults] ([HardwareId], [SourceId], [MetricId], [Scenario], [MethodologyVersion], [MeasuredAt]) WHERE [MeasuredAt] IS NOT NULL;

CREATE INDEX [IX_BenchmarkResults_ImportBatchId] ON [BenchmarkResults] ([ImportBatchId]);

ALTER TABLE [BenchmarkResults] ADD CONSTRAINT [CK_Benchmark_ValidMeasurement] CHECK ([Value] >= 0 AND ([SampleCount] IS NULL OR [SampleCount] > 0) AND ([Rank] IS NULL OR [Rank] > 0));

CREATE INDEX [IX_BenchmarkImportBatches_SourceId_FileSha256] ON [BenchmarkImportBatches] ([SourceId], [FileSha256]);

CREATE INDEX [IX_HardwareExternalReferences_HardwareId] ON [HardwareExternalReferences] ([HardwareId]);

CREATE UNIQUE INDEX [IX_HardwareExternalReferences_SourceId_IdentityKey] ON [HardwareExternalReferences] ([SourceId], [IdentityKey]);

CREATE INDEX [IX_HardwareExternalReferences_SourceId_ProviderProductId] ON [HardwareExternalReferences] ([SourceId], [ProviderProductId]);

CREATE UNIQUE INDEX [IX_HardwarePartNumbers_ExternalReferenceId_NormalizedValue] ON [HardwarePartNumbers] ([ExternalReferenceId], [NormalizedValue]);

CREATE INDEX [IX_HardwarePartNumbers_NormalizedValue] ON [HardwarePartNumbers] ([NormalizedValue]);

ALTER TABLE [BenchmarkResults] ADD CONSTRAINT [FK_BenchmarkResults_BenchmarkImportBatches_ImportBatchId] FOREIGN KEY ([ImportBatchId]) REFERENCES [BenchmarkImportBatches] ([Id]) ON DELETE NO ACTION;

ALTER TABLE [BenchmarkResults] ADD CONSTRAINT [FK_BenchmarkResults_HardwareExternalReferences_ExternalReferenceId] FOREIGN KEY ([ExternalReferenceId]) REFERENCES [HardwareExternalReferences] ([Id]) ON DELETE NO ACTION;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261010131343_AddHardwareCsvImportSupport', N'10.0.12');

COMMIT;
GO

