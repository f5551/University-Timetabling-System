using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleConflictsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "DepartmentId",
                table: "Programs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "CollegeId",
                table: "Departments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateTable(
                name: "ScheduleConflicts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimetableId = table.Column<int>(type: "int", nullable: false),
                    ConflictType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SuggestedAction = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AffectedCourseId = table.Column<int>(type: "int", nullable: true),
                    AffectedInstructorId = table.Column<int>(type: "int", nullable: true),
                    AffectedRoomId = table.Column<int>(type: "int", nullable: true),
                    AffectedGroupId = table.Column<int>(type: "int", nullable: true),
                    AffectedTimeSlotId = table.Column<int>(type: "int", nullable: true),
                    DayOfWeek = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ConflictDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FirstScheduleEntryId = table.Column<int>(type: "int", nullable: true),
                    SecondScheduleEntryId = table.Column<int>(type: "int", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResolvedByUserId = table.Column<int>(type: "int", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleConflicts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Courses_AffectedCourseId",
                        column: x => x.AffectedCourseId,
                        principalTable: "Courses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Groups_AffectedGroupId",
                        column: x => x.AffectedGroupId,
                        principalTable: "Groups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Instructors_AffectedInstructorId",
                        column: x => x.AffectedInstructorId,
                        principalTable: "Instructors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Rooms_AffectedRoomId",
                        column: x => x.AffectedRoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_ScheduleEntries_FirstScheduleEntryId",
                        column: x => x.FirstScheduleEntryId,
                        principalTable: "ScheduleEntries",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_ScheduleEntries_SecondScheduleEntryId",
                        column: x => x.SecondScheduleEntryId,
                        principalTable: "ScheduleEntries",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_TimeSlots_AffectedTimeSlotId",
                        column: x => x.AffectedTimeSlotId,
                        principalTable: "TimeSlots",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Timetables_TimetableId",
                        column: x => x.TimetableId,
                        principalTable: "Timetables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_AffectedCourseId",
                table: "ScheduleConflicts",
                column: "AffectedCourseId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_AffectedGroupId",
                table: "ScheduleConflicts",
                column: "AffectedGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_AffectedInstructorId",
                table: "ScheduleConflicts",
                column: "AffectedInstructorId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_AffectedRoomId",
                table: "ScheduleConflicts",
                column: "AffectedRoomId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_AffectedTimeSlotId",
                table: "ScheduleConflicts",
                column: "AffectedTimeSlotId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_FirstScheduleEntryId",
                table: "ScheduleConflicts",
                column: "FirstScheduleEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_ResolvedByUserId",
                table: "ScheduleConflicts",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_SecondScheduleEntryId",
                table: "ScheduleConflicts",
                column: "SecondScheduleEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_TimetableId",
                table: "ScheduleConflicts",
                column: "TimetableId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScheduleConflicts");

            migrationBuilder.AlterColumn<int>(
                name: "DepartmentId",
                table: "Programs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CollegeId",
                table: "Departments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
