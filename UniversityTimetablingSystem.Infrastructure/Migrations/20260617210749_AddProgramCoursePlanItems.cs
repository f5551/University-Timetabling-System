using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProgramCoursePlanItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramCoursePlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    ProgramId = table.Column<int>(type: "int", nullable: false),
                    StudyYear = table.Column<int>(type: "int", nullable: false),
                    SemesterId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCoursePlanItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramCoursePlanItems_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramCoursePlanItems_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramCoursePlanItems_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCoursePlanItems_CourseId_ProgramId_StudyYear_SemesterId",
                table: "ProgramCoursePlanItems",
                columns: new[] { "CourseId", "ProgramId", "StudyYear", "SemesterId" },
                unique: true,
                filter: "[SemesterId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCoursePlanItems_ProgramId",
                table: "ProgramCoursePlanItems",
                column: "ProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCoursePlanItems_SemesterId",
                table: "ProgramCoursePlanItems",
                column: "SemesterId");

            migrationBuilder.Sql(@"
                -- Insert for courses WITH CourseSemesters
                INSERT INTO ProgramCoursePlanItems (CourseId, ProgramId, StudyYear, SemesterId, IsActive, CreatedAt)
                SELECT DISTINCT cp.CourseId, cp.ProgramId, c.StudyYear, cs.SemesterId, 1, GETUTCDATE()
                FROM CoursePrograms cp
                JOIN Courses c ON cp.CourseId = c.Id
                JOIN CourseSemesters cs ON c.Id = cs.CourseId
                WHERE NOT EXISTS (
                    SELECT 1 FROM ProgramCoursePlanItems p 
                    WHERE p.CourseId = cp.CourseId 
                      AND p.ProgramId = cp.ProgramId 
                      AND p.StudyYear = c.StudyYear 
                      AND p.SemesterId = cs.SemesterId
                );

                -- Insert for courses WITHOUT CourseSemesters
                INSERT INTO ProgramCoursePlanItems (CourseId, ProgramId, StudyYear, SemesterId, IsActive, CreatedAt)
                SELECT DISTINCT cp.CourseId, cp.ProgramId, c.StudyYear, NULL, 1, GETUTCDATE()
                FROM CoursePrograms cp
                JOIN Courses c ON cp.CourseId = c.Id
                WHERE NOT EXISTS (
                    SELECT 1 FROM CourseSemesters cs WHERE cs.CourseId = c.Id
                )
                AND NOT EXISTS (
                    SELECT 1 FROM ProgramCoursePlanItems p 
                    WHERE p.CourseId = cp.CourseId 
                      AND p.ProgramId = cp.ProgramId 
                      AND p.StudyYear = c.StudyYear 
                      AND p.SemesterId IS NULL
                );
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramCoursePlanItems");
        }
    }
}
