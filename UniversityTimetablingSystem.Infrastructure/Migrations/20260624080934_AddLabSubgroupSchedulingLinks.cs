using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLabSubgroupSchedulingLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TimetableLabSubgroupId",
                table: "UnscheduledSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimetableLabSubgroupName",
                table: "UnscheduledSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TimetableLabSubgroupId",
                table: "ScheduleEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId",
                table: "ScheduleEntries",
                column: "TimetableLabSubgroupId");

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleEntries_TimetableLabSubgroups_TimetableLabSubgroupId",
                table: "ScheduleEntries",
                column: "TimetableLabSubgroupId",
                principalTable: "TimetableLabSubgroups",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleEntries_TimetableLabSubgroups_TimetableLabSubgroupId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId",
                table: "ScheduleEntries");

            migrationBuilder.DropColumn(
                name: "TimetableLabSubgroupId",
                table: "UnscheduledSessions");

            migrationBuilder.DropColumn(
                name: "TimetableLabSubgroupName",
                table: "UnscheduledSessions");

            migrationBuilder.DropColumn(
                name: "TimetableLabSubgroupId",
                table: "ScheduleEntries");
        }
    }
}
