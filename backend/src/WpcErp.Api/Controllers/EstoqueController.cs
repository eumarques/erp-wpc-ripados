using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Estoque;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/estoque")]
[Authorize(Policy = Permissoes.EstoqueVisualizar)]
public sealed class EstoqueController(ServicoEstoque servico) : ControllerBase
{
    [HttpGet("movimentacoes")]
    public Task<Pagina<MovimentacaoDto>> Movimentacoes([FromQuery] FiltroMovimentacoes filtro, CancellationToken ct) =>
        servico.ListarAsync(filtro, ct);

    [HttpPost("ajustes")]
    [Authorize(Policy = Permissoes.EstoqueAjustar)]
    public async Task<ActionResult<MovimentacaoDto>> Ajustar(AjusteEstoqueRequest req, CancellationToken ct)
    {
        var permitirNegativo = User.HasClaim(Permissoes.TipoClaim, Permissoes.EstoquePermitirNegativo);
        return StatusCode(201, await servico.AjustarAsync(req, permitirNegativo, ct));
    }
}
