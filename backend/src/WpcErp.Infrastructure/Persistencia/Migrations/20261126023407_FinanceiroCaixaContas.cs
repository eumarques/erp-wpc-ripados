using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class FinanceiroCaixaContas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "ContasReceber",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "ContasPagar",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Caixas",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.InsertData(
                table: "CategoriasFinanceiras",
                columns: new[] { "Id", "Ativo", "AtualizadoEm", "AtualizadoPorId", "CriadoEm", "CriadoPorId", "Nome", "Tipo" },
                values: new object[] { new Guid("0193a000-0000-7000-8000-000000000201"), true, null, null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Suprimento e sangria de caixa", 3 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "CategoriasFinanceiras",
                keyColumn: "Id",
                keyValue: new Guid("0193a000-0000-7000-8000-000000000201"));

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "ContasReceber");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "ContasPagar");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Caixas");
        }
    }
}
