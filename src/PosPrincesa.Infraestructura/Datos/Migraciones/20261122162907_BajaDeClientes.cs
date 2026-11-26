using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class BajaDeClientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BajaPorUsuarioId",
                table: "Clientes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaBajaUtc",
                table: "Clientes",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoBaja",
                table: "Clientes",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_BajaPorUsuarioId",
                table: "Clientes",
                column: "BajaPorUsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_Clientes_Usuarios_BajaPorUsuarioId",
                table: "Clientes",
                column: "BajaPorUsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Clientes_Usuarios_BajaPorUsuarioId",
                table: "Clientes");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_BajaPorUsuarioId",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "BajaPorUsuarioId",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "FechaBajaUtc",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "MotivoBaja",
                table: "Clientes");
        }
    }
}
