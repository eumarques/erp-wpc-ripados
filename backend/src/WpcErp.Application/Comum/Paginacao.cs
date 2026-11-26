using Microsoft.EntityFrameworkCore;

namespace WpcErp.Application.Comum;

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total, int NumeroPagina, int Tamanho);

public static class Consultas
{
    public const int TamanhoMaximoPagina = 100;

    public static async Task<Pagina<T>> PaginarAsync<T>(this IQueryable<T> query, int pagina, int tamanho, CancellationToken ct)
    {
        pagina = Math.Max(1, pagina);
        tamanho = Math.Clamp(tamanho, 1, TamanhoMaximoPagina);
        var total = await query.CountAsync(ct);
        var itens = await query.Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return new Pagina<T>(itens, total, pagina, tamanho);
    }

    /// <summary>
    /// Padrão para LIKE sobre coluna em minúsculas: texto do usuário escapado (% e _ não viram curingas).
    /// </summary>
    public static string PadraoContem(string texto) =>
        "%" + texto.Trim().ToLowerInvariant().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
}

/// <summary>Datas de filtro chegam no horário de Brasília e são convertidas para UTC.</summary>
public static class FusoHorario
{
    public static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateTime InicioDoDiaUtc(DateOnly data) =>
        TimeZoneInfo.ConvertTimeToUtc(data.ToDateTime(TimeOnly.MinValue), Brasilia);

    /// <summary>Limite exclusivo: início do dia seguinte.</summary>
    public static DateTime FimDoDiaUtc(DateOnly data) => InicioDoDiaUtc(data.AddDays(1));
}
