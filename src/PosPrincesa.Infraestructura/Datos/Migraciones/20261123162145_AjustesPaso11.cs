using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class AjustesPaso11 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AnchoPapelMm",
                table: "Configuracion",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Impresora",
                table: "Configuracion",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UltimoRespaldoExternoUtc",
                table: "Configuracion",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnchoPapelMm",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "Impresora",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "UltimoRespaldoExternoUtc",
                table: "Configuracion");
        }
    }
}
