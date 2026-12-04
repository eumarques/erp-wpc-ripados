using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using WpcErp.Domain.Comum;

namespace WpcErp.Api.Controllers;

public sealed record EnderecoCepDto(string Cep, string? Logradouro, string? Bairro, string? Cidade, string? Uf, string? CodigoIbge);

/// <summary>
/// Consulta de CEP no ViaCEP (serviço público e gratuito). Feita pela API porque a CSP do frontend
/// só permite conexões com a própria origem. Só o CEP sai do sistema; respostas ficam 1 dia em cache.
/// </summary>
[ApiController]
[Route("api/cep")]
[Authorize]
public sealed class CepController(ConsultaCep consulta) : ControllerBase
{
    [HttpGet("{cep}")]
    public async Task<ActionResult<EnderecoCepDto>> Obter(string cep, CancellationToken ct)
    {
        var digitos = DocumentoFiscal.SomenteDigitos(cep);
        if (digitos.Length != 8) return Problem("CEP deve ter 8 dígitos.", statusCode: StatusCodes.Status400BadRequest);
        try
        {
            var e = await consulta.ObterAsync(digitos, ct);
            return e is null ? Problem("CEP não encontrado.", statusCode: StatusCodes.Status404NotFound) : e;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            return Problem("Consulta de CEP indisponível no momento. Preencha o endereço manualmente.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}

public sealed class ConsultaCep(HttpClient http, IMemoryCache cache)
{
    private sealed record RespostaViaCep(
        string? Cep, string? Logradouro, string? Bairro, string? Localidade, string? Uf, string? Ibge,
        [property: JsonPropertyName("erro")] object? Erro);

    public async Task<EnderecoCepDto?> ObterAsync(string cep, CancellationToken ct)
    {
        if (cache.TryGetValue($"cep:{cep}", out EnderecoCepDto? salvo)) return salvo;
        var r = await http.GetFromJsonAsync<RespostaViaCep>($"ws/{cep}/json/", ct);
        if (r is null || r.Erro is not null || string.IsNullOrEmpty(r.Localidade)) return null;
        static string? T(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var e = new EnderecoCepDto(cep, T(r.Logradouro), T(r.Bairro), T(r.Localidade), T(r.Uf)?.ToUpperInvariant(), T(r.Ibge));
        cache.Set($"cep:{cep}", e, TimeSpan.FromDays(1));
        return e;
    }
}
