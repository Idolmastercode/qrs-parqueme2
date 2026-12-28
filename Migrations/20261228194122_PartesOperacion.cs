using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qrs_back.Api.Migrations
{
    /// <inheritdoc />
    public partial class PartesOperacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Parte",
                table: "Ordenes",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Parte",
                table: "Ordenes");
        }
    }
}
