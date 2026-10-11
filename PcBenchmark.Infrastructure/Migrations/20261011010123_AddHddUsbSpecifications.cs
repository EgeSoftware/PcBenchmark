using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcBenchmark.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHddUsbSpecifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HddSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    CapacityGb = table.Column<int>(type: "int", nullable: true),
                    Rpm = table.Column<int>(type: "int", nullable: true),
                    ConnectionBus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    CacheMb = table.Column<int>(type: "int", nullable: true),
                    FormFactor = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReadMegabytesPerSecond = table.Column<int>(type: "int", nullable: true),
                    WriteMegabytesPerSecond = table.Column<int>(type: "int", nullable: true),
                    RecordingTechnology = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HddSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Hdd_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([Rpm] IS NULL OR [Rpm] > 0) AND ([CacheMb] IS NULL OR [CacheMb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)");
                    table.ForeignKey(
                        name: "FK_HddSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UsbSpecifications",
                columns: table => new
                {
                    HardwareId = table.Column<int>(type: "int", nullable: false),
                    CapacityGb = table.Column<int>(type: "int", nullable: true),
                    UsbStandard = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    UsbStandardOriginal = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Connector = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReadMegabytesPerSecond = table.Column<int>(type: "int", nullable: true),
                    WriteMegabytesPerSecond = table.Column<int>(type: "int", nullable: true),
                    DeviceClass = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsbSpecifications", x => x.HardwareId);
                    table.CheckConstraint("CK_Usb_Positive", "([CapacityGb] IS NULL OR [CapacityGb] > 0) AND ([ReadMegabytesPerSecond] IS NULL OR [ReadMegabytesPerSecond] > 0) AND ([WriteMegabytesPerSecond] IS NULL OR [WriteMegabytesPerSecond] > 0)");
                    table.ForeignKey(
                        name: "FK_UsbSpecifications_Hardware_HardwareId",
                        column: x => x.HardwareId,
                        principalTable: "Hardware",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HddSpecifications");

            migrationBuilder.DropTable(
                name: "UsbSpecifications");
        }
    }
}
