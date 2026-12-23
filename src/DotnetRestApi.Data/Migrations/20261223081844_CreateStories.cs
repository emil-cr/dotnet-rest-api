using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class CreateStories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Sprints_Id_ProjectId",
                table: "Sprints",
                columns: new[] { "Id", "ProjectId" });

            migrationBuilder.CreateTable(
                name: "stories",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "New"),
                    project_id = table.Column<int>(type: "integer", nullable: false),
                    sprint_id = table.Column<int>(type: "integer", nullable: true),
                    story_points = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stories", x => x.id);
                    table.CheckConstraint("stories_nonnegative_points", "story_points >= 0");
                    table.CheckConstraint("stories_valid_status", "status IN ('New', 'In preparation', 'Development', 'Test', 'Completed', 'Closed')");
                    table.ForeignKey(
                        name: "fk_stories_project",
                        column: x => x.project_id,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stories_sprint",
                        columns: x => new { x.sprint_id, x.project_id },
                        principalTable: "Sprints",
                        principalColumns: new[] { "Id", "ProjectId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stories_project_id",
                table: "stories",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_stories_sprint_id_project_id",
                table: "stories",
                columns: new[] { "sprint_id", "project_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stories");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Sprints_Id_ProjectId",
                table: "Sprints");
        }
    }
}
