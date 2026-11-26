using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class EscalaInterfazD96 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EscalaInterfaz",
                table: "Configuracion",
                type: "INTEGER",
                nullable: false,
                // D-96: la base que ya existe queda con el tamaño predeterminado, no en 0.
                defaultValue: 90);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EscalaInterfaz",
                table: "Configuracion");
        }
    }
}
