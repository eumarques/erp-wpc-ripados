using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ComissaoVendedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vendas_VendedorId",
                table: "Vendas");

            migrationBuilder.AddColumn<decimal>(
                name: "ComissaoPercentual",
                table: "Vendas",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ComissaoValor",
                table: "Vendas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ComissaoPercentual",
                table: "AspNetUsers",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_VendedorId_Data",
                table: "Vendas",
                columns: new[] { "VendedorId", "Data" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Comissao",
                table: "Vendas",
                sql: "\"ComissaoPercentual\" BETWEEN 0 AND 100 AND \"ComissaoValor\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_Comissao",
                table: "AspNetUsers",
                sql: "\"ComissaoPercentual\" BETWEEN 0 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Vendas_VendedorId_Data",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Comissao",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Comissao",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ComissaoPercentual",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "ComissaoValor",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "ComissaoPercentual",
                table: "AspNetUsers");

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_VendedorId",
                table: "Vendas",
                column: "VendedorId");
        }
    }
}
