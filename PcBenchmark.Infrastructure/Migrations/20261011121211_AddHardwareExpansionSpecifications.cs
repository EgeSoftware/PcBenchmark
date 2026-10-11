using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcBenchmark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHardwareExpansionSpecifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BiosCompatibilityInformation",
                table: "MotherboardSpecification",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Chipset",
                table: "MotherboardSpecification",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "M2SlotCount",
                table: "MotherboardSpecification",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaximumMemoryGb",
                table: "MotherboardSpecification",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemorySlotCount",
                table: "MotherboardSpecification",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PcieVersion",
                table: "MotherboardSpecification",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SataPortCount",
                table: "MotherboardSpecification",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupportedMemorySpeeds",
                table: "MotherboardSpecification",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WifiSupport",
                table: "MotherboardSpecification",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CaseSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SupportedMotherboardFormFactors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxGpuLengthMm = table.Column<int>(type: "int", nullable: true),
                    MaxCpuCoolerHeightMm = table.Column<int>(type: "int", nullable: true),
                    SupportedPsuFormFactors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MaxPsuLengthMm = table.Column<int>(type: "int", nullable: true),
                    RadiatorSupport = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DriveBays25 = table.Column<int>(type: "int", nullable: true),
                    DriveBays35 = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_CaseSpecifications_Values", "([MaxGpuLengthMm] IS NULL OR [MaxGpuLengthMm] > 0) AND ([MaxCpuCoolerHeightMm] IS NULL OR [MaxCpuCoolerHeightMm] > 0) AND ([MaxPsuLengthMm] IS NULL OR [MaxPsuLengthMm] > 0) AND ([DriveBays25] IS NULL OR [DriveBays25] >= 0) AND ([DriveBays35] IS NULL OR [DriveBays35] >= 0)");
                    table.ForeignKey(
                        name: "FK_CaseSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CpuCoolerSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    CoolerType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SupportedSockets = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HeightMm = table.Column<int>(type: "int", nullable: true),
                    RadiatorSizeMm = table.Column<int>(type: "int", nullable: true),
                    FanSizeMm = table.Column<int>(type: "int", nullable: true),
                    FanCount = table.Column<int>(type: "int", nullable: true),
                    NoiseLevelDb = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CpuCoolerSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_CpuCoolerSpecifications_Values", "([HeightMm] IS NULL OR [HeightMm] > 0) AND ([RadiatorSizeMm] IS NULL OR [RadiatorSizeMm] > 0) AND ([FanSizeMm] IS NULL OR [FanSizeMm] > 0) AND ([FanCount] IS NULL OR [FanCount] > 0) AND ([NoiseLevelDb] IS NULL OR [NoiseLevelDb] >= 0)");
                    table.ForeignKey(
                        name: "FK_CpuCoolerSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HardwareSpecificationEvidence",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ValueJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Verified = table.Column<bool>(type: "bit", nullable: false),
                    VerificationReference = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IdentityEvidence = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwareSpecificationEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HardwareSpecificationEvidence_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HardwareSpecificationEvidence_SpecificationDataSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "SpecificationDataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HardwareSpecificationProductReferences",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NormalizedBrand = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedModel = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Variant = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PartNumbers = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwareSpecificationProductReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HardwareSpecificationProductReferences_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HardwareSpecificationProductReferences_SpecificationDataSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "SpecificationDataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PowerSupplySpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    RatedPowerWatts = table.Column<int>(type: "int", nullable: true),
                    EfficiencyCertification = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FormFactor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Modularity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PcieConnectorCount = table.Column<int>(type: "int", nullable: true),
                    Pcie12VhpwrSupport = table.Column<bool>(type: "bit", nullable: true),
                    AtxVersion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LengthMm = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PowerSupplySpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_PowerSupplySpecifications_Values", "([RatedPowerWatts] IS NULL OR [RatedPowerWatts] > 0) AND ([LengthMm] IS NULL OR [LengthMm] > 0) AND ([PcieConnectorCount] IS NULL OR [PcieConnectorCount] >= 0)");
                    table.ForeignKey(
                        name: "FK_PowerSupplySpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MotherboardSpecification_Values",
                table: "MotherboardSpecification",
                sql: "([MemorySlotCount] IS NULL OR [MemorySlotCount] > 0) AND ([MaximumMemoryGb] IS NULL OR [MaximumMemoryGb] > 0) AND ([M2SlotCount] IS NULL OR [M2SlotCount] >= 0) AND ([SataPortCount] IS NULL OR [SataPortCount] >= 0)");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareSpecificationEvidence_HardwareId_SourceId_ProductId_Field",
                table: "HardwareSpecificationEvidence",
                columns: new[] { "HardwareId", "SourceId", "ProductId", "Field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareSpecificationEvidence_SourceId",
                table: "HardwareSpecificationEvidence",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareSpecificationProductReferences_HardwareId",
                table: "HardwareSpecificationProductReferences",
                column: "HardwareId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareSpecificationProductReferences_SourceId_ProductId",
                table: "HardwareSpecificationProductReferences",
                columns: new[] { "SourceId", "ProductId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CaseSpecifications");

            migrationBuilder.DropTable(
                name: "CpuCoolerSpecifications");

            migrationBuilder.DropTable(
                name: "HardwareSpecificationEvidence");

            migrationBuilder.DropTable(
                name: "HardwareSpecificationProductReferences");

            migrationBuilder.DropTable(
                name: "PowerSupplySpecifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MotherboardSpecification_Values",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "BiosCompatibilityInformation",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "Chipset",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "M2SlotCount",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "MaximumMemoryGb",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "MemorySlotCount",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "PcieVersion",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "SataPortCount",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "SupportedMemorySpeeds",
                table: "MotherboardSpecification");

            migrationBuilder.DropColumn(
                name: "WifiSupport",
                table: "MotherboardSpecification");
        }
    }
}
