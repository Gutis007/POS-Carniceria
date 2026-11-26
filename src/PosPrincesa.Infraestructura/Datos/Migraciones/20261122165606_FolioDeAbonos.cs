using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PosPrincesa.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class FolioDeAbonos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Folio",
                table: "Abonos",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // D-61: los abonos que ya existían reciben folio A-0001, A-0002… en el orden en que se
            // registraron, y el contador de la serie A sigue después del último (RN-07).
            migrationBuilder.Sql(
                "UPDATE Abonos SET Folio = (SELECT COUNT(*) FROM Abonos AS a WHERE a.Id <= Abonos.Id);");
            migrationBuilder.Sql(
                "INSERT INTO ContadoresFolio (Serie, Ultimo) " +
                "SELECT 2, (SELECT COUNT(*) FROM Abonos) WHERE NOT EXISTS (SELECT 1 FROM ContadoresFolio WHERE Serie = 2);");

            migrationBuilder.CreateIndex(
                name: "IX_Abonos_Folio",
                table: "Abonos",
                column: "Folio",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Abonos_Folio",
                table: "Abonos");

            migrationBuilder.DropColumn(
                name: "Folio",
                table: "Abonos");
        }
    }
}
