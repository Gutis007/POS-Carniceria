using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class DisenoTicketD115 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DisenoTicket",
                table: "Configuracion",
                type: "TEXT",
                nullable: false,
                defaultValue: "{\"Orden\":[\"Encabezado\",\"DatosVenta\",\"Productos\",\"Totales\",\"Pie\"],\"MostrarFechaHora\":true,\"MostrarCajero\":true,\"MostrarCliente\":true,\"MostrarPrecioUnitario\":true,\"MostrarPago\":true,\"MostrarCambio\":true,\"NombreGrande\":true,\"TotalGrande\":true,\"AlineacionEncabezado\":\"Centrado\",\"AlineacionPie\":\"Centrado\"}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DisenoTicket",
                table: "Configuracion");
        }
    }
}
