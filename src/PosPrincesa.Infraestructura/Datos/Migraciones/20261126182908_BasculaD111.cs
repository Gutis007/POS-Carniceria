using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class BasculaD111 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BasculaBaudios",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                // D-111: la velocidad más común en básculas; las bases que ya existen no quedan en 0.
                defaultValue: 9600);

            migrationBuilder.AddColumn<string>(
                name: "BasculaComando",
                table: "Configuracion",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BasculaPuerto",
                table: "Configuracion",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BasculaBaudios",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "BasculaComando",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "BasculaPuerto",
                table: "Configuracion");
        }
    }
}
