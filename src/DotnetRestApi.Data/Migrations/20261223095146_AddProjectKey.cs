using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "Projects",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Projects_Key",
                table: "Projects",
                column: "Key",
                unique: true);

            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    project_id integer;
                    candidate text;
                    attempt integer;
                    violated_constraint text;
                BEGIN
                    FOR project_id IN SELECT "Id" FROM "Projects" ORDER BY "Id" LOOP
                        FOR attempt IN 1..1000 LOOP
                            SELECT string_agg(chr(65 + floor(random() * 26)::integer), '' ORDER BY position)
                            INTO candidate
                            FROM generate_series(1, 5) AS position;
                            BEGIN
                                UPDATE "Projects" SET "Key" = candidate WHERE "Id" = project_id;
                                EXIT;
                            EXCEPTION WHEN unique_violation THEN
                                GET STACKED DIAGNOSTICS violated_constraint = CONSTRAINT_NAME;
                                IF violated_constraint <> 'IX_Projects_Key' OR attempt = 1000 THEN
                                    RAISE;
                                END IF;
                            END;
                        END LOOP;
                    END LOOP;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Key",
                table: "Projects",
                type: "character varying(5)",
                maxLength: 5,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(5)",
                oldMaxLength: 5,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Projects_Key",
                table: "Projects",
                sql: "\"Key\" ~ '^[A-Z]{5}$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Projects_Key",
                table: "Projects");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Projects_Key",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Key",
                table: "Projects");
        }
    }
}
