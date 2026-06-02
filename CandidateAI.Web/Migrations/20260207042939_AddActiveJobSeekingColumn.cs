using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CandidateAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddActiveJobSeekingColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SavedCandidates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FullName = table.Column<string>(type: "TEXT", nullable: true),
                    JobTitle = table.Column<string>(type: "TEXT", nullable: true),
                    LinkedinUrl = table.Column<string>(type: "TEXT", nullable: true),
                    Summary = table.Column<string>(type: "TEXT", nullable: true),
                    SkillsJson = table.Column<string>(type: "TEXT", nullable: true),
                    DateSaved = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedCandidates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SavedSearches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SearchName = table.Column<string>(type: "TEXT", nullable: true),
                    MandatorySkillsJson = table.Column<string>(type: "TEXT", nullable: true),
                    OptionalSkillsJson = table.Column<string>(type: "TEXT", nullable: true),
                    MinExperience = table.Column<int>(type: "INTEGER", nullable: true),
                    ActiveJobSeeking = table.Column<bool>(type: "INTEGER", nullable: false),
                    LocationJson = table.Column<string>(type: "TEXT", nullable: true),
                    DateSaved = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedSearches", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavedCandidates");

            migrationBuilder.DropTable(
                name: "SavedSearches");
        }
    }
}
