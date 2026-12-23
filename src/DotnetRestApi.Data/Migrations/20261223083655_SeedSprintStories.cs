using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class SeedSprintStories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "Sprints" IN SHARE MODE;
                LOCK TABLE stories IN SHARE ROW EXCLUSIVE MODE;

                DELETE FROM stories WHERE sprint_id IS NOT NULL;

                INSERT INTO stories (name, description, status, project_id, sprint_id, story_points)
                SELECT
                    format('%s %s #%s',
                        (ARRAY['Improve', 'Create', 'Refine', 'Review', 'Extend', 'Simplify', 'Organize', 'Update'])[1 + floor(random() * 8)::integer],
                        (ARRAY['project dashboard', 'sprint planning', 'team workflow', 'story tracking', 'progress reporting', 'project overview', 'work backlog', 'delivery process'])[1 + floor(random() * 8)::integer],
                        item.position),
                    format('As a team member, I want to %s so that %s.',
                        (ARRAY['review the latest work', 'organize project details', 'track sprint progress', 'find important updates', 'manage upcoming tasks', 'share project information', 'prioritize the backlog', 'follow delivery milestones'])[1 + floor(random() * 8)::integer],
                        (ARRAY['the team can plan effectively', 'work is easier to understand', 'progress stays visible', 'important details are accessible', 'the team can collaborate', 'priorities remain clear', 'decisions are informed', 'delivery is easier to follow'])[1 + floor(random() * 8)::integer]),
                    CASE
                        WHEN sprint."EndDate" < CURRENT_DATE THEN 'Closed'
                        WHEN sprint."StartDate" <= CURRENT_DATE THEN 'Development'
                        WHEN item.position % 2 = 0 THEN 'In preparation'
                        ELSE 'New'
                    END,
                    sprint."ProjectId",
                    sprint."Id",
                    item.points
                FROM "Sprints" AS sprint
                CROSS JOIN (VALUES (1, 20), (2, 13), (3, 8), (4, 5), (5, 3), (6, 1))
                    AS item(position, points);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Retain stories to protect later edits; replaced stories cannot be restored.
        }
    }
}
