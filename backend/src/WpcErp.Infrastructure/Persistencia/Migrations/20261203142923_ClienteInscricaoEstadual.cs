using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ClienteInscricaoEstadual : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InscricaoEstadual",
                table: "Clientes",
                type: "character varying(14)",
                maxLength: 14,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InscricaoEstadual",
                table: "Clientes");
        }
    }
}
