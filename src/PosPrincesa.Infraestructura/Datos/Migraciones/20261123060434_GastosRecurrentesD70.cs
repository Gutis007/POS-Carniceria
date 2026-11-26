using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class GastosRecurrentesD70 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "GastosRecurrentes",
                type: "INTEGER",
                nullable: false,
                defaultValue: true); // Los que ya existían siguen activos.

            migrationBuilder.AddColumn<int>(
                name: "FormaPagoHabitual",
                table: "GastosRecurrentes",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Proveedor",
                table: "GastosRecurrentes",
                type: "TEXT",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProximoPago",
                table: "GastosRecurrentes",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Activo",
                table: "GastosRecurrentes");

            migrationBuilder.DropColumn(
                name: "FormaPagoHabitual",
                table: "GastosRecurrentes");

            migrationBuilder.DropColumn(
                name: "Proveedor",
                table: "GastosRecurrentes");

            migrationBuilder.DropColumn(
                name: "ProximoPago",
                table: "GastosRecurrentes");
        }
    }
}
