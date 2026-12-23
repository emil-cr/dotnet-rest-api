using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class SeedDefaultProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "Projects" ("Name", "Description")
                VALUES
                    ('Default project', 'Default project'),
                    ('Dot net rest api project', 'Dot net rest api project')
                ON CONFLICT ("NormalizedName") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Existing or subsequently edited projects must not be deleted on rollback.
        }
    }
}
