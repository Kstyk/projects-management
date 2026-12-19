using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectsManagement.Data.Migrations
{
    /// <inheritdoc />
    public partial class ResourceRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CpuLimitPercent",
                table: "Projects",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemoryLimitMegabytes",
                table: "Projects",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ResourceRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProcessName = table.Column<string>(type: "TEXT", maxLength: 260, nullable: false, collation: "NOCASE"),
                    Priority = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    EfficiencyMode = table.Column<bool>(type: "INTEGER", nullable: true),
                    MemoryPriority = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceRules", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRules_ProcessName",
                table: "ResourceRules",
                column: "ProcessName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceRules");

            migrationBuilder.DropColumn(
                name: "CpuLimitPercent",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "MemoryLimitMegabytes",
                table: "Projects");
        }
    }
}
