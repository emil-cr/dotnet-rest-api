using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class RestrictStoryPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "stories_nonnegative_points",
                table: "stories");

            migrationBuilder.AddCheckConstraint(
                name: "stories_valid_points",
                table: "stories",
                sql: "story_points IN (1, 2, 3, 5, 8, 13, 20)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "stories_valid_points",
                table: "stories");

            migrationBuilder.AddCheckConstraint(
                name: "stories_nonnegative_points",
                table: "stories",
                sql: "story_points >= 0");
        }
    }
}
