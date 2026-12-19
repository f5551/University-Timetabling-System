using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateInstructorSubmissionSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CollegeIdsJson",
                table: "InstructorProfileSubmissions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepartmentIdsJson",
                table: "InstructorProfileSubmissions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProgramYearsJson",
                table: "InstructorProfileSubmissions",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollegeIdsJson",
                table: "InstructorProfileSubmissions");

            migrationBuilder.DropColumn(
                name: "DepartmentIdsJson",
                table: "InstructorProfileSubmissions");

            migrationBuilder.DropColumn(
                name: "ProgramYearsJson",
                table: "InstructorProfileSubmissions");
        }
    }
}
