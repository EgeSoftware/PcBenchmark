using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcBenchmark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageSpecificationEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SpecificationDataSources",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    License = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LicenseUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Revision = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DatasetSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Attribution = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Changes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ImportAllowed = table.Column<bool>(type: "bit", nullable: false),
                    CommercialReuseVerified = table.Column<bool>(type: "bit", nullable: false),
                    UpstreamRightsVerified = table.Column<bool>(type: "bit", nullable: false),
                    PermissionReference = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RightsReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecificationDataSources", x => x.Id);
                    table.CheckConstraint("CK_SpecificationSource_Permission", "[ImportAllowed] = 0 OR ([CommercialReuseVerified] = 1 AND [UpstreamRightsVerified] = 1 AND [PermissionReference] IS NOT NULL AND [RightsReviewedAt] IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "StorageFieldObservations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SourceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ObservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Verified = table.Column<bool>(type: "bit", nullable: false),
                    VerificationReference = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IdentityEvidence = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageFieldObservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorageFieldObservations_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StorageFieldObservations_SpecificationDataSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "SpecificationDataSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpecificationDataSources_Key_DatasetSha256",
                table: "SpecificationDataSources",
                columns: new[] { "Key", "DatasetSha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorageFieldObservations_HardwareId_Field_Verified",
                table: "StorageFieldObservations",
                columns: new[] { "HardwareId", "Field", "Verified" });

            migrationBuilder.CreateIndex(
                name: "IX_StorageFieldObservations_HardwareId_SourceId_ProductId_Field",
                table: "StorageFieldObservations",
                columns: new[] { "HardwareId", "SourceId", "ProductId", "Field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorageFieldObservations_SourceId",
                table: "StorageFieldObservations",
                column: "SourceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorageFieldObservations");

            migrationBuilder.DropTable(
                name: "SpecificationDataSources");
        }
    }
}
