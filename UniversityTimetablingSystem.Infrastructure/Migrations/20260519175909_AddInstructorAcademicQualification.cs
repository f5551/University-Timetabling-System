using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInstructorAcademicQualification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AcademicQualification",
                table: "Instructors",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SemesterId",
                table: "InstructorProfileSubmissions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstructorProfileSubmissions_SemesterId",
                table: "InstructorProfileSubmissions",
                column: "SemesterId");

            migrationBuilder.AddForeignKey(
                name: "FK_InstructorProfileSubmissions_Semesters_SemesterId",
                table: "InstructorProfileSubmissions",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InstructorProfileSubmissions_Semesters_SemesterId",
                table: "InstructorProfileSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_InstructorProfileSubmissions_SemesterId",
                table: "InstructorProfileSubmissions");

            migrationBuilder.DropColumn(
                name: "AcademicQualification",
                table: "Instructors");

            migrationBuilder.DropColumn(
                name: "SemesterId",
                table: "InstructorProfileSubmissions");
        }
    }
}
