using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class TipoClientePredeterminado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TipoClientePredeterminadoId",
                table: "Configuracion",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Configuracion_TipoClientePredeterminadoId",
                table: "Configuracion",
                column: "TipoClientePredeterminadoId");

            migrationBuilder.AddForeignKey(
                name: "FK_Configuracion_TiposCliente_TipoClientePredeterminadoId",
                table: "Configuracion",
                column: "TipoClientePredeterminadoId",
                principalTable: "TiposCliente",
                principalColumn: "Id");

            // D-51: en bases que ya existían, las ventas empiezan con el tipo Mostrador de la semilla.
            migrationBuilder.Sql(
                "UPDATE Configuracion SET TipoClientePredeterminadoId = " +
                "(SELECT Id FROM TiposCliente WHERE Nombre = 'Mostrador') WHERE TipoClientePredeterminadoId IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Configuracion_TiposCliente_TipoClientePredeterminadoId",
                table: "Configuracion");

            migrationBuilder.DropIndex(
                name: "IX_Configuracion_TipoClientePredeterminadoId",
                table: "Configuracion");

            migrationBuilder.DropColumn(
                name: "TipoClientePredeterminadoId",
                table: "Configuracion");
        }
    }
}
