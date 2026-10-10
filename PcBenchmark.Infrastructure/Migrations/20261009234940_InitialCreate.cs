using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcBenchmark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BenchmarkMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    MeasurementType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    HardwareKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    HigherIsBetter = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BenchmarkMetrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BenchmarkSources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReferenceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BenchmarkSources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Brands",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Manufacturers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Manufacturers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Hardware",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Model = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BrandId = table.Column<int>(type: "int", nullable: false),
                    ManufacturerId = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hardware", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hardware_Brands_BrandId",
                        column: x => x.BrandId,
                        principalTable: "Brands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Hardware_Manufacturers_ManufacturerId",
                        column: x => x.ManufacturerId,
                        principalTable: "Manufacturers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BenchmarkResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    MetricId = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    SampleCount = table.Column<int>(type: "int", nullable: false),
                    Scenario = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    MethodologyVersion = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    MeasuredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BenchmarkResults", x => x.Id);
                    table.CheckConstraint("CK_Benchmark_ValidMeasurement", "[Value] >= 0 AND [SampleCount] > 0");
                    table.ForeignKey(
                        name: "FK_BenchmarkResults_BenchmarkMetrics_MetricId",
                        column: x => x.MetricId,
                        principalTable: "BenchmarkMetrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BenchmarkResults_BenchmarkSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "BenchmarkSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BenchmarkResults_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CpuSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    Cores = table.Column<int>(type: "int", nullable: true),
                    Threads = table.Column<int>(type: "int", nullable: true),
                    BaseClockGhz = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: true),
                    BoostClockGhz = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: true),
                    PowerWatts = table.Column<int>(type: "int", nullable: true),
                    Socket = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CpuSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Cpu_Positive", "([Cores] IS NULL OR [Cores] > 0) AND ([Threads] IS NULL OR [Threads] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0) AND ([BaseClockGhz] IS NULL OR [BaseClockGhz] > 0) AND ([BoostClockGhz] IS NULL OR [BoostClockGhz] > 0)");
                    table.ForeignKey(
                        name: "FK_CpuSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GpuSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    VramGb = table.Column<int>(type: "int", nullable: true),
                    MemoryBusBits = table.Column<int>(type: "int", nullable: true),
                    MemoryType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PowerWatts = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GpuSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Gpu_Positive", "([VramGb] IS NULL OR [VramGb] > 0) AND ([MemoryBusBits] IS NULL OR [MemoryBusBits] > 0) AND ([PowerWatts] IS NULL OR [PowerWatts] > 0)");
                    table.ForeignKey(
                        name: "FK_GpuSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HardwareTranslation",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HardwareTranslation", x => new { x.HardwareId, x.Culture });
                    table.ForeignKey(
                        name: "FK_HardwareTranslation_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MotherboardSpecification",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    Socket = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    MemoryType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    FormFactor = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MotherboardSpecification", x => x.HardwareId);
                    table.ForeignKey(
                        name: "FK_MotherboardSpecification_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PopularComparisons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LeftHardwareId = table.Column<int>(type: "int", nullable: false),
                    RightHardwareId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PopularComparisons", x => x.Id);
                    table.CheckConstraint("CK_Comparison_DifferentHardware", "[LeftHardwareId] <> [RightHardwareId]");
                    table.ForeignKey(
                        name: "FK_PopularComparisons_Hardware_LeftHardwareId",
                        column: x => x.LeftHardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PopularComparisons_Hardware_RightHardwareId",
                        column: x => x.RightHardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RamSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    CapacityGb = table.Column<int>(type: "int", nullable: true),
                    MemoryType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    SpeedMtPerSecond = table.Column<int>(type: "int", nullable: true),
                    ModuleCount = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RamSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Ram_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([SpeedMtPerSecond] IS NULL OR [SpeedMtPerSecond] > 0) AND ([ModuleCount] IS NULL OR [ModuleCount] > 0)");
                    table.ForeignKey(
                        name: "FK_RamSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SsdSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    CapacityGb = table.Column<int>(type: "int", nullable: true),
                    Interface = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    FormFactor = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReadMegabytesPerSecond = table.Column<int>(type: "int", nullable: true),
                    WriteMegabytesPerSecond = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SsdSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Ssd_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)");
                    table.ForeignKey(
                        name: "FK_SsdSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkMetrics_Key",
                table: "BenchmarkMetrics",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_HardwareId_SourceId_MetricId_Scenario_MethodologyVersion_MeasuredAt",
                table: "BenchmarkResults",
                columns: new[] { "HardwareId", "SourceId", "MetricId", "Scenario", "MethodologyVersion", "MeasuredAt" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_MetricId",
                table: "BenchmarkResults",
                column: "MetricId");

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkResults_SourceId",
                table: "BenchmarkResults",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_BenchmarkSources_Name",
                table: "BenchmarkSources",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Brands_Name",
                table: "Brands",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Hardware_BrandId",
                table: "Hardware",
                column: "BrandId");

            migrationBuilder.CreateIndex(
                name: "IX_Hardware_Kind_IsPublished_Model",
                table: "Hardware",
                columns: new[] { "Kind", "IsPublished", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_Hardware_ManufacturerId",
                table: "Hardware",
                column: "ManufacturerId");

            migrationBuilder.CreateIndex(
                name: "IX_Hardware_Slug",
                table: "Hardware",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Manufacturers_Name",
                table: "Manufacturers",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PopularComparisons_IsPublished_SortOrder",
                table: "PopularComparisons",
                columns: new[] { "IsPublished", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_PopularComparisons_LeftHardwareId_RightHardwareId",
                table: "PopularComparisons",
                columns: new[] { "LeftHardwareId", "RightHardwareId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PopularComparisons_RightHardwareId",
                table: "PopularComparisons",
                column: "RightHardwareId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BenchmarkResults");

            migrationBuilder.DropTable(
                name: "CpuSpecifications");

            migrationBuilder.DropTable(
                name: "GpuSpecifications");

            migrationBuilder.DropTable(
                name: "HardwareTranslation");

            migrationBuilder.DropTable(
                name: "MotherboardSpecification");

            migrationBuilder.DropTable(
                name: "PopularComparisons");

            migrationBuilder.DropTable(
                name: "RamSpecifications");

            migrationBuilder.DropTable(
                name: "SsdSpecifications");

            migrationBuilder.DropTable(
                name: "BenchmarkMetrics");

            migrationBuilder.DropTable(
                name: "BenchmarkSources");

            migrationBuilder.DropTable(
                name: "Hardware");

            migrationBuilder.DropTable(
                name: "Brands");

            migrationBuilder.DropTable(
                name: "Manufacturers");
        }
    }
}
