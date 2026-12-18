using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qrs_back.Api.Migrations
{
    /// <inheritdoc />
    public partial class V101 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Almacen",
                table: "Procesos",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Procesos",
                keyColumn: "Id",
                keyValue: 1,
                column: "Almacen",
                value: null);

            migrationBuilder.UpdateData(
                table: "Procesos",
                keyColumn: "Id",
                keyValue: 2,
                column: "Almacen",
                value: null);

            migrationBuilder.UpdateData(
                table: "Procesos",
                keyColumn: "Id",
                keyValue: 3,
                column: "Almacen",
                value: null);

            migrationBuilder.UpdateData(
                table: "Procesos",
                keyColumn: "Id",
                keyValue: 4,
                column: "Almacen",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Almacen",
                table: "Procesos");
        }
    }
}
