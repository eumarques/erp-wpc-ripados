using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Configuracoes;

public enum TipoConfiguracao { Percentual, Inteiro, Texto }

public sealed record ConfiguracaoDto(string Chave, string Valor, string Descricao, TipoConfiguracao Tipo);

public sealed record AtualizarConfiguracaoRequest(
    [Required(AllowEmptyStrings = true), MaxLength(500)] string Valor);

public sealed record TaxaCartaoDto(FormaPagamento Forma, int Parcelas, decimal Percentual);

public sealed record SalvarTaxasRequest([Required] IReadOnlyList<TaxaCartaoDto> Taxas);

public sealed record ParametrosVendaDto(
    decimal DescontoPixPercentual, decimal DescontoMaximoVendedorPercentual, int MaximoParcelasCredito,
    IReadOnlyList<TaxaCartaoDto> Taxas, string NomeEmpresa, string DocumentoEmpresa);

public sealed class ServicoConfiguracoes(IAppDbContext db, IAuditoria auditoria)
{
    private sealed record Definicao(TipoConfiguracao Tipo, decimal Min, decimal Max);

    private static readonly Dictionary<string, Definicao> Definicoes = new()
    {
        [ChavesConfiguracao.DescontoPixPercentual] = new(TipoConfiguracao.Percentual, 0, 100),
        [ChavesConfiguracao.DescontoMaximoVendedorPercentual] = new(TipoConfiguracao.Percentual, 0, 100),
        [ChavesConfiguracao.MaximoParcelasCredito] = new(TipoConfiguracao.Inteiro, 1, 24),
        [ChavesConfiguracao.NomeEmpresa] = new(TipoConfiguracao.Texto, 1, 150),
        [ChavesConfiguracao.DocumentoEmpresa] = new(TipoConfiguracao.Texto, 0, 30),
    };

    public async Task<IReadOnlyList<ConfiguracaoDto>> ListarAsync(CancellationToken ct) =>
        (await db.Configuracoes.AsNoTracking().OrderBy(c => c.Chave).ToListAsync(ct))
        .Where(c => Definicoes.ContainsKey(c.Chave))
        .Select(c => new ConfiguracaoDto(c.Chave, c.Valor, c.Descricao, Definicoes[c.Chave].Tipo))
        .ToList();

    public async Task<ConfiguracaoDto> AtualizarAsync(string chave, string valor, CancellationToken ct)
    {
        if (!Definicoes.TryGetValue(chave, out var def)) throw new NaoEncontradoException("Configuração não encontrada.");
        var c = await db.Configuracoes.FirstAsync(x => x.Chave == chave, ct);
        var normalizado = Normalizar(def, valor, c.Descricao);
        var anterior = c.Valor;
        if (anterior == normalizado) return new ConfiguracaoDto(c.Chave, c.Valor, c.Descricao, def.Tipo);

        c.Valor = normalizado;
        c.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Configuracao.Alterada", nameof(Configuracao), chave,
            new { valor = anterior }, new { valor = normalizado }, ct);
        return new ConfiguracaoDto(c.Chave, c.Valor, c.Descricao, def.Tipo);
    }

    public async Task<IReadOnlyList<TaxaCartaoDto>> ListarTaxasAsync(CancellationToken ct) =>
        await db.TaxasCartao.AsNoTracking().Where(t => t.Ativo)
            .OrderBy(t => t.Forma).ThenBy(t => t.Parcelas)
            .Select(t => new TaxaCartaoDto(t.Forma, t.Parcelas, t.Percentual))
            .ToListAsync(ct);

    /// <summary>Substitui a tabela de taxas da maquininha pela lista enviada.</summary>
    public async Task<IReadOnlyList<TaxaCartaoDto>> SalvarTaxasAsync(IReadOnlyList<TaxaCartaoDto> taxas, CancellationToken ct)
    {
        var maxParcelas = await LerInteiroAsync(ChavesConfiguracao.MaximoParcelasCredito, ct);
        foreach (var t in taxas)
        {
            if (t.Forma is not (FormaPagamento.Debito or FormaPagamento.Credito))
                throw new RegraNegocioException("Taxas só se aplicam a débito e crédito.");
            if (t.Forma == FormaPagamento.Debito && t.Parcelas != 1)
                throw new RegraNegocioException("Débito não tem parcelamento.");
            if (t.Parcelas < 1 || t.Parcelas > maxParcelas)
                throw new RegraNegocioException($"Parcelas devem estar entre 1 e {maxParcelas}.");
            if (t.Percentual is < 0 or > 100)
                throw new RegraNegocioException("A taxa deve estar entre 0% e 100%.");
        }
        if (taxas.GroupBy(t => (t.Forma, t.Parcelas)).Any(g => g.Count() > 1))
            throw new RegraNegocioException("Há taxas repetidas para a mesma forma e número de parcelas.");

        var antes = await ListarTaxasAsync(ct);
        var existentes = await db.TaxasCartao.ToListAsync(ct);
        foreach (var e in existentes)
        {
            var nova = taxas.FirstOrDefault(t => t.Forma == e.Forma && t.Parcelas == e.Parcelas);
            e.Ativo = nova is not null;
            if (nova is not null) e.Percentual = Math.Round(nova.Percentual, 2);
        }
        foreach (var t in taxas.Where(t => !existentes.Any(e => e.Forma == t.Forma && e.Parcelas == t.Parcelas)))
            db.TaxasCartao.Add(new TaxaCartao { Forma = t.Forma, Parcelas = t.Parcelas, Percentual = Math.Round(t.Percentual, 2) });

        await db.SaveChangesAsync(ct);
        var depois = await ListarTaxasAsync(ct);
        await auditoria.RegistrarAsync("TaxasCartao.Alteradas", nameof(TaxaCartao), null, antes, depois, ct);
        return depois;
    }

    public async Task<ParametrosVenda> ObterParametrosVendaAsync(CancellationToken ct)
    {
        var taxas = await db.TaxasCartao.AsNoTracking().Where(t => t.Ativo).ToListAsync(ct);
        return new ParametrosVenda(
            await LerDecimalAsync(ChavesConfiguracao.DescontoPixPercentual, ct),
            await LerDecimalAsync(ChavesConfiguracao.DescontoMaximoVendedorPercentual, ct),
            await LerInteiroAsync(ChavesConfiguracao.MaximoParcelasCredito, ct),
            taxas.ToDictionary(t => (t.Forma, t.Parcelas), t => t.Percentual));
    }

    public async Task<ParametrosVendaDto> ObterParametrosVendaDtoAsync(CancellationToken ct)
    {
        var p = await ObterParametrosVendaAsync(ct);
        return new ParametrosVendaDto(p.DescontoPixPercentual, p.DescontoMaximoVendedorPercentual, p.MaximoParcelasCredito,
            p.TaxasCartao.OrderBy(t => t.Key.Forma).ThenBy(t => t.Key.Parcelas)
                .Select(t => new TaxaCartaoDto(t.Key.Forma, t.Key.Parcelas, t.Value)).ToList(),
            await LerTextoAsync(ChavesConfiguracao.NomeEmpresa, ct), await LerTextoAsync(ChavesConfiguracao.DocumentoEmpresa, ct));
    }

    private async Task<string> LerTextoAsync(string chave, CancellationToken ct) =>
        await db.Configuracoes.AsNoTracking().Where(c => c.Chave == chave).Select(c => c.Valor).FirstOrDefaultAsync(ct) ?? "";

    private async Task<decimal> LerDecimalAsync(string chave, CancellationToken ct) =>
        decimal.Parse(await LerTextoAsync(chave, ct), CultureInfo.InvariantCulture);

    private async Task<int> LerInteiroAsync(string chave, CancellationToken ct) =>
        int.Parse(await LerTextoAsync(chave, ct), CultureInfo.InvariantCulture);

    private static string Normalizar(Definicao def, string valor, string descricao)
    {
        valor = (valor ?? "").Trim();
        switch (def.Tipo)
        {
            case TipoConfiguracao.Percentual:
                if (!decimal.TryParse(valor.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
                    || d < def.Min || d > def.Max)
                    throw new RegraNegocioException($"{descricao}: informe um percentual entre {def.Min} e {def.Max}.");
                return Math.Round(d, 2).ToString("0.00", CultureInfo.InvariantCulture);
            case TipoConfiguracao.Inteiro:
                if (!int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < def.Min || i > def.Max)
                    throw new RegraNegocioException($"{descricao}: informe um número inteiro entre {def.Min} e {def.Max}.");
                return i.ToString(CultureInfo.InvariantCulture);
            default:
                if (valor.Length < def.Min || valor.Length > def.Max)
                    throw new RegraNegocioException($"{descricao}: tamanho entre {def.Min} e {def.Max} caracteres.");
                return valor;
        }
    }
}
