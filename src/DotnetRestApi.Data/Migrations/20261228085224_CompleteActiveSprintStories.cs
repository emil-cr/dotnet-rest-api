using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class CompleteActiveSprintStories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE stories AS story
                SET status = 'Completed'
                FROM "Sprints" AS sprint
                WHERE story.sprint_id = sprint."Id"
                  AND story.project_id = sprint."ProjectId"
                  AND sprint."State" = 'Active'
                  AND story.status <> 'Completed';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Previous statuses cannot be recovered; retain the completed statuses.
        }
    }
}
