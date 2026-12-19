using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase2B_InstructorTBA : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowFallbackDepartmentInstructor",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowUnassignedInstructor",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<int>(
                name: "InstructorId",
                table: "ScheduleEntries",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {


            migrationBuilder.DropColumn(
                name: "AllowFallbackDepartmentInstructor",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "AllowUnassignedInstructor",
                table: "Timetables");

            migrationBuilder.AlterColumn<int>(
                name: "InstructorId",
                table: "ScheduleEntries",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
