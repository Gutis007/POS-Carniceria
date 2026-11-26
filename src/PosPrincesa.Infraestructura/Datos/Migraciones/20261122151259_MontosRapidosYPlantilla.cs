using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class MontosRapidosYPlantilla : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "MontoRapido1",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                defaultValue: 50000L); // D-43: $500 en centavos, como en el prototipo

            migrationBuilder.AddColumn<long>(
                name: "MontoRapido2",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                defaultValue: 100000L); // D-43: $1,000 en centavos, como en el prototipo

            migrationBuilder.AddColumn<long>(
                name: "MontoRapido3",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                defaultValue: 150000L); // D-43: $1,500 en centavos, como en el prototipo

            migrationBuilder.AddColumn<bool>(
                name: "PlantillaUsada",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MontoRapido1",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "MontoRapido2",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "MontoRapido3",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "PlantillaUsada",
                table: "Configuracion");
        }
    }
}
