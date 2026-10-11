BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [BiosCompatibilityInformation] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [Chipset] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [M2SlotCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [MaximumMemoryGb] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [MemorySlotCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [PcieVersion] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [SataPortCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [SupportedMemorySpeeds] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    ALTER TABLE [MotherboardSpecification] ADD [WifiSupport] bit NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE TABLE [CaseSpecifications] (
        [HardwareId] int NOT NULL,
        [SupportedMotherboardFormFactors] nvarchar(max) NULL,
        [MaxGpuLengthMm] int NULL,
        [MaxCpuCoolerHeightMm] int NULL,
        [SupportedPsuFormFactors] nvarchar(max) NULL,
        [MaxPsuLengthMm] int NULL,
        [RadiatorSupport] nvarchar(max) NULL,
        [DriveBays25] int NULL,
        [DriveBays35] int NULL,
        CONSTRAINT [PK_CaseSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_CaseSpecifications_Values] CHECK (([MaxGpuLengthMm] IS NULL OR [MaxGpuLengthMm] > 0) AND ([MaxCpuCoolerHeightMm] IS NULL OR [MaxCpuCoolerHeightMm] > 0) AND ([MaxPsuLengthMm] IS NULL OR [MaxPsuLengthMm] > 0) AND ([DriveBays25] IS NULL OR [DriveBays25] >= 0) AND ([DriveBays35] IS NULL OR [DriveBays35] >= 0)),
        CONSTRAINT [FK_CaseSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE TABLE [CpuCoolerSpecifications] (
        [HardwareId] int NOT NULL,
        [CoolerType] nvarchar(100) NULL,
        [SupportedSockets] nvarchar(max) NULL,
        [HeightMm] int NULL,
        [RadiatorSizeMm] int NULL,
        [FanSizeMm] int NULL,
        [FanCount] int NULL,
        [NoiseLevelDb] decimal(6,2) NULL,
        CONSTRAINT [PK_CpuCoolerSpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_CpuCoolerSpecifications_Values] CHECK (([HeightMm] IS NULL OR [HeightMm] > 0) AND ([RadiatorSizeMm] IS NULL OR [RadiatorSizeMm] > 0) AND ([FanSizeMm] IS NULL OR [FanSizeMm] > 0) AND ([FanCount] IS NULL OR [FanCount] > 0) AND ([NoiseLevelDb] IS NULL OR [NoiseLevelDb] >= 0)),
        CONSTRAINT [FK_CpuCoolerSpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE TABLE [HardwareSpecificationEvidence] (
        [Id] bigint NOT NULL IDENTITY,
        [HardwareId] int NOT NULL,
        [SourceId] int NOT NULL,
        [ProductId] nvarchar(120) NOT NULL,
        [Field] nvarchar(80) NOT NULL,
        [ValueJson] nvarchar(4000) NOT NULL,
        [SourceUrl] nvarchar(1000) NOT NULL,
        [ObservedAt] datetimeoffset NOT NULL,
        [Verified] bit NOT NULL,
        [VerificationReference] nvarchar(1000) NOT NULL,
        [IdentityEvidence] nvarchar(2000) NOT NULL,
        CONSTRAINT [PK_HardwareSpecificationEvidence] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_HardwareSpecificationEvidence_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HardwareSpecificationEvidence_SpecificationDataSources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [SpecificationDataSources] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE TABLE [HardwareSpecificationProductReferences] (
        [Id] bigint NOT NULL IDENTITY,
        [HardwareId] int NOT NULL,
        [SourceId] int NOT NULL,
        [ProductId] nvarchar(120) NOT NULL,
        [NormalizedBrand] nvarchar(100) NOT NULL,
        [NormalizedModel] nvarchar(400) NOT NULL,
        [Variant] nvarchar(200) NULL,
        [PartNumbers] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_HardwareSpecificationProductReferences] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_HardwareSpecificationProductReferences_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HardwareSpecificationProductReferences_SpecificationDataSources_SourceId] FOREIGN KEY ([SourceId]) REFERENCES [SpecificationDataSources] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE TABLE [PowerSupplySpecifications] (
        [HardwareId] int NOT NULL,
        [RatedPowerWatts] int NULL,
        [EfficiencyCertification] nvarchar(100) NULL,
        [FormFactor] nvarchar(100) NULL,
        [Modularity] nvarchar(100) NULL,
        [PcieConnectorCount] int NULL,
        [Pcie12VhpwrSupport] bit NULL,
        [AtxVersion] nvarchar(100) NULL,
        [LengthMm] int NULL,
        CONSTRAINT [PK_PowerSupplySpecifications] PRIMARY KEY ([HardwareId]),
        CONSTRAINT [CK_PowerSupplySpecifications_Values] CHECK (([RatedPowerWatts] IS NULL OR [RatedPowerWatts] > 0) AND ([LengthMm] IS NULL OR [LengthMm] > 0) AND ([PcieConnectorCount] IS NULL OR [PcieConnectorCount] >= 0)),
        CONSTRAINT [FK_PowerSupplySpecifications_Hardware_HardwareId] FOREIGN KEY ([HardwareId]) REFERENCES [Hardware] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    EXEC(N'ALTER TABLE [MotherboardSpecification] ADD CONSTRAINT [CK_MotherboardSpecification_Values] CHECK (([MemorySlotCount] IS NULL OR [MemorySlotCount] > 0) AND ([MaximumMemoryGb] IS NULL OR [MaximumMemoryGb] > 0) AND ([M2SlotCount] IS NULL OR [M2SlotCount] >= 0) AND ([SataPortCount] IS NULL OR [SataPortCount] >= 0))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HardwareSpecificationEvidence_HardwareId_SourceId_ProductId_Field] ON [HardwareSpecificationEvidence] ([HardwareId], [SourceId], [ProductId], [Field]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE INDEX [IX_HardwareSpecificationEvidence_SourceId] ON [HardwareSpecificationEvidence] ([SourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE INDEX [IX_HardwareSpecificationProductReferences_HardwareId] ON [HardwareSpecificationProductReferences] ([HardwareId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HardwareSpecificationProductReferences_SourceId_ProductId] ON [HardwareSpecificationProductReferences] ([SourceId], [ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261011121211_AddHardwareExpansionSpecifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261011121211_AddHardwareExpansionSpecifications', N'10.0.12');
END;

COMMIT;
GO

