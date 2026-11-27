using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class AuditoriaTests(ApiFixture api)
{
    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(api.Conexao).Options, TimeProvider.System);

    [Fact]
    public async Task Historicos_sao_imutaveis_no_banco()
    {
        await using var db = Db();
        // Garante que existe ao menos um registro de cada histórico.
        Assert.True(await db.LogsAuditoria.AnyAsync());

        foreach (var sql in new[]
        {
            "UPDATE \"LogsAuditoria\" SET \"Acao\" = 'adulterado'",
            "DELETE FROM \"LogsAuditoria\"",
            "UPDATE \"MovimentacoesEstoque\" SET \"Quantidade\" = 999",
            "DELETE FROM \"LancamentosFinanceiros\"",
        })
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Contains("imutável", ex.MessageText);
        }
    }

    [Fact]
    public async Task Consulta_de_auditoria_filtra_e_exige_permissao()
    {
        var (u, s, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        using var admin = api.NovoCliente();
        await admin.LoginCom2faAsync(u, s, chave!);

        var r = await admin.Http.GetFromJsonAsync<JsonElement>("/api/auditoria?acao=login&tamanho=5");
        Assert.True(r.GetProperty("total").GetInt32() > 0);
        Assert.All(r.GetProperty("itens").EnumerateArray(), i => Assert.Contains("Login", i.GetProperty("acao").GetString()));
        Assert.Contains("Usuario", (await admin.Http.GetFromJsonAsync<string[]>("/api/auditoria/entidades"))!);

        var (u2, s2, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var vendedor = api.NovoCliente();
        (await vendedor.LoginAsync(u2, s2)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.Http.GetAsync("/api/auditoria")).StatusCode);
    }
}
