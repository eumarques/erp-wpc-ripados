using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Compras;
using WpcErp.Application.Vendas;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/compras")]
[Authorize(Policy = Permissoes.ComprasGerenciar)]
public sealed class ComprasController(ServicoCompras servico) : ControllerBase
{
    [HttpGet]
    public Task<Pagina<CompraResumoDto>> Listar([FromQuery] FiltroCompras filtro, CancellationToken ct) => servico.ListarAsync(filtro, ct);

    [HttpGet("{id:guid}")]
    public Task<CompraDetalheDto> Obter(Guid id, CancellationToken ct) => servico.ObterAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<CompraDetalheDto>> Registrar(CompraRequest req, CancellationToken ct)
    {
        var c = await servico.RegistrarAsync(req, ct);
        return CreatedAtAction(nameof(Obter), new { id = c.Id }, c);
    }

    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Policy = Permissoes.ComprasCancelar)]
    public Task<CompraDetalheDto> Cancelar(Guid id, CancelarVendaRequest req, CancellationToken ct) =>
        servico.CancelarAsync(id, req.Motivo, ct);
}
