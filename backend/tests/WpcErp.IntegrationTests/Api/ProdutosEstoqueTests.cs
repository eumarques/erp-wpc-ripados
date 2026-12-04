using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WpcErp.Domain.Sistema;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class ProdutosEstoqueTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static string Unico(string prefixo) => prefixo + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private async Task<ClienteApi> GerenteAsync(bool permitirNegativo = false)
    {
        var permissoes = new List<string>
        {
            Permissoes.ProdutosVisualizar, Permissoes.ProdutosGerenciar,
            Permissoes.EstoqueVisualizar, Permissoes.EstoqueAjustar,
        };
        if (permitirNegativo) permissoes.Add(Permissoes.EstoquePermitirNegativo);
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, permissoes);
        var c = api.NovoCliente();
        (await c.LoginAsync(u, s)).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<Guid> CriarCategoriaAsync(ClienteApi c)
    {
        var r = await c.PostAsync("/api/categorias", new { nome = Unico("Placas ") });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Json(r)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> CriarProdutoAsync(ClienteApi c, Guid categoria, int estoqueInicial, string? sku = null)
    {
        var r = await c.PostAsync("/api/produtos", new
        {
            sku = sku ?? Unico("WPC-"), nome = "Ripado WPC 2,90 m", categoriaId = categoria,
            custoAquisicao = 60.50m, precoVenda = 110.00m, estoqueMinimo = 2, estoqueInicial,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Json(r);
    }

    [Fact]
    public async Task Cadastro_com_estoque_inicial_gera_movimentacao_e_calcula_margem()
    {
        using var c = await GerenteAsync();
        var produto = await CriarProdutoAsync(c, await CriarCategoriaAsync(c), estoqueInicial: 12);

        Assert.Equal(12, produto.GetProperty("quantidadeEstoque").GetInt32());
        Assert.Equal(45.0m, produto.GetProperty("margemPercentual").GetDecimal());

        var id = produto.GetProperty("id").GetGuid();
        var movs = await Json(await c.Http.GetAsync($"/api/estoque/movimentacoes?produtoId={id}"));
        var unica = Assert.Single(movs.GetProperty("itens").EnumerateArray());
        Assert.Equal("Entrada", unica.GetProperty("tipo").GetString());
        Assert.Equal(12, unica.GetProperty("saldoPosterior").GetInt32());
        Assert.False(string.IsNullOrEmpty(unica.GetProperty("usuarioNome").GetString()));
    }

    [Fact]
    public async Task Produto_sem_nome_usa_a_cor_como_nome_e_guarda_unidades_por_caixa()
    {
        using var c = await GerenteAsync();
        var categoria = await CriarCategoriaAsync(c);
        var cor = "Branco Polar " + Unico("");
        var sku = Unico("COR-");
        var r = await c.PostAsync("/api/produtos", new
        {
            sku, codigoCor = $"  {cor} ", unidadesPorCaixa = 16, categoriaId = categoria,
            custoAquisicao = 0m, precoVenda = 69.90m, estoqueMinimo = 0, estoqueInicial = 160,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var produto = await Json(r);
        Assert.Equal(cor, produto.GetProperty("codigoCor").GetString());
        Assert.Equal(cor, produto.GetProperty("nome").GetString());
        Assert.Equal(16, produto.GetProperty("unidadesPorCaixa").GetInt32());
        Assert.Equal(160, produto.GetProperty("quantidadeEstoque").GetInt32());

        var busca = await Json(await c.Http.GetAsync($"/api/produtos?busca={Uri.EscapeDataString(cor.ToLowerInvariant())}"));
        Assert.Equal(sku, Assert.Single(busca.GetProperty("itens").EnumerateArray()).GetProperty("sku").GetString());

        // Edição trocando a cor: o nome acompanha; caixa removida.
        var id = produto.GetProperty("id").GetGuid();
        var edicao = await c.PutAsync($"/api/produtos/{id}", new
        {
            sku, codigoCor = "Imbuia", categoriaId = categoria, custoAquisicao = 0m, precoVenda = 69.90m, estoqueMinimo = 0,
        });
        edicao.EnsureSuccessStatusCode();
        var editado = await Json(edicao);
        Assert.Equal("Imbuia", editado.GetProperty("nome").GetString());
        Assert.Equal(JsonValueKind.Null, editado.GetProperty("unidadesPorCaixa").ValueKind);

        // Sem nome e sem cor: rejeitado.
        var semCor = await c.PostAsync("/api/produtos", new
        {
            sku = Unico("SEM-"), categoriaId = categoria, custoAquisicao = 0m, precoVenda = 1m, estoqueMinimo = 0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, semCor.StatusCode);
    }

    [Fact]
    public async Task Sku_duplicado_retorna_409_mesmo_com_caixa_diferente()
    {
        using var c = await GerenteAsync();
        var categoria = await CriarCategoriaAsync(c);
        var sku = Unico("DUP-");
        await CriarProdutoAsync(c, categoria, 0, sku);

        var r = await c.PostAsync("/api/produtos", new
        {
            sku = sku.ToLowerInvariant(), nome = "Outro", categoriaId = categoria, custoAquisicao = 1, precoVenda = 2, estoqueMinimo = 0,
        });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }

    [Fact]
    public async Task Edicao_nao_altera_saldo_e_validacao_rejeita_preco_negativo()
    {
        using var c = await GerenteAsync();
        var categoria = await CriarCategoriaAsync(c);
        var p = await CriarProdutoAsync(c, categoria, 7);
        var id = p.GetProperty("id").GetGuid();

        var invalido = await c.PutAsync($"/api/produtos/{id}", new
        {
            sku = p.GetProperty("sku").GetString(), nome = "X", categoriaId = categoria, custoAquisicao = 1, precoVenda = -5, estoqueMinimo = 0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var ok = await c.PutAsync($"/api/produtos/{id}", new
        {
            sku = p.GetProperty("sku").GetString(), nome = "Ripado WPC Ipê", categoriaId = categoria,
            custoAquisicao = 70m, precoVenda = 129.90m, estoqueMinimo = 3,
        });
        ok.EnsureSuccessStatusCode();
        var atualizado = await Json(ok);
        Assert.Equal("Ripado WPC Ipê", atualizado.GetProperty("nome").GetString());
        Assert.Equal(7, atualizado.GetProperty("quantidadeEstoque").GetInt32());
    }

    [Fact]
    public async Task Ajuste_exige_justificativa_e_nao_deixa_estoque_negativo_sem_permissao()
    {
        using var c = await GerenteAsync();
        var id = (await CriarProdutoAsync(c, await CriarCategoriaAsync(c), 3)).GetProperty("id").GetGuid();

        var semJustificativa = await c.PostAsync("/api/estoque/ajustes",
            new { produtoId = id, tipo = "Saida", quantidade = 1, justificativa = "" });
        Assert.Equal(HttpStatusCode.BadRequest, semJustificativa.StatusCode);

        var negativo = await c.PostAsync("/api/estoque/ajustes",
            new { produtoId = id, tipo = "Saida", quantidade = 5, justificativa = "Avaria no transporte" });
        Assert.Equal(HttpStatusCode.Conflict, negativo.StatusCode);

        var ok = await c.PostAsync("/api/estoque/ajustes",
            new { produtoId = id, tipo = "Saida", quantidade = 2, justificativa = "Avaria no transporte" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Equal(1, (await Json(ok)).GetProperty("saldoPosterior").GetInt32());
    }

    [Fact]
    public async Task Com_permissao_especifica_o_estoque_pode_ficar_negativo()
    {
        using var c = await GerenteAsync(permitirNegativo: true);
        var id = (await CriarProdutoAsync(c, await CriarCategoriaAsync(c), 1)).GetProperty("id").GetGuid();

        var r = await c.PostAsync("/api/estoque/ajustes",
            new { produtoId = id, tipo = "Saida", quantidade = 3, justificativa = "Correção de inventário" });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(-2, (await Json(r)).GetProperty("saldoPosterior").GetInt32());
    }

    [Fact]
    public async Task Ajustes_simultaneos_nunca_vendem_mais_que_o_saldo()
    {
        using var c = await GerenteAsync();
        var id = (await CriarProdutoAsync(c, await CriarCategoriaAsync(c), 5)).GetProperty("id").GetGuid();
        await c.ObterTokenXsrfAsync();

        // 12 requisições paralelas tentando retirar 1 unidade cada, com saldo 5.
        var tarefas = Enumerable.Range(0, 12).Select(_ => c.PostAsync("/api/estoque/ajustes",
            new { produtoId = id, tipo = "Saida", quantidade = 1, justificativa = "Teste de concorrência" }));
        var respostas = await Task.WhenAll(tarefas);

        Assert.Equal(5, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, respostas.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var produto = await Json(await c.Http.GetAsync($"/api/produtos/{id}"));
        Assert.Equal(0, produto.GetProperty("quantidadeEstoque").GetInt32());

        var movs = await Json(await c.Http.GetAsync($"/api/estoque/movimentacoes?produtoId={id}&tamanho=100"));
        var saldos = movs.GetProperty("itens").EnumerateArray()
            .Where(m => m.GetProperty("tipo").GetString() == "Saida")
            .Select(m => m.GetProperty("saldoPosterior").GetInt32()).Order().ToList();
        Assert.Equal([0, 1, 2, 3, 4], saldos); // histórico consistente, sem saldo repetido
    }

    [Fact]
    public async Task Vendedor_ve_produtos_sem_custo_e_nao_pode_ajustar()
    {
        using var gerente = await GerenteAsync();
        var sku = Unico("VIS-");
        await CriarProdutoAsync(gerente, await CriarCategoriaAsync(gerente), 4, sku);

        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var vendedor = api.NovoCliente();
        (await vendedor.LoginAsync(u, s)).EnsureSuccessStatusCode();

        var lista = await Json(await vendedor.Http.GetAsync($"/api/produtos?busca={sku}"));
        var item = Assert.Single(lista.GetProperty("itens").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("custoAquisicao").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("margemPercentual").ValueKind);

        var ajuste = await vendedor.PostAsync("/api/estoque/ajustes",
            new { produtoId = item.GetProperty("id").GetGuid(), tipo = "Entrada", quantidade = 1, justificativa = "Tentativa" });
        Assert.Equal(HttpStatusCode.Forbidden, ajuste.StatusCode);
    }

    [Fact]
    public async Task Busca_trata_curingas_como_texto_e_filtra_abaixo_do_minimo()
    {
        using var c = await GerenteAsync();
        var categoria = await CriarCategoriaAsync(c);
        var prefixo = Unico("BX");
        await CriarProdutoAsync(c, categoria, 10, prefixo + "-OK");
        await CriarProdutoAsync(c, categoria, 1, prefixo + "-BAIXO"); // mínimo 2

        var curinga = await Json(await c.Http.GetAsync("/api/produtos?busca=%25"));
        Assert.Equal(0, curinga.GetProperty("total").GetInt32());

        var baixo = await Json(await c.Http.GetAsync($"/api/produtos?busca={prefixo}&somenteAbaixoMinimo=true"));
        var item = Assert.Single(baixo.GetProperty("itens").EnumerateArray());
        Assert.EndsWith("-BAIXO", item.GetProperty("sku").GetString());
    }

    [Fact]
    public async Task Produto_desativado_some_da_lista_padrao()
    {
        using var c = await GerenteAsync();
        var p = await CriarProdutoAsync(c, await CriarCategoriaAsync(c), 0);
        var sku = p.GetProperty("sku").GetString();
        (await c.PostAsync($"/api/produtos/{p.GetProperty("id").GetGuid()}/situacao", new { ativo = false })).EnsureSuccessStatusCode();

        Assert.Equal(0, (await Json(await c.Http.GetAsync($"/api/produtos?busca={sku}"))).GetProperty("total").GetInt32());
        Assert.Equal(1, (await Json(await c.Http.GetAsync($"/api/produtos?busca={sku}&ativo=false"))).GetProperty("total").GetInt32());
    }

    private static async Task<HttpResponseMessage> EnviarFotoAsync(ClienteApi c, Guid id, byte[] bytes)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, $"/api/produtos/{id}/foto") { Content = new ByteArrayContent(bytes) };
        req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        req.Headers.Add("X-XSRF-TOKEN", await c.ObterTokenXsrfAsync());
        return await c.Http.SendAsync(req);
    }

    [Fact]
    public async Task Foto_do_produto_aceita_so_imagem_fica_em_cache_e_pode_ser_removida()
    {
        using var c = await GerenteAsync();
        var id = (await CriarProdutoAsync(c, await CriarCategoriaAsync(c), estoqueInicial: 0)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await c.Http.GetAsync($"/api/produtos/{id}/foto")).StatusCode);

        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 0xFF, 0xD9];
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarFotoAsync(c, id, "<script>"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarFotoAsync(c, id, new byte[1024 * 1024 + 1])).StatusCode);

        var salvo = await EnviarFotoAsync(c, id, jpeg);
        Assert.Equal(HttpStatusCode.OK, salvo.StatusCode);
        var versao = (await Json(salvo)).GetProperty("fotoVersao").GetString();
        Assert.False(string.IsNullOrEmpty(versao));

        var foto = await c.Http.GetAsync($"/api/produtos/{id}/foto?v={versao}");
        Assert.Equal("image/jpeg", foto.Content.Headers.ContentType?.MediaType);
        Assert.Equal(jpeg, await foto.Content.ReadAsByteArrayAsync());
        Assert.Contains("immutable", foto.Headers.CacheControl?.ToString());
        Assert.Equal(versao, (await Json(await c.Http.GetAsync($"/api/produtos/{id}"))).GetProperty("fotoVersao").GetString());

        // Vendedor (só visualiza) vê a foto, mas não troca.
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var vendedor = api.NovoCliente();
        (await vendedor.LoginAsync(u, s)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await vendedor.Http.GetAsync($"/api/produtos/{id}/foto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarFotoAsync(vendedor, id, jpeg)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await c.EnviarAsync(HttpMethod.Delete, $"/api/produtos/{id}/foto")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.Http.GetAsync($"/api/produtos/{id}/foto")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Json(await c.Http.GetAsync($"/api/produtos/{id}"))).GetProperty("fotoVersao").ValueKind);
    }
}
