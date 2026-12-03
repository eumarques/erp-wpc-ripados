using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ProdutoUnidadesPorCaixa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UnidadesPorCaixa",
                table: "Produtos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Produtos_UnidadesPorCaixa",
                table: "Produtos",
                sql: "\"UnidadesPorCaixa\" IS NULL OR \"UnidadesPorCaixa\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Produtos_UnidadesPorCaixa",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "UnidadesPorCaixa",
                table: "Produtos");
        }
    }
}
