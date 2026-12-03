using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class VendaAcrescimoRestricao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Acrescimo",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas",
                sql: "\"Subtotal\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0 AND \"Desconto\" <= \"Subtotal\" AND \"DescontoPix\" >= 0 AND \"DescontoPix\" <= \"Desconto\" AND \"Acrescimo\" >= 0 AND \"Total\" = \"Subtotal\" - \"Desconto\" + \"Acrescimo\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Acrescimo",
                table: "Vendas",
                sql: "\"Acrescimo\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Valores",
                table: "Vendas",
                sql: "\"Subtotal\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0 AND \"Desconto\" <= \"Subtotal\" AND \"DescontoPix\" >= 0 AND \"DescontoPix\" <= \"Desconto\" AND \"Total\" = \"Subtotal\" - \"Desconto\"");
        }
    }
}
