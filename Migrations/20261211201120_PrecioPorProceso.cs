using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qrs_back.Api.Migrations
{
    /// <inheritdoc />
    public partial class PrecioPorProceso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrecioDefaultCentavos",
                table: "Proveedores");

            migrationBuilder.AddColumn<long>(
                name: "PrecioCentavos",
                table: "ProveedorProcesos",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 1, 1 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 4, 2 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 3, 3 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 4 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 5 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 6 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 7 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 8 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 9 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 10 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 11 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 12 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 13 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 14 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 15 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 16 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 17 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 18 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 19 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 20 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 2, 21 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 1, 22 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 1, 23 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 1, 24 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 3, 25 },
                column: "PrecioCentavos",
                value: null);

            migrationBuilder.UpdateData(
                table: "ProveedorProcesos",
                keyColumns: new[] { "ProcesoId", "ProveedorId" },
                keyValues: new object[] { 3, 26 },
                column: "PrecioCentavos",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrecioCentavos",
                table: "ProveedorProcesos");

            migrationBuilder.AddColumn<long>(
                name: "PrecioDefaultCentavos",
                table: "Proveedores",
                type: "INTEGER",
                nullable: true);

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
    }
}
