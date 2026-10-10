IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [BenchmarkMetrics] (
        [Id] int NOT NULL IDENTITY,
        [Key] nvarchar(100) NOT NULL,
        [Name] nvarchar(160) NOT NULL,
        [MeasurementType] nvarchar(80) NOT NULL,
        [Unit] nvarchar(30) NOT NULL,
        [HardwareKind] nvarchar(20) NOT NULL,
        [HigherIsBetter] bit NOT NULL,
        CONSTRAINT [PK_BenchmarkMetrics] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [BenchmarkSources] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [ReferenceUrl] nvarchar(1000) NOT NULL,
        CONSTRAINT [PK_BenchmarkSources] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [Brands] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_Brands] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [Manufacturers] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_Manufacturers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [Hardware] (
        [Id] int NOT NULL IDENTITY,
        [Model] nvarchar(160) NOT NULL,
        [Slug] nvarchar(180) NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [BrandId] int NOT NULL,
        [ManufacturerId] int NOT NULL,
        [IsPublished] bit NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Hardware] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Hardware_Brands_BrandId] FOREIGN KEY ([BrandId]) REFERENCES [Brands] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Hardware_Manufacturers_ManufacturerId] FOREIGN KEY ([ManufacturerId]) REFERENCES [Manufacturers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [BenchmarkResults] (
        [Id] bigint NOT NULL IDENTITY,
        [HardwareId] int NOT NULL,
        [SourceId] int NOT NULL,
        [MetricId] int NOT NULL,
        [Value] decimal(18,4) NOT NULL,
        [SampleCount] int NOT NULL,
        [Scenario] nvarchar(160) NOT NULL,
        [MethodologyVersion] nvarchar(80) NOT NULL,
        [MeasuredAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_BenchmarkResults] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Benchmark_ValidMeasurement] CHECK ([Value] >= 0 AND [SampleCount] > 0),
        CONSTRAINT [FK_BenchmarkResults_BenchmarkMetrics_MetricId] FOREIGN KEY ([MetricId]) REFERENCES [BenchmarkMetrics] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BenchmarkResults_BenchmarkSources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [BenchmarkSources] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BenchmarkResults_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [CpuSpecifications] (
        [HardwareId] int NOT NULL,
        [Cores] int NULL,
        [Threads] int NULL,
        [BaseClockGhz] decimal(6,3) NULL,
        [BoostClockGhz] decimal(6,3) NULL,
        [PowerWatts] int NULL,
        [Socket] nvarchar(40) NULL,
        CONSTRAINT [PK_CpuSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_Cpu_Positive] CHECK (([Cores] IS NULL OR [Cores] > 0) AND ([Threads] IS NULL OR [Threads] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0) AND ([BaseClockGhz] IS NULL OR [BaseClockGhz] > 0) AND ([BoostClockGhz] IS NULL OR [BoostClockGhz] > 0)),
        CONSTRAINT [FK_CpuSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [GpuSpecifications] (
        [HardwareId] int NOT NULL,
        [VramGb] int NULL,
        [MemoryBusBits] int NULL,
        [MemoryType] nvarchar(40) NULL,
        [PowerWatts] int NULL,
        CONSTRAINT [PK_GpuSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_Gpu_Positive] CHECK (([VramGb] IS NULL OR [VramGb] > 0) AND ([MemoryBusBits] IS NULL OR [MemoryBusBits] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0)),
        CONSTRAINT [FK_GpuSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [HardwareTranslation] (
        [HardwareId] int NOT NULL,
        [Culture] nvarchar(5) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        CONSTRAINT [PK_HardwareTranslation] PRIMARY KEY ([HardwareId], [Culture]),
        CONSTRAINT [FK_HardwareTranslation_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [MotherboardSpecification] (
        [HardwareId] int NOT NULL,
        [Socket] nvarchar(40) NULL,
        [MemoryType] nvarchar(40) NULL,
        [FormFactor] nvarchar(40) NULL,
        CONSTRAINT [PK_MotherboardSpecification] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [FK_MotherboardSpecification_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [PopularComparisons] (
        [Id] int NOT NULL IDENTITY,
        [LeftHardwareId] int NOT NULL,
        [RightHardwareId] int NOT NULL,
        [SortOrder] int NOT NULL,
        [IsPublished] bit NOT NULL,
        CONSTRAINT [PK_PopularComparisons] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Comparison_DifferentHardware] CHECK ([LeftHardwareId] <> [RightHardwareId]),
        CONSTRAINT [FK_PopularComparisons_Hardware_LeftHardwareId] FOREIGN KEY ([LeftHardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PopularComparisons_Hardware_RightHardwareId] FOREIGN KEY ([RightHardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [RamSpecifications] (
        [HardwareId] int NOT NULL,
        [CapacityGb] int NULL,
        [MemoryType] nvarchar(40) NULL,
        [SpeedMtPerSecond] int NULL,
        [ModuleCount] int NULL,
        CONSTRAINT [PK_RamSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_Ram_Positive] CHECK (([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([SpeedMtPerSecond] IS NULL OR [SpeedMtPerSecond] > 0) AND ([ModuleCount] IS NULL OR [ModuleCount] > 0)),
        CONSTRAINT [FK_RamSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE TABLE [SsdSpecifications] (
        [HardwareId] int NOT NULL,
        [CapacityGb] int NULL,
        [Interface] nvarchar(40) NULL,
        [FormFactor] nvarchar(40) NULL,
        [ReadMegabytesPerSecond] int NULL,
        [WriteMegabytesPerSecond] int NULL,
        CONSTRAINT [PK_SsdSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_Ssd_Positive] CHECK (([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)),
        CONSTRAINT [FK_SsdSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BenchmarkMetrics_Key] ON [BenchmarkMetrics] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt] ON [BenchmarkResults] ([HardwareId], [SourceId], [MetricId], [Scenario], [MethodologyVersion], [MeasuredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BenchmarkResults_MetricId] ON [BenchmarkResults] ([MetricId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BenchmarkResults_SourceId] ON [BenchmarkResults] ([SourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BenchmarkSources_Name] ON [BenchmarkSources] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Brands_Name] ON [Brands] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Hardware_BrandId] ON [Hardware] ([BrandId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Hardware_Kind_IsPublished_Model] ON [Hardware] ([Kind], [IsPublished], [Model]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Hardware_ManufacturerId] ON [Hardware] ([ManufacturerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Hardware_Slug] ON [Hardware] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Manufacturers_Name] ON [Manufacturers] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PopularComparisons_IsPublished_SortOrder] ON [PopularComparisons] ([IsPublished], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PopularComparisons_LeftHardwareId_RightHardwareId] ON [PopularComparisons] ([LeftHardwareId], [RightHardwareId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PopularComparisons_RightHardwareId] ON [PopularComparisons] ([RightHardwareId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009234940_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261009234940_InitialCreate', N'10.0.12');
END;

COMMIT;
GO

