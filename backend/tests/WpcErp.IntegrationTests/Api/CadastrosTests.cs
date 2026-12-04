using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WpcErp.Domain.Sistema;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class CadastrosTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Gera CPF válido aleatório (dígitos verificadores calculados).</summary>
    internal static string Cpf()
    {
        var d = Enumerable.Range(0, 9).Select(_ => Random.Shared.Next(10)).ToList();
        for (var t = 9; t < 11; t++)
        {
            var soma = d.Select((x, i) => x * (t + 1 - i)).Sum();
            var r = soma % 11;
            d.Add(r < 2 ? 0 : 11 - r);
        }
        return string.Concat(d);
    }

    private async Task<ClienteApi> LogarAsync(params string[] permissoes)
    {
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, permissoes);
        var c = api.NovoCliente();
        (await c.LoginAsync(u, s)).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Cliente_valida_documento_impede_duplicidade_e_mascara_cpf_na_lista()
    {
        using var c = await LogarAsync(Permissoes.ClientesVisualizar, Permissoes.ClientesGerenciar);
        var cpf = Cpf();

        var invalido = await c.PostAsync("/api/clientes", new { nome = "João", documento = "123.456.789-00" });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var criado = await c.PostAsync("/api/clientes", new
        {
            nome = "Maria Silva", tipoPessoa = "Fisica", documento = cpf, telefone = "(11) 98888-7777", email = "MARIA@Exemplo.com",
            endereco = new { cep = "01310-100", cidade = "São Paulo", uf = "sp" }, consentimentoLgpd = true,
        });
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var cliente = await Json(criado);
        Assert.Equal(cpf, cliente.GetProperty("documento").GetString());
        Assert.Equal("11988887777", cliente.GetProperty("telefone").GetString());
        Assert.Equal("maria@exemplo.com", cliente.GetProperty("email").GetString());
        Assert.Equal("SP", cliente.GetProperty("endereco").GetProperty("uf").GetString());
        Assert.NotEqual(JsonValueKind.Null, cliente.GetProperty("consentimentoLgpdEm").ValueKind);

        var duplicado = await c.PostAsync("/api/clientes", new { nome = "Outra", documento = cpf });
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        var lista = await Json(await c.Http.GetAsync($"/api/clientes?busca={cpf[3..9]}"));
        var item = Assert.Single(lista.GetProperty("itens").EnumerateArray());
        Assert.StartsWith("***.", item.GetProperty("documentoMascarado").GetString());
    }

    [Fact]
    public async Task Inscricao_estadual_so_para_pessoa_juridica_numeros_ou_isento()
    {
        using var c = await LogarAsync(Permissoes.ClientesVisualizar, Permissoes.ClientesGerenciar);

        var pj = await Json(await c.PostAsync("/api/clientes", new { nome = "Empresa A", tipoPessoa = "Juridica", inscricaoEstadual = "90.123.456-78" }));
        Assert.Equal("9012345678", pj.GetProperty("inscricaoEstadual").GetString());

        var isento = await Json(await c.PostAsync("/api/clientes", new { nome = "Empresa B", tipoPessoa = "Juridica", inscricaoEstadual = " isento " }));
        Assert.Equal("ISENTO", isento.GetProperty("inscricaoEstadual").GetString());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsync("/api/clientes", new { nome = "Pessoa", tipoPessoa = "Fisica", inscricaoEstadual = "123456" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsync("/api/clientes", new { nome = "Empresa C", tipoPessoa = "Juridica", inscricaoEstadual = "12AB34" })).StatusCode);
    }

    [Fact]
    public async Task Cep_valida_formato_e_avisa_quando_servico_esta_fora()
    {
        using var c = await LogarAsync(Permissoes.ClientesVisualizar);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Http.GetAsync("/api/cep/123")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await c.Http.GetAsync("/api/cep/86071-140")).StatusCode);
        using var anonimo = api.NovoCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.Http.GetAsync("/api/cep/86071140")).StatusCode);
    }

    [Fact]
    public async Task Quem_so_consulta_ve_cpf_mascarado_e_nao_altera()
    {
        using var gerente = await LogarAsync(Permissoes.ClientesVisualizar, Permissoes.ClientesGerenciar);
        var id = (await Json(await gerente.PostAsync("/api/clientes", new { nome = "Cliente X", documento = Cpf() })))
            .GetProperty("id").GetGuid();

        using var leitor = await LogarAsync(Permissoes.ClientesVisualizar);
        var detalhe = await Json(await leitor.Http.GetAsync($"/api/clientes/{id}"));
        Assert.StartsWith("***.", detalhe.GetProperty("documento").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.PutAsync($"/api/clientes/{id}", new { nome = "Mudou" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leitor.Http.GetAsync($"/api/clientes/{id}/exportar")).StatusCode);
    }

    [Fact]
    public async Task Anonimizacao_remove_dados_pessoais_e_exige_permissao_especifica()
    {
        using var gerente = await LogarAsync(Permissoes.ClientesVisualizar, Permissoes.ClientesGerenciar);
        var id = (await Json(await gerente.PostAsync("/api/clientes", new
        {
            nome = "Pessoa Real", documento = Cpf(), email = "real@exemplo.com", telefone = "11999998888",
        }))).GetProperty("id").GetGuid();

        var exportado = await gerente.Http.GetAsync($"/api/clientes/{id}/exportar");
        Assert.Equal("application/json", exportado.Content.Headers.ContentType?.MediaType);
        Assert.Contains("real@exemplo.com", await exportado.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await gerente.PostAsync($"/api/clientes/{id}/anonimizar")).StatusCode);

        using var dpo = await LogarAsync(Permissoes.ClientesVisualizar, Permissoes.ClientesAnonimizar);
        Assert.Equal(HttpStatusCode.NoContent, (await dpo.PostAsync($"/api/clientes/{id}/anonimizar")).StatusCode);

        var depois = await Json(await gerente.Http.GetAsync($"/api/clientes/{id}"));
        Assert.Equal("Cliente anonimizado", depois.GetProperty("nome").GetString());
        Assert.Equal(JsonValueKind.Null, depois.GetProperty("documento").ValueKind);
        Assert.Equal(JsonValueKind.Null, depois.GetProperty("email").ValueKind);
        Assert.False(depois.GetProperty("ativo").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await gerente.PutAsync($"/api/clientes/{id}", new { nome = "Volta" })).StatusCode);
    }

    [Fact]
    public async Task Fornecedor_crud_e_consulta_liberada_para_compras()
    {
        using var c = await LogarAsync(Permissoes.FornecedoresGerenciar);
        var r = await c.PostAsync("/api/fornecedores", new
        {
            razaoSocial = "WPC Indústria Ltda " + Guid.NewGuid().ToString("N")[..6], nomeFantasia = "WPC Ind",
            documento = "11.222.333/0001-81", telefone = "1133334444",
        });
        Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict); // CNPJ fixo pode já existir de outra execução
        if (r.StatusCode == HttpStatusCode.Created)
            Assert.Equal("11222333000181", (await Json(r)).GetProperty("documento").GetString());

        using var comprador = await LogarAsync(Permissoes.ComprasGerenciar);
        Assert.Equal(HttpStatusCode.OK, (await comprador.Http.GetAsync("/api/fornecedores?busca=WPC")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comprador.PostAsync("/api/fornecedores", new { razaoSocial = "X" })).StatusCode);

        using var vendedor = await LogarAsync(Permissoes.PadraoVendedor.ToArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.Http.GetAsync("/api/fornecedores")).StatusCode);
    }

    [Fact]
    public async Task Venda_com_cliente_aparece_no_historico_do_cliente()
    {
        var (u, s, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        using var admin = api.NovoCliente();
        await admin.LoginCom2faAsync(u, s, chave!);

        var cliente = (await Json(await admin.PostAsync("/api/clientes", new { nome = "Comprador", documento = Cpf() }))).GetProperty("id").GetGuid();
        var cat = (await Json(await admin.PostAsync("/api/categorias", new { nome = "Cat " + Guid.NewGuid().ToString("N")[..6] }))).GetProperty("id").GetGuid();
        var prod = (await Json(await admin.PostAsync("/api/produtos", new
        {
            sku = "CLI-" + Guid.NewGuid().ToString("N")[..6], nome = "Placa", categoriaId = cat, custoAquisicao = 1, precoVenda = 10,
            estoqueMinimo = 0, estoqueInicial = 5,
        }))).GetProperty("id").GetGuid();

        var venda = await admin.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 1 } }, desconto = 0, clienteId = cliente,
            pagamentos = new[] { new { forma = "Dinheiro", valor = 10, parcelas = 1 } },
        });
        Assert.Equal(HttpStatusCode.Created, venda.StatusCode);
        Assert.Equal("Comprador", (await Json(venda)).GetProperty("clienteNome").GetString());

        var historico = await Json(await admin.Http.GetAsync($"/api/vendas?clienteId={cliente}"));
        Assert.Equal(1, historico.GetProperty("total").GetInt32());
    }
}
