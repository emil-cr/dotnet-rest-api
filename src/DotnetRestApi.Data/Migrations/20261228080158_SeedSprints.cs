using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class SeedSprints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $seed$
                DECLARE
                    target_project_id integer;
                BEGIN
                    SELECT "Id" INTO target_project_id
                    FROM "Projects"
                    WHERE "NormalizedName" = lower('Dot net rest api project');
                    IF target_project_id IS NULL THEN
                        RAISE EXCEPTION 'Cannot seed sprints: Dot net rest api project was not found';
                    END IF;

                    INSERT INTO "Sprints" ("Name", "StartDate", "EndDate", "State", "ProjectId")
                    SELECT sprint.name, sprint.start_date, sprint.start_date + 13,
                        CASE
                            WHEN CURRENT_DATE < sprint.start_date THEN 'New'
                            WHEN CURRENT_DATE > sprint.start_date + 13 THEN 'Closed'
                            ELSE 'Active'
                        END,
                        target_project_id
                    FROM (VALUES
                        ('Guinness', DATE '2026-11-03'),
                        ('Pilsner Urquell', DATE '2026-11-17'),
                        ('Heineken', DATE '2026-12-01'),
                        ('Peroni', DATE '2026-12-15'),
                        ('Asahi', DATE '2026-12-29'),
                        ('Corona', DATE '2027-01-12'),
                        ('Stella Artois', DATE '2027-01-26'),
                        ('Chimay', DATE '2027-02-09'),
                        ('Duvel', DATE '2027-02-23'),
                        ('Sierra Nevada Pale Ale', DATE '2027-03-09'),
                        ('Leffe Blonde', DATE '2027-03-23')
                    ) AS sprint(name, start_date)
                    ORDER BY sprint.start_date
                    ON CONFLICT ("ProjectId", "NormalizedName") DO NOTHING;
                END
                $seed$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Retain sample data to protect subsequent edits.
        }
    }
}
