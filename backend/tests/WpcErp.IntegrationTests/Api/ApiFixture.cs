using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests.Api;

public sealed class FabricaApi(string conexao, int loginPorMinuto) : WebApplicationFactory<Program>
{
    public const string AdminInicialUsuario = "admin";
    public const string AdminInicialSenha = "SenhaInicial123";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", conexao);
        builder.UseSetting("AdminInicial:Usuario", AdminInicialUsuario);
        builder.UseSetting("AdminInicial:Senha", AdminInicialSenha);
        builder.UseSetting("LimiteRequisicoes:LoginPorMinuto", loginPorMinuto.ToString());
        builder.UseSetting("LimiteRequisicoes:GlobalPorMinuto", "100000");
        builder.UseSetting("Cep:Url", "http://127.0.0.1:9/"); // sem internet nos testes: simula serviço de CEP fora do ar
        builder.ConfigureServices(s => s.AddLogging(l => l.AddProvider(new ColetorErros(Erros))));
    }

    /// <summary>Erros registrados pelo servidor (útil para diagnosticar respostas 500).</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> Erros { get; } = new();

    private sealed class ColetorErros(System.Collections.Concurrent.ConcurrentQueue<string> erros) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;
        public void Log<TState>(LogLevel l, EventId id, TState s, Exception? e, Func<TState, Exception?, string> f)
        {
            if (l >= LogLevel.Error) erros.Enqueue(f(s, e) + Environment.NewLine + e);
        }
    }
}

/// <summary>API real (TestServer) sobre PostgreSQL em contêiner.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
    public FabricaApi Fabrica { get; private set; } = null!;
    public string Conexao => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Conexao).Options;
        await using (var db = new AppDbContext(options, TimeProvider.System))
            await db.Database.MigrateAsync();
        Fabrica = new FabricaApi(Conexao, loginPorMinuto: 100000);
        _ = Fabrica.Server; // inicia a aplicação (executa o seed)
        await GarantirCaixaAbertoAsync();
        await using (var db = new AppDbContext(options, TimeProvider.System))
        {
            var cliente = new Domain.Cadastros.Cliente { Nome = "Cliente das vendas de teste" };
            db.Clientes.Add(cliente);
            await db.SaveChangesAsync();
            ClienteVendaId = cliente.Id;
        }
    }

    /// <summary>Toda venda exige cliente: os testes que não tratam de cliente usam este.</summary>
    public Guid ClienteVendaId { get; private set; }

    /// <summary>Vendas/estornos em dinheiro exigem caixa aberto; os testes compartilham um caixa.</summary>
    public async Task GarantirCaixaAbertoAsync()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Conexao).Options, TimeProvider.System);
        if (await db.Caixas.AnyAsync(c => c.Status == Domain.Financeiro.StatusCaixa.Aberto)) return;
        var admin = await db.Users.FirstAsync(u => u.UserName == FabricaApi.AdminInicialUsuario);
        db.Caixas.Add(new Domain.Financeiro.Caixa { AbertoEm = DateTime.UtcNow, AbertoPorId = admin.Id, ValorAbertura = 500 });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var erro in Fabrica.Erros.Take(3)) Console.WriteLine("ERRO SERVIDOR: " + erro[..Math.Min(erro.Length, 1500)]);
        await Fabrica.DisposeAsync();
        await _container.DisposeAsync();
    }

    public ClienteApi NovoCliente() => new(Fabrica.CreateClient());

    /// <summary>Cria um usuário pronto para uso (senha definitiva; 2FA opcional) e devolve a chave TOTP.</summary>
    public async Task<(string Usuario, string Senha, string? ChaveTotp)> CriarUsuarioAsync(
        string perfil, IEnumerable<string>? permissoes = null, bool com2fa = false, bool ativo = true)
    {
        using var scope = Fabrica.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var nome = "u" + Guid.NewGuid().ToString("N")[..10];
        const string senha = "SenhaForte123";
        var u = new Usuario { UserName = nome, NomeCompleto = "Teste " + nome, Ativo = ativo, CriadoEm = DateTime.UtcNow };
        Garantir(await users.CreateAsync(u, senha));
        Garantir(await users.AddToRoleAsync(u, perfil));
        foreach (var p in permissoes ?? [])
            Garantir(await users.AddClaimAsync(u, new Claim(Permissoes.TipoClaim, p)));

        string? chave = null;
        if (com2fa)
        {
            await users.ResetAuthenticatorKeyAsync(u);
            chave = await users.GetAuthenticatorKeyAsync(u);
            await users.SetTwoFactorEnabledAsync(u, true);
        }
        return (nome, senha, chave);
    }

    private static void Garantir(IdentityResult r)
    {
        if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}

[CollectionDefinition(Nome)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Nome = "Api";
}

/// <summary>HttpClient com cookies que envia o token XSRF como o Angular faz.</summary>
public sealed class ClienteApi(HttpClient http) : IDisposable
{
    public HttpClient Http => http;

    public async Task<string> ObterTokenXsrfAsync()
    {
        var r = await http.GetAsync("/api/auth/eu");
        var cookie = r.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("XSRF-TOKEN="));
        return Uri.UnescapeDataString(cookie.Split(';')[0]["XSRF-TOKEN=".Length..]);
    }

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string url, object? corpo = null)
    {
        var token = await ObterTokenXsrfAsync();
        var req = new HttpRequestMessage(metodo, url);
        req.Headers.Add("X-XSRF-TOKEN", token);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        return await http.SendAsync(req);
    }

    public Task<HttpResponseMessage> PostAsync(string url, object? corpo = null) => EnviarAsync(HttpMethod.Post, url, corpo);
    public Task<HttpResponseMessage> PutAsync(string url, object? corpo = null) => EnviarAsync(HttpMethod.Put, url, corpo);

    public Task<HttpResponseMessage> LoginAsync(string usuario, string senha) =>
        PostAsync("/api/auth/login", new { usuario, senha });

    /// <summary>Login completo de usuário com 2FA.</summary>
    public async Task LoginCom2faAsync(string usuario, string senha, string chaveTotp)
    {
        (await LoginAsync(usuario, senha)).EnsureSuccessStatusCode();
        (await PostAsync("/api/auth/login/2fa", new { codigo = Totp.Gerar(chaveTotp) })).EnsureSuccessStatusCode();
    }

    public void Dispose() => http.Dispose();
}

/// <summary>Gerador TOTP (RFC 6238) para simular o aplicativo autenticador.</summary>
public static class Totp
{
    public static string Gerar(string chaveBase32)
    {
        var chave = Base32(chaveBase32.Replace(" ", "").ToUpperInvariant());
        var contador = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var bytes = BitConverter.GetBytes(contador);
        if (BitConverter.IsLittleEndian) Array.Reverse(bytes);
        var hash = HMACSHA1.HashData(chave, bytes);
        var offset = hash[^1] & 0x0F;
        var valor = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (valor % 1_000_000).ToString("D6");
    }

    private static byte[] Base32(string s)
    {
        const string alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var saida = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in s.TrimEnd('='))
        {
            buffer = (buffer << 5) | alfabeto.IndexOf(c);
            bits += 5;
            if (bits >= 8) { saida.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return [.. saida];
    }
}
