using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qrs_back.Api.Migrations
{
    /// <inheritdoc />
    public partial class CatalogosYAjustes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PrecioDefaultCentavos",
                table: "Proveedores",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Ajustes",
                columns: table => new
                {
                    Clave = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Valor = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ajustes", x => x.Clave);
                });

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 1,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 2,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 3,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 4,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 5,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 6,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 7,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 8,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 9,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 10,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 11,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 12,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 13,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 14,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 15,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 16,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 17,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 18,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 19,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 20,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 21,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 22,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 23,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 24,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 25,
                column: "PrecioDefaultCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "Proveedores",
                keyColumn: "Id",
                keyValue: 26,
                column: "PrecioDefaultCentavos",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ajustes");

            migrationBuilder.DropColumn(
                name: "PrecioDefaultCentavos",
                table: "Proveedores");
        }
    }
}
