using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class PrefixStoryNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "Projects" IN SHARE MODE;
                LOCK TABLE stories IN SHARE ROW EXCLUSIVE MODE;

                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM stories AS story
                        JOIN "Projects" AS project ON project."Id" = story.project_id
                        WHERE NOT starts_with(story.name, project."Key" || ': ')
                          AND char_length(project."Key" || ': ' || story.name) > 200
                    ) THEN
                        RAISE EXCEPTION 'Cannot prefix story names: at least one name would exceed 200 characters.';
                    END IF;
                END $$;

                UPDATE stories AS story
                SET name = project."Key" || ': ' || story.name
                FROM "Projects" AS project
                WHERE story.project_id = project."Id"
                  AND NOT starts_with(story.name, project."Key" || ': ');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Retain names because existing or subsequently edited prefixes cannot be distinguished.
        }
    }
}
