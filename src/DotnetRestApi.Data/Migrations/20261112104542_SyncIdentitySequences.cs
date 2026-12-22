using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace org.company.data.Migrations
{
    /// <inheritdoc />
    public partial class SyncIdentitySequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Seed rows were inserted with explicit IDs, so the identity sequences still start at 1.
            migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"Products"', 'Id'), (SELECT COALESCE(MAX("Id"), 1) FROM "Products"));""");
            migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"Categories"', 'Id'), (SELECT COALESCE(MAX("Id"), 1) FROM "Categories"));""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
