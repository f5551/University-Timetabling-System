using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeparateTheoryPracticalInstructors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CourseInstructors_CourseId_InstructorId",
                table: "CourseInstructors");

            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                table: "CourseInstructors",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SessionType",
                table: "CourseInstructors",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_CourseInstructors_CourseId_InstructorId_SessionType",
                table: "CourseInstructors",
                columns: new[] { "CourseId", "InstructorId", "SessionType" },
                unique: true);

            // Data Migration: Translate existing Course.AssignedInstructorId to CourseInstructors
            migrationBuilder.Sql(@"
                -- Theory instructors (SessionType = 0)
                INSERT INTO CourseInstructors (CourseId, InstructorId, SessionType, IsPrimary)
                SELECT Id, AssignedInstructorId, 0, 1
                FROM Courses
                WHERE AssignedInstructorId IS NOT NULL 
                  AND (LectureHours > 0 OR TutorialHours > 0)
                  AND NOT EXISTS (
                      SELECT 1 FROM CourseInstructors 
                      WHERE CourseId = Courses.Id AND InstructorId = Courses.AssignedInstructorId AND SessionType = 0
                  );

                -- Practical instructors (SessionType = 1)
                INSERT INTO CourseInstructors (CourseId, InstructorId, SessionType, IsPrimary)
                SELECT Id, AssignedInstructorId, 1, 1
                FROM Courses
                WHERE AssignedInstructorId IS NOT NULL 
                  AND LabHours > 0
                  AND NOT EXISTS (
                      SELECT 1 FROM CourseInstructors 
                      WHERE CourseId = Courses.Id AND InstructorId = Courses.AssignedInstructorId AND SessionType = 1
                  );

                -- If a Course has LabHours > 0, duplicate its existing Theory (SessionType=0) CourseInstructors into Practical (SessionType=1)
                INSERT INTO CourseInstructors (CourseId, InstructorId, SessionType, IsPrimary)
                SELECT ci.CourseId, ci.InstructorId, 1, ci.IsPrimary
                FROM CourseInstructors ci
                JOIN Courses c ON c.Id = ci.CourseId
                WHERE ci.SessionType = 0 AND c.LabHours > 0
                  AND NOT EXISTS (
                      SELECT 1 FROM CourseInstructors ci2 
                      WHERE ci2.CourseId = ci.CourseId AND ci2.InstructorId = ci.InstructorId AND ci2.SessionType = 1
                  );
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CourseInstructors_CourseId_InstructorId_SessionType",
                table: "CourseInstructors");

            migrationBuilder.DropColumn(
                name: "IsPrimary",
                table: "CourseInstructors");

            migrationBuilder.DropColumn(
                name: "SessionType",
                table: "CourseInstructors");

            migrationBuilder.CreateIndex(
                name: "IX_CourseInstructors_CourseId_InstructorId",
                table: "CourseInstructors",
                columns: new[] { "CourseId", "InstructorId" },
                unique: true);
        }
    }
}
