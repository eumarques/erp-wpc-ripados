using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ComprasCondicaoParcelas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ContasPagar_Valor",
                table: "ContasPagar");

            migrationBuilder.AddColumn<int>(
                name: "Parcela",
                table: "ContasPagar",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalParcelas",
                table: "ContasPagar",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Condicao",
                table: "Compras",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Compras",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ContasPagar_Valor",
                table: "ContasPagar",
                sql: "\"Valor\" > 0 AND (\"ValorPago\" IS NULL OR \"ValorPago\" >= 0) AND \"Parcela\" BETWEEN 1 AND \"TotalParcelas\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ContasPagar_Valor",
                table: "ContasPagar");

            migrationBuilder.DropColumn(
                name: "Parcela",
                table: "ContasPagar");

            migrationBuilder.DropColumn(
                name: "TotalParcelas",
                table: "ContasPagar");

            migrationBuilder.DropColumn(
                name: "Condicao",
                table: "Compras");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Compras");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ContasPagar_Valor",
                table: "ContasPagar",
                sql: "\"Valor\" > 0 AND (\"ValorPago\" IS NULL OR \"ValorPago\" >= 0)");
        }
    }
}
