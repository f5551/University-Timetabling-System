using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UniversityTimetablingSystem.Infrastructure.Data;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260529000000_AddGenerationRunsAndUnscheduledSessions")]
    public partial class AddGenerationRunsAndUnscheduledSessions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GenerationRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimetableId = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TriggeredByUserId = table.Column<int>(type: "int", nullable: true),
                    TriggeredByUsername = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    GenerationBehavior = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Running"),
                    TotalRequiredSessions = table.Column<int>(type: "int", nullable: false),
                    TotalScheduledSessions = table.Column<int>(type: "int", nullable: false),
                    TotalUnscheduledSessions = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GenerationRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GenerationRuns_Timetables_TimetableId",
                        column: x => x.TimetableId,
                        principalTable: "Timetables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UnscheduledSessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GenerationRunId = table.Column<int>(type: "int", nullable: false),
                    TimetableId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: true),
                    CourseCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CourseName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    StudentGroupId = table.Column<int>(type: "int", nullable: true),
                    StudentGroupCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    StudentGroupName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    InstructorId = table.Column<int>(type: "int", nullable: true),
                    InstructorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SessionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Unknown"),
                    SessionIndex = table.Column<int>(type: "int", nullable: true),
                    RequiredRoomType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FailureReasonCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "Unknown"),
                    FailureReasonTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FailureReasonDetails = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TriedDaysCount = table.Column<int>(type: "int", nullable: false),
                    TriedTimeSlotsCount = table.Column<int>(type: "int", nullable: false),
                    TriedRoomsCount = table.Column<int>(type: "int", nullable: false),
                    TriedInstructorsCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnscheduledSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnscheduledSessions_GenerationRuns_GenerationRunId",
                        column: x => x.GenerationRunId,
                        principalTable: "GenerationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UnscheduledSessions_Timetables_TimetableId",
                        column: x => x.TimetableId,
                        principalTable: "Timetables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GenerationRuns_TimetableId_StartedAt",
                table: "GenerationRuns",
                columns: new[] { "TimetableId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UnscheduledSessions_FailureReasonCode",
                table: "UnscheduledSessions",
                column: "FailureReasonCode");

            migrationBuilder.CreateIndex(
                name: "IX_UnscheduledSessions_GenerationRunId",
                table: "UnscheduledSessions",
                column: "GenerationRunId");

            migrationBuilder.CreateIndex(
                name: "IX_UnscheduledSessions_TimetableId_GenerationRunId",
                table: "UnscheduledSessions",
                columns: new[] { "TimetableId", "GenerationRunId" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "UnscheduledSessions");
            migrationBuilder.DropTable(name: "GenerationRuns");
        }
    }
}
