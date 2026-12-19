using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTimetableHealthTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CriticalIssuesCount",
                table: "Timetables",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "HealthStatus",
                table: "Timetables",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Stale");

            migrationBuilder.AddColumn<bool>(
                name: "IsHealthStale",
                table: "Timetables",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastHealthScanTime",
                table: "Timetables",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnscheduledCount",
                table: "Timetables",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WarningsCount",
                table: "Timetables",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("UPDATE Timetables SET HealthStatus = 'Stale', IsHealthStale = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CriticalIssuesCount",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "HealthStatus",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "IsHealthStale",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "LastHealthScanTime",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "UnscheduledCount",
                table: "Timetables");

            migrationBuilder.DropColumn(
                name: "WarningsCount",
                table: "Timetables");
        }
    }
}
