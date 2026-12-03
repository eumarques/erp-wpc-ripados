using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Relatorios;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/relatorios")]
[Authorize(Policy = Permissoes.RelatoriosVisualizar)]
public sealed class RelatoriosController(ServicoRelatorios servico, IAuditoria auditoria) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        servico.DashboardAsync(de, ate, ct);

    [HttpGet("comissoes")]
    public Task<IReadOnlyList<ComissaoVendedorDto>> Comissoes([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        servico.ComissoesAsync(de, ate, ct);

    [HttpGet("comissoes.csv")]
    public async Task<IActionResult> ComissoesCsv([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        await Arquivo(await servico.ComissoesCsvAsync(de, ate, ct), $"comissoes_{de:yyyyMMdd}_{ate:yyyyMMdd}.csv", "comissoes", ct);

    [HttpGet("vendas.csv")]
    public async Task<IActionResult> Vendas([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        await Arquivo(await servico.VendasCsvAsync(de, ate, ct), $"vendas_{de:yyyyMMdd}_{ate:yyyyMMdd}.csv", "vendas", ct);

    [HttpGet("produtos-vendidos.csv")]
    public async Task<IActionResult> ProdutosVendidos([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        await Arquivo(await servico.ProdutosVendidosCsvAsync(de, ate, ct), $"produtos-vendidos_{de:yyyyMMdd}_{ate:yyyyMMdd}.csv", "produtos-vendidos", ct);

    [HttpGet("estoque.csv")]
    public async Task<IActionResult> Estoque(CancellationToken ct) =>
        await Arquivo(await servico.EstoqueCsvAsync(ct), $"estoque_{DateTime.Now:yyyyMMdd}.csv", "estoque", ct);

    /// <summary>Exportações ficam registradas (dados saem do sistema).</summary>
    private async Task<FileContentResult> Arquivo(byte[] conteudo, string nome, string relatorio, CancellationToken ct)
    {
        await auditoria.RegistrarAsync("Relatorio.Exportado", "Relatorio", relatorio, ct: ct);
        return File(conteudo, "text/csv; charset=utf-8", nome);
    }
}
