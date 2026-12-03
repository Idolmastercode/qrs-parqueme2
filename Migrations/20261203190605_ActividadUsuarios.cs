using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qrs_back.Api.Migrations
{
    /// <inheritdoc />
    public partial class ActividadUsuarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "UltimaActividadEn",
                table: "Usuarios",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UltimaActividadEn",
                table: "Usuarios");
        }
    }
}
