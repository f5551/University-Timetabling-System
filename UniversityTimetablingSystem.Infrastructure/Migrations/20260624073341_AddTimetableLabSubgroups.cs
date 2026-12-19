using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTimetableLabSubgroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TimetableLabSubgroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimetableId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    ProgramId = table.Column<int>(type: "int", nullable: false),
                    SemesterId = table.Column<int>(type: "int", nullable: false),
                    StudyYear = table.Column<int>(type: "int", nullable: true),
                    OriginalStudentGroupId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    StudentCount = table.Column<int>(type: "int", nullable: false),
                    SessionKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PracticalInstructorId = table.Column<int>(type: "int", nullable: true),
                    RecommendedRoomId = table.Column<int>(type: "int", nullable: true),
                    RecommendedRoomCapacity = table.Column<int>(type: "int", nullable: true),
                    EffectiveLabCapacity = table.Column<int>(type: "int", nullable: false),
                    WastedSeats = table.Column<int>(type: "int", nullable: false),
                    IsSplitRequired = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimetableLabSubgroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Groups_OriginalStudentGroupId",
                        column: x => x.OriginalStudentGroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Instructors_PracticalInstructorId",
                        column: x => x.PracticalInstructorId,
                        principalTable: "Instructors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Rooms_RecommendedRoomId",
                        column: x => x.RecommendedRoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TimetableLabSubgroups_Timetables_TimetableId",
                        column: x => x.TimetableId,
                        principalTable: "Timetables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_CourseId",
                table: "TimetableLabSubgroups",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_OriginalStudentGroupId",
                table: "TimetableLabSubgroups",
                column: "OriginalStudentGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_PracticalInstructorId",
                table: "TimetableLabSubgroups",
                column: "PracticalInstructorId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_ProgramId",
                table: "TimetableLabSubgroups",
                column: "ProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_RecommendedRoomId",
                table: "TimetableLabSubgroups",
                column: "RecommendedRoomId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_SemesterId",
                table: "TimetableLabSubgroups",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_TimetableId",
                table: "TimetableLabSubgroups",
                column: "TimetableId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_TimetableId_CourseId_OriginalStudentGroupId",
                table: "TimetableLabSubgroups",
                columns: new[] { "TimetableId", "CourseId", "OriginalStudentGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_TimetableLabSubgroups_TimetableId_CourseId_OriginalStudentGroupId_Sequence",
                table: "TimetableLabSubgroups",
                columns: new[] { "TimetableId", "CourseId", "OriginalStudentGroupId", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimetableLabSubgroups");
        }
    }
}
