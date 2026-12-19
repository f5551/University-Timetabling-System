using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPerProgramCourseLoad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LabHours",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LabSessionsPerWeek",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LectureHours",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PracticalRoomType",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequiredRoomType",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SessionDurationMinutes",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SessionsPerWeek",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TutorialHours",
                table: "ProgramCoursePlanItems",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
                UPDATE ProgramCoursePlanItems
                SET 
                    LectureHours = c.LectureHours,
                    TutorialHours = c.TutorialHours,
                    LabHours = c.LabHours,
                    SessionsPerWeek = c.SessionsPerWeek,
                    LabSessionsPerWeek = c.LabSessionsPerWeek,
                    SessionDurationMinutes = c.SessionDurationMinutes,
                    RequiredRoomType = c.RequiredRoomType,
                    PracticalRoomType = c.PracticalRoomType
                FROM ProgramCoursePlanItems p
                INNER JOIN Courses c ON p.CourseId = c.Id;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LabHours",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "LabSessionsPerWeek",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "LectureHours",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "PracticalRoomType",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "RequiredRoomType",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "SessionDurationMinutes",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "SessionsPerWeek",
                table: "ProgramCoursePlanItems");

            migrationBuilder.DropColumn(
                name: "TutorialHours",
                table: "ProgramCoursePlanItems");
        }
    }
}
