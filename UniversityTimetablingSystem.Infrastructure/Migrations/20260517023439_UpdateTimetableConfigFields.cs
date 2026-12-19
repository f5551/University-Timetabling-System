using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateTimetableConfigFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedTimeSlotIds",
                table: "Timetables",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AvoidConsecutiveHeavySessions",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AvoidSameCourseSameDay",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "BalanceSessionsAcrossWeek",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GenerationBehavior",
                table: "Timetables",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "MaxHoursPerGroupPerDay",
                table: "Timetables",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "PreferMorningSlots",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RespectInstructorAvailability",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RespectRoomCapacity",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RespectRoomType",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SelectedGroupIds",
                table: "Timetables",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StudyYear",
                table: "Timetables",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsManualOverride",
                table: "ScheduleEntries",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowedTimeSlotIds",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "AvoidConsecutiveHeavySessions",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "AvoidSameCourseSameDay",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "BalanceSessionsAcrossWeek",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "GenerationBehavior",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "MaxHoursPerGroupPerDay",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "PreferMorningSlots",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "RespectInstructorAvailability",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "RespectRoomCapacity",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "RespectRoomType",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "SelectedGroupIds",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "StudyYear",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "IsManualOverride",
                table: "ScheduleEntries");
        }
    }
}
