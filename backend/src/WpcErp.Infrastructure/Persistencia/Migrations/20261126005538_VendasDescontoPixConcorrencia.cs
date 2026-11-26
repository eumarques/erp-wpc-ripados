using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class VendasDescontoPixConcorrencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas");

            migrationBuilder.AddColumn<decimal>(
                name: "DescontoPix",
                table: "Vendas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Vendas",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_Data",
                table: "Vendas",
                column: "Data");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas",
                sql: "\"Subtotal\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0 AND \"Desconto\" <= \"Subtotal\" AND \"DescontoPix\" >= 0 AND \"DescontoPix\" <= \"Desconto\" AND \"Total\" = \"Subtotal\" - \"Desconto\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vendas_Data",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "DescontoPix",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Vendas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas",
                sql: "\"Subtotal\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0 AND \"Desconto\" <= \"Subtotal\"");
        }
    }
}
