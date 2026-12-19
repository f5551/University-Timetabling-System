using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTimetableScannerPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_GroupId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_InstructorId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_RoomId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId",
                table: "ScheduleEntries");

            migrationBuilder.CreateIndex(
                name: "IX_UnscheduledSessions_TimetableId",
                table: "UnscheduledSessions",
                column: "TimetableId");

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_HealthStatus",
                table: "Timetables",
                column: "HealthStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_IsHealthStale",
                table: "Timetables",
                column: "IsHealthStale");

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_Status",
                table: "Timetables",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Timetables_StudyYear",
                table: "Timetables",
                column: "StudyYear");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_GroupId_Day_TimeSlotId",
                table: "ScheduleEntries",
                columns: new[] { "GroupId", "Day", "TimeSlotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_InstructorId_Day_TimeSlotId",
                table: "ScheduleEntries",
                columns: new[] { "InstructorId", "Day", "TimeSlotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_RoomId_Day_TimeSlotId",
                table: "ScheduleEntries",
                columns: new[] { "RoomId", "Day", "TimeSlotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId_Day_TimeSlotId",
                table: "ScheduleEntries",
                columns: new[] { "TimetableLabSubgroupId", "Day", "TimeSlotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_TimetableId_ConflictType",
                table: "ScheduleConflicts",
                columns: new[] { "TimetableId", "ConflictType" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_TimetableId_Severity",
                table: "ScheduleConflicts",
                columns: new[] { "TimetableId", "Severity" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UnscheduledSessions_TimetableId",
                table: "UnscheduledSessions");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_HealthStatus",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_IsHealthStale",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_Status",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_Timetables_StudyYear",
                table: "Timetables");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_GroupId_Day_TimeSlotId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_InstructorId_Day_TimeSlotId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_RoomId_Day_TimeSlotId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId_Day_TimeSlotId",
                table: "ScheduleEntries");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleConflicts_TimetableId_ConflictType",
                table: "ScheduleConflicts");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleConflicts_TimetableId_Severity",
                table: "ScheduleConflicts");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_GroupId",
                table: "ScheduleEntries",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_InstructorId",
                table: "ScheduleEntries",
                column: "InstructorId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_RoomId",
                table: "ScheduleEntries",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleEntries_TimetableLabSubgroupId",
                table: "ScheduleEntries",
                column: "TimetableLabSubgroupId");
        }
    }
}
