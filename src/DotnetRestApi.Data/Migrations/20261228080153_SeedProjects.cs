using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class SeedProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "Projects" ("Key", "Name", "Description")
                VALUES
                    ('DFPRJ', 'Default project', 'Default project'),
                    ('DNAPI', 'Dot net rest api project', 'Dot net rest api project')
                ON CONFLICT ("NormalizedName") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Retain sample data to protect subsequent edits.
        }
    }
}
