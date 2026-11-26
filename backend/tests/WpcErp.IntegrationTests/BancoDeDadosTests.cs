using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests;

[Collection(BancoCollection.Nome)]
public sealed class BancoDeDadosTests(BancoFixture banco)
{
    private static async Task<Produto> CriarProdutoAsync(AppDbContext db, string? sku = null)
    {
        var categoria = new Categoria { Nome = "Cat " + Guid.NewGuid().ToString("N")[..8] };
        var produto = new Produto
        {
            Sku = sku ?? "SKU-" + Guid.NewGuid().ToString("N")[..8],
            Nome = "Placa WPC",
            Categoria = categoria,
            CustoAquisicao = 50.10m,
            PrecoVenda = 89.90m,
        };
        produto.Movimentar(TipoMovimentacao.Entrada, 10, OrigemMovimentacao.AjusteManual, null, "teste", Guid.Empty, DateTime.UtcNow);
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return produto;
    }

    [Fact]
    public async Task Modelo_nao_tem_alteracoes_sem_migration()
    {
        await using var db = banco.CriarContexto();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task Seed_cria_configuracoes_e_categorias_financeiras()
    {
        await using var db = banco.CriarContexto();
        var pix = await db.Configuracoes.SingleAsync(c => c.Chave == ChavesConfiguracao.DescontoPixPercentual);
        Assert.Equal("5.00", pix.Valor);
        Assert.True(await db.CategoriasFinanceiras.AnyAsync(c => c.Id == CategoriasFinanceirasPadrao.Vendas));
    }

    [Fact]
    public async Task Valores_monetarios_sao_gravados_sem_perda_de_precisao()
    {
        await using var db = banco.CriarContexto();
        var produto = await CriarProdutoAsync(db);

        await using var db2 = banco.CriarContexto();
        var lido = await db2.Produtos.SingleAsync(p => p.Id == produto.Id);
        Assert.Equal(50.10m, lido.CustoAquisicao);
        Assert.Equal(89.90m, lido.PrecoVenda);
        Assert.NotEqual(default, lido.CriadoEm);
    }

    [Fact]
    public async Task Sku_duplicado_e_rejeitado()
    {
        await using var db = banco.CriarContexto();
        var sku = "DUP-" + Guid.NewGuid().ToString("N")[..8];
        await CriarProdutoAsync(db, sku);

        await using var db2 = banco.CriarContexto();
        await Assert.ThrowsAsync<DbUpdateException>(() => CriarProdutoAsync(db2, sku));
    }

    [Fact]
    public async Task Preco_negativo_e_rejeitado_pelo_banco()
    {
        await using var db = banco.CriarContexto();
        var produto = await CriarProdutoAsync(db);
        produto.PrecoVenda = -1;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Atualizacao_concorrente_do_estoque_e_detectada()
    {
        await using var db = banco.CriarContexto();
        var produto = await CriarProdutoAsync(db);

        await using var a = banco.CriarContexto();
        await using var b = banco.CriarContexto();
        var pa = await a.Produtos.SingleAsync(p => p.Id == produto.Id);
        var pb = await b.Produtos.SingleAsync(p => p.Id == produto.Id);

        pa.Movimentar(TipoMovimentacao.Saida, 8, OrigemMovimentacao.Venda, null, null, Guid.Empty, DateTime.UtcNow);
        await a.SaveChangesAsync();

        // Usaria o saldo antigo (10) e venderia 8 de novo.
        pb.Movimentar(TipoMovimentacao.Saida, 8, OrigemMovimentacao.Venda, null, null, Guid.Empty, DateTime.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    [Fact]
    public async Task Movimentacao_com_quantidade_zero_e_rejeitada()
    {
        await using var db = banco.CriarContexto();
        var produto = await CriarProdutoAsync(db);
        var usuario = new Usuario { NomeCompleto = "Teste", UserName = "u" + Guid.NewGuid().ToString("N") };
        db.Users.Add(usuario);
        db.MovimentacoesEstoque.Add(new MovimentacaoEstoque
        {
            ProdutoId = produto.Id, Tipo = TipoMovimentacao.Entrada, Origem = OrigemMovimentacao.AjusteManual,
            Quantidade = 0, UsuarioId = usuario.Id, Data = DateTime.UtcNow, Justificativa = "teste",
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Apenas_um_caixa_aberto_por_vez()
    {
        await using var db = banco.CriarContexto();
        var usuario = new Usuario { NomeCompleto = "Caixa", UserName = "c" + Guid.NewGuid().ToString("N") };
        db.Users.Add(usuario);
        // Garante que não há caixa aberto de outro teste.
        await db.Caixas.Where(c => c.Status == StatusCaixa.Aberto)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, StatusCaixa.Fechado));
        db.Caixas.Add(new Caixa { AbertoEm = DateTime.UtcNow, AbertoPorId = usuario.Id });
        await db.SaveChangesAsync();

        db.Caixas.Add(new Caixa { AbertoEm = DateTime.UtcNow, AbertoPorId = usuario.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public void Entidades_do_dominio_nao_excluem_em_cascata()
    {
        using var db = banco.CriarContexto();
        var cascatas = db.Model.GetEntityTypes()
            .Where(e => e.ClrType.Namespace!.StartsWith("WpcErp.Domain"))
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => !fk.IsOwnership && fk.DeleteBehavior == DeleteBehavior.Cascade)
            .Select(fk => fk.ToString())
            .ToList();
        Assert.Empty(cascatas);
    }
}
