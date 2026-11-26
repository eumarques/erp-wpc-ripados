using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class SegurancaTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Fluxo_admin_inicial_exige_troca_de_senha_e_2fa_antes_de_liberar_o_sistema()
    {
        using var c = api.NovoCliente();
        (await c.LoginAsync(FabricaApi.AdminInicialUsuario, FabricaApi.AdminInicialSenha)).EnsureSuccessStatusCode();

        var eu = await Json(await c.Http.GetAsync("/api/auth/eu"));
        Assert.True(eu.GetProperty("exigeTrocarSenha").GetBoolean());
        Assert.True(eu.GetProperty("exigeConfigurar2fa").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Http.GetAsync("/api/usuarios")).StatusCode);

        const string novaSenha = "NovaSenhaAdmin456";
        (await c.PostAsync("/api/conta/alterar-senha",
            new { senhaAtual = FabricaApi.AdminInicialSenha, novaSenha })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Http.GetAsync("/api/usuarios")).StatusCode); // ainda falta 2FA

        var config = await Json(await c.Http.GetAsync("/api/conta/2fa"));
        var chave = config.GetProperty("chave").GetString()!;
        Assert.StartsWith("otpauth://totp/", config.GetProperty("uriAutenticador").GetString());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsync("/api/conta/2fa/ativar", new { codigo = "000000" })).StatusCode);
        var ativacao = await c.PostAsync("/api/conta/2fa/ativar", new { codigo = Totp.Gerar(chave) });
        ativacao.EnsureSuccessStatusCode();
        var recuperacao = (await Json(ativacao)).GetProperty("codigosRecuperacao").EnumerateArray().ToList();
        Assert.Equal(10, recuperacao.Count);

        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync("/api/usuarios")).StatusCode);

        // Novo login exige o segundo fator.
        (await c.PostAsync("/api/auth/logout")).EnsureSuccessStatusCode();
        var login = await Json(await c.LoginAsync(FabricaApi.AdminInicialUsuario, novaSenha));
        Assert.Equal("requer2fa", login.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Http.GetAsync("/api/usuarios")).StatusCode);

        // Código de recuperação funciona uma única vez.
        var codigo = recuperacao[0].GetString()!;
        (await c.PostAsync("/api/auth/login/recuperacao", new { codigo })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync("/api/usuarios")).StatusCode);
        (await c.PostAsync("/api/auth/logout")).EnsureSuccessStatusCode();
        (await c.LoginAsync(FabricaApi.AdminInicialUsuario, novaSenha)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await c.PostAsync("/api/auth/login/recuperacao", new { codigo })).StatusCode);
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_o_usuario_mesmo_com_a_senha_certa()
    {
        var (usuario, senha, _) = await api.CriarUsuarioAsync(Perfis.Vendedor);
        using var c = api.NovoCliente();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.LoginAsync(usuario, "errada")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.LoginAsync(usuario, senha)).StatusCode);

        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(api.Conexao).Options, TimeProvider.System);
        Assert.True(await db.LogsAuditoria.AnyAsync(l => l.Acao == "Login.Bloqueado"));
    }

    [Fact]
    public async Task Usuario_inativo_nao_consegue_entrar()
    {
        var (usuario, senha, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, ativo: false);
        using var c = api.NovoCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.LoginAsync(usuario, senha)).StatusCode);
    }

    [Fact]
    public async Task Permissoes_individuais_controlam_o_acesso()
    {
        var (semPermissao, senha1, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var c1 = api.NovoCliente();
        (await c1.LoginAsync(semPermissao, senha1)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await c1.Http.GetAsync("/api/usuarios")).StatusCode);

        var (comPermissao, senha2, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, [Permissoes.UsuariosGerenciar]);
        using var c2 = api.NovoCliente();
        (await c2.LoginAsync(comPermissao, senha2)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await c2.Http.GetAsync("/api/usuarios")).StatusCode);
    }

    [Fact]
    public async Task Requisicao_sem_login_retorna_401()
    {
        using var c = api.NovoCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Http.GetAsync("/api/usuarios")).StatusCode);
    }

    [Fact]
    public async Task Post_sem_token_antiforgery_e_rejeitado()
    {
        var (usuario, senha, _) = await api.CriarUsuarioAsync(Perfis.Vendedor);
        using var c = api.NovoCliente();
        var r = await c.Http.PostAsJsonAsync("/api/auth/login", new { usuario, senha });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Admin_gerencia_usuarios_e_nao_pode_se_rebaixar()
    {
        var (admin, senha, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        using var c = api.NovoCliente();
        await c.LoginCom2faAsync(admin, senha, chave!);

        var criar = await c.PostAsync("/api/usuarios", new
        {
            nomeCompleto = "Vendedor Novo", usuario = "vend" + Guid.NewGuid().ToString("N")[..6], email = (string?)null,
            perfil = Perfis.Vendedor, senhaTemporaria = "Temporaria123", permissoes = new[] { Permissoes.VendasRealizar },
        });
        Assert.Equal(HttpStatusCode.Created, criar.StatusCode);
        var criado = await Json(criar);
        Assert.Equal([Permissoes.VendasRealizar],
            criado.GetProperty("permissoes").EnumerateArray().Select(p => p.GetString()));

        var invalida = await c.PostAsync("/api/usuarios", new
        {
            nomeCompleto = "X", usuario = "x" + Guid.NewGuid().ToString("N")[..6], perfil = Perfis.Vendedor,
            senhaTemporaria = "Temporaria123", permissoes = new[] { "Tudo.Liberado" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);

        var fraca = await c.PostAsync("/api/usuarios", new
        {
            nomeCompleto = "Y", usuario = "y" + Guid.NewGuid().ToString("N")[..6], perfil = Perfis.Vendedor,
            senhaTemporaria = "123",
        });
        Assert.Equal(HttpStatusCode.BadRequest, fraca.StatusCode);

        var eu = await Json(await c.Http.GetAsync("/api/auth/eu"));
        var rebaixar = await c.PutAsync($"/api/usuarios/{eu.GetProperty("id").GetGuid()}", new
        {
            nomeCompleto = "Eu", perfil = Perfis.Vendedor, ativo = true,
        });
        Assert.Equal(HttpStatusCode.BadRequest, rebaixar.StatusCode);
    }

    [Fact]
    public async Task Respostas_tem_cabecalhos_de_seguranca()
    {
        using var c = api.NovoCliente();
        var r = await c.Http.GetAsync("/api/saude");
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", r.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Excesso_de_tentativas_de_login_retorna_429()
    {
        await using var fabrica = new FabricaApi(api.Conexao, loginPorMinuto: 3);
        using var c = new ClienteApi(fabrica.CreateClient());
        var status = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            status.Add((await c.LoginAsync("inexistente", "x")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, status[^1]);
    }
}
