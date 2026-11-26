using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using WpcErp.Api.Seguranca;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.IntegrationTests.Api;

public sealed class PoliticaDoisFatoresTests
{
    private sealed class Ambiente(string nome) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nome;
        public string ApplicationName { get; set; } = "WpcErp";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static PoliticaDoisFatores Politica(string ambiente, bool? exigir)
    {
        var dados = new Dictionary<string, string?>();
        if (exigir is { } e) dados["Seguranca:Exigir2faAdministradores"] = e.ToString();
        return new PoliticaDoisFatores(new ConfigurationBuilder().AddInMemoryCollection(dados).Build(), new Ambiente(ambiente));
    }

    private static readonly ClaimsPrincipal AdminSemMfa = new(new ClaimsIdentity(
        [new Claim(ClaimTypes.Role, Perfis.Administrador)], "teste"));

    private static readonly ClaimsPrincipal AdminComMfa = new(new ClaimsIdentity(
        [new Claim(ClaimTypes.Role, Perfis.Administrador), new Claim(ClaimsErp.MetodoAutenticacao, ClaimsErp.Mfa)], "teste"));

    [Fact]
    public void Producao_sempre_exige_2fa_mesmo_com_configuracao_desligada()
    {
        var p = Politica("Production", exigir: false);
        Assert.True(p.ExigirParaAdministradores);
        Assert.True(p.PendenteParaAdmin(AdminSemMfa));
        Assert.False(p.PendenteParaAdmin(AdminComMfa));
    }

    [Fact]
    public void Desenvolvimento_permite_desligar_e_o_padrao_e_exigir()
    {
        Assert.False(Politica("Development", exigir: false).PendenteParaAdmin(AdminSemMfa));
        Assert.True(Politica("Development", exigir: null).PendenteParaAdmin(AdminSemMfa));
    }
}
