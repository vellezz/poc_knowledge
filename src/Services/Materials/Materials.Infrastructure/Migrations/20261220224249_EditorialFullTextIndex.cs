using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EditorialFullTextIndex : Migration
    {
        // The panel may look for text with the full-text index (EditorialSearch:Engine = FullText). A server without the
        // feature gets nothing here; after installing it, run the same statements by hand (README, "Wyszukiwanie w panelu").
        // A full-text index cannot be created inside a transaction.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(FullTextIndex.Create, suppressTransaction: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(FullTextIndex.Drop, suppressTransaction: true);
        }
    }
}
