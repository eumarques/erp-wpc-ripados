using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WpcErp.Infrastructure.Persistencia.Migrations
{
    /// <summary>
    /// Torna os registros de auditoria e o histórico de estoque imutáveis no próprio banco:
    /// UPDATE/DELETE são recusados por gatilho, mesmo que a aplicação (ou alguém com o usuário dela) tente.
    /// </summary>
    public partial class AuditoriaImutavel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION impedir_alteracao_historico() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Registro histórico imutável: % não permitido em %', TG_OP, TG_TABLE_NAME
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_logs_auditoria_imutavel
                    BEFORE UPDATE OR DELETE ON "LogsAuditoria"
                    FOR EACH ROW EXECUTE FUNCTION impedir_alteracao_historico();

                CREATE TRIGGER trg_movimentacoes_estoque_imutavel
                    BEFORE UPDATE OR DELETE ON "MovimentacoesEstoque"
                    FOR EACH ROW EXECUTE FUNCTION impedir_alteracao_historico();

                CREATE TRIGGER trg_lancamentos_financeiros_imutavel
                    BEFORE UPDATE OR DELETE ON "LancamentosFinanceiros"
                    FOR EACH ROW EXECUTE FUNCTION impedir_alteracao_historico();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_lancamentos_financeiros_imutavel ON "LancamentosFinanceiros";
                DROP TRIGGER IF EXISTS trg_movimentacoes_estoque_imutavel ON "MovimentacoesEstoque";
                DROP TRIGGER IF EXISTS trg_logs_auditoria_imutavel ON "LogsAuditoria";
                DROP FUNCTION IF EXISTS impedir_alteracao_historico();
                """);
        }
    }
}
