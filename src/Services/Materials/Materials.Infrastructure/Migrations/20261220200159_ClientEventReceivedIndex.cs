using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ClientEventReceivedIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_pcevt_pcevt_received_at",
                schema: "materials",
                table: "pcevt_processed_client_event",
                column: "pcevt_received_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_pcevt_pcevt_received_at",
                schema: "materials",
                table: "pcevt_processed_client_event");
        }
    }
}
