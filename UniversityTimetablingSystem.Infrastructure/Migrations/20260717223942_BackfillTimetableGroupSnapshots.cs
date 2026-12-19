using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniversityTimetablingSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BackfillTimetableGroupSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TimetableGroupSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimetableId = table.Column<int>(type: "int", nullable: false),
                    StudentGroupId = table.Column<int>(type: "int", nullable: false),
                    ProgramId = table.Column<int>(type: "int", nullable: true),
                    SemesterId = table.Column<int>(type: "int", nullable: true),
                    StudyYear = table.Column<int>(type: "int", nullable: false),
                    Section = table.Column<int>(type: "int", nullable: false),
                    GroupCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GroupName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StudentCountAtGeneration = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimetableGroupSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TimetableGroupSnapshots_Groups_StudentGroupId",
                        column: x => x.StudentGroupId,
                        principalTable: "Groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TimetableGroupSnapshots_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TimetableGroupSnapshots_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TimetableGroupSnapshots_Timetables_TimetableId",
                        column: x => x.TimetableId,
                        principalTable: "Timetables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimetableGroupSnapshots_ProgramId",
                table: "TimetableGroupSnapshots",
                column: "ProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableGroupSnapshots_SemesterId",
                table: "TimetableGroupSnapshots",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableGroupSnapshots_StudentGroupId",
                table: "TimetableGroupSnapshots",
                column: "StudentGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_TimetableGroupSnapshots_TimetableId_StudentGroupId",
                table: "TimetableGroupSnapshots",
                columns: new[] { "TimetableId", "StudentGroupId" },
                unique: true);

            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql(@"
INSERT INTO [TimetableGroupSnapshots] 
(
    [TimetableId],
    [StudentGroupId],
    [ProgramId],
    [SemesterId],
    [StudyYear],
    [Section],
    [GroupCode],
    [GroupName],
    [StudentCountAtGeneration],
    [CreatedAt]
)
SELECT DISTINCT
    t.[Id],
    g.[Id],
    g.[ProgramId],
    g.[SemesterId],
    g.[Year],
    g.[Section],
    g.[Code],
    g.[Name],
    g.[StudentsCount],
    GETUTCDATE()
FROM [Timetables] t
JOIN [Groups] g
    ON g.[SemesterId] = t.[SemesterId]
    AND (t.[ProgramId] IS NULL OR g.[ProgramId] = t.[ProgramId])
    AND (t.[StudyYear] IS NULL OR t.[StudyYear] = 0 OR g.[Year] = t.[StudyYear])
WHERE
    NOT EXISTS (
        SELECT 1
        FROM [TimetableGroupSnapshots] s
        WHERE s.[TimetableId] = t.[Id]
          AND s.[StudentGroupId] = g.[Id]
    )
    AND (
        (
            (t.[SelectedGroupIds] IS NULL OR LTRIM(RTRIM(t.[SelectedGroupIds])) = '')
            AND g.[IsActive] = 1
        )
        OR
        (
            t.[SelectedGroupIds] IS NOT NULL
            AND LTRIM(RTRIM(t.[SelectedGroupIds])) <> ''
            AND EXISTS (
                SELECT 1
                FROM STRING_SPLIT(t.[SelectedGroupIds], ',') val
                WHERE TRY_CAST(LTRIM(RTRIM(val.value)) AS INT) = g.[Id]
            )
        )
    );
                ");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimetableGroupSnapshots");
        }
    }
}
