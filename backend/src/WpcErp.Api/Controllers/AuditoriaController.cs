using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Auditoria;
using WpcErp.Application.Comum;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/auditoria")]
[Authorize(Policy = Permissoes.AuditoriaVisualizar)]
public sealed class AuditoriaController(ServicoConsultaAuditoria servico) : ControllerBase
{
    [HttpGet]
    public Task<Pagina<LogAuditoriaDto>> Listar([FromQuery] FiltroAuditoria filtro, CancellationToken ct) => servico.ListarAsync(filtro, ct);

    [HttpGet("entidades")]
    public Task<IReadOnlyList<string>> Entidades(CancellationToken ct) => servico.EntidadesAsync(ct);
}
