using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleEntryPlanItemRef : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProgramCoursePlanItemId",
                table: "ScheduleEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_ProgramCoursePlanItemId",
                table: "ScheduleEntries",
                column: "ProgramCoursePlanItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleEntries_ProgramCoursePlanItems_ProgramCoursePlanItemId",
                table: "ScheduleEntries",
                column: "ProgramCoursePlanItemId",
                principalTable: "ProgramCoursePlanItems",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleEntries_ProgramCoursePlanItems_ProgramCoursePlanItemId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_ProgramCoursePlanItemId",
                table: "ScheduleEntries");

            migrationBuilder.DropColumn(
                name: "ProgramCoursePlanItemId",
                table: "ScheduleEntries");
        }
    }
}
