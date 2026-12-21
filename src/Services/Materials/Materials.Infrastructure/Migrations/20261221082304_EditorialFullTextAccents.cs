using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EditorialFullTextAccents : Migration
    {
        // The catalogue stops telling letters with Polish marks from plain ones, as the other engines of the panel do.
        // The statements are the ones that create the index; they change only what is not yet as it should be.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(FullTextIndex.Create, suppressTransaction: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
