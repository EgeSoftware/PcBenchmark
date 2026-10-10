using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcBenchmark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHardwareCsvImportSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt",
                table: "BenchmarkResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Benchmark_ValidMeasurement",
                table: "BenchmarkResults");

            migrationBuilder.AlterColumn<int>(
                name: "ManufacturerId",
                table: "Hardware",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "SampleCount",
                table: "BenchmarkResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "MeasuredAt",
                table: "BenchmarkResults",
                type: "datetimeoffset",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "datetimeoffset");

            migrationBuilder.AddColumn<long>(
                name: "ExternalReferenceId",
                table: "BenchmarkResults",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ImportBatchId",
                table: "BenchmarkResults",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsComparable",
                table: "BenchmarkResults",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ObservedAt",
                table: "BenchmarkResults",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rank",
                table: "BenchmarkResults",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Unit",
                table: "BenchmarkMetrics",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.CreateTable(
                name: "BenchmarkImportBatches",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    FileSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EncodingName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Delimiter = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    ImportedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FirstLine = table.Column<int>(type: "int", nullable: false),
                    LastLine = table.Column<int>(type: "int", nullable: false),
                    ChangedRows = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BenchmarkImportBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BenchmarkImportBatches_BenchmarkSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "BenchmarkSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HardwareExternalReferences",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    IdentityKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ProviderProductId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    NormalizedBrand = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedModel = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LastFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FirstSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwareExternalReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HardwareExternalReferences_BenchmarkSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "BenchmarkSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HardwareExternalReferences_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HardwarePartNumbers",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExternalReferenceId = table.Column<long>(type: "bigint", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwarePartNumbers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HardwarePartNumbers_HardwareExternalReferences_ExternalReferenceId",
                        column: x => x.ExternalReferenceId,
                        principalTable: "HardwareExternalReferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_ExternalReferenceId_ImportBatchId",
                table: "BenchmarkResults",
                columns: new[] { "ExternalReferenceId", "ImportBatchId" },
                unique: true,
                filter: "[ExternalReferenceId] IS NOT NULL AND [ImportBatchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt",
                table: "BenchmarkResults",
                columns: new[] { "HardwareId", "SourceId", "MetricId", "Scenario", "MethodologyVersion", "MeasuredAt" },
                unique: true,
                filter: "[MeasuredAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_ImportBatchId",
                table: "BenchmarkResults",
                column: "ImportBatchId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Benchmark_ValidMeasurement",
                table: "BenchmarkResults",
                sql: "[Value] >= 0 AND ([SampleCount] IS NULL OR [SampleCount] > 0) AND ([Rank] IS NULL OR [Rank] > 0)");

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkImportBatches_SourceId_FileSha256",
                table: "BenchmarkImportBatches",
                columns: new[] { "SourceId", "FileSha256" });

            migrationBuilder.CreateIndex(
                name: "IX_HardwareExternalReferences_HardwareId",
                table: "HardwareExternalReferences",
                column: "HardwareId");

            migrationBuilder.CreateIndex(
                name: "IX_HardwareExternalReferences_SourceId_IdentityKey",
                table: "HardwareExternalReferences",
                columns: new[] { "SourceId", "IdentityKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HardwareExternalReferences_SourceId_ProviderProductId",
                table: "HardwareExternalReferences",
                columns: new[] { "SourceId", "ProviderProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_HardwarePartNumbers_ExternalReferenceId_NormalizedValue",
                table: "HardwarePartNumbers",
                columns: new[] { "ExternalReferenceId", "NormalizedValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HardwarePartNumbers_NormalizedValue",
                table: "HardwarePartNumbers",
                column: "NormalizedValue");

            migrationBuilder.AddForeignKey(
                name: "FK_BenchmarkResults_BenchmarkImportBatches_ImportBatchId",
                table: "BenchmarkResults",
                column: "ImportBatchId",
                principalTable: "BenchmarkImportBatches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BenchmarkResults_HardwareExternalReferences_ExternalReferenceId",
                table: "BenchmarkResults",
                column: "ExternalReferenceId",
                principalTable: "HardwareExternalReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Downgrade must never invent missing manufacturers, samples, dates or units.
            // Imported history must be explicitly reconciled before removal of its provenance.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Hardware] WHERE [ManufacturerId] IS NULL)
                    OR EXISTS (SELECT 1 FROM [BenchmarkResults] WHERE [MeasuredAt] IS NULL OR [SampleCount] IS NULL)
                    OR EXISTS (SELECT 1 FROM [BenchmarkMetrics] WHERE [Unit] IS NULL)
                    OR EXISTS (SELECT 1 FROM [HardwareExternalReferences])
                    OR EXISTS (SELECT 1 FROM [HardwarePartNumbers])
                    OR EXISTS (SELECT 1 FROM [BenchmarkImportBatches])
                    THROW 51000, 'Reconcile imported data and unknown values before downgrading CSV import support.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_BenchmarkResults_BenchmarkImportBatches_ImportBatchId",
                table: "BenchmarkResults");

            migrationBuilder.DropForeignKey(
                name: "FK_BenchmarkResults_HardwareExternalReferences_ExternalReferenceId",
                table: "BenchmarkResults");

            migrationBuilder.DropTable(
                name: "BenchmarkImportBatches");

            migrationBuilder.DropTable(
                name: "HardwarePartNumbers");

            migrationBuilder.DropTable(
                name: "HardwareExternalReferences");

            migrationBuilder.DropIndex(
                name: "IX_BenchmarkResults_ExternalReferenceId_ImportBatchId",
                table: "BenchmarkResults");

            migrationBuilder.DropIndex(
                name: "IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt",
                table: "BenchmarkResults");

            migrationBuilder.DropIndex(
                name: "IX_BenchmarkResults_ImportBatchId",
                table: "BenchmarkResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Benchmark_ValidMeasurement",
                table: "BenchmarkResults");

            migrationBuilder.DropColumn(
                name: "ExternalReferenceId",
                table: "BenchmarkResults");

            migrationBuilder.DropColumn(
                name: "ImportBatchId",
                table: "BenchmarkResults");

            migrationBuilder.DropColumn(
                name: "IsComparable",
                table: "BenchmarkResults");

            migrationBuilder.DropColumn(
                name: "ObservedAt",
                table: "BenchmarkResults");

            migrationBuilder.DropColumn(
                name: "Rank",
                table: "BenchmarkResults");

            migrationBuilder.AlterColumn<int>(
                name: "ManufacturerId",
                table: "Hardware",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SampleCount",
                table: "BenchmarkResults",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "MeasuredAt",
                table: "BenchmarkResults",
                type: "datetimeoffset",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "datetimeoffset",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Unit",
                table: "BenchmarkMetrics",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt",
                table: "BenchmarkResults",
                columns: new[] { "HardwareId", "SourceId", "MetricId", "Scenario", "MethodologyVersion", "MeasuredAt" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Benchmark_ValidMeasurement",
                table: "BenchmarkResults",
                sql: "[Value] >= 0 AND [SampleCount] > 0");
        }
    }
}
