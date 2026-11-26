using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Api.Seguranca;
using WpcErp.Application.Cadastros;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/clientes")]
[Authorize(Policy = Permissoes.ClientesVisualizar)]
public sealed class ClientesController(ServicoClientes servico) : ControllerBase
{
    private bool Gerencia => User.HasClaim(Permissoes.TipoClaim, Permissoes.ClientesGerenciar);

    [HttpGet]
    public Task<Pagina<ClienteResumoDto>> Listar([FromQuery] FiltroCadastro filtro, CancellationToken ct) =>
        servico.ListarAsync(filtro, ct);

    /// <summary>CPF completo apenas para quem gerencia clientes (LGPD: menor exposição).</summary>
    [HttpGet("{id:guid}")]
    public async Task<ClienteDto> Obter(Guid id, CancellationToken ct)
    {
        var c = await servico.ObterAsync(id, ct);
        return Gerencia ? c : c with { Documento = DocumentoFiscal.Mascarar(c.Documento) };
    }

    [HttpPost]
    [Authorize(Policy = Permissoes.ClientesGerenciar)]
    public async Task<ActionResult<ClienteDto>> Criar(SalvarClienteRequest req, CancellationToken ct)
    {
        var c = await servico.CriarAsync(req, ct);
        return CreatedAtAction(nameof(Obter), new { id = c.Id }, c);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissoes.ClientesGerenciar)]
    public Task<ClienteDto> Atualizar(Guid id, SalvarClienteRequest req, CancellationToken ct) => servico.AtualizarAsync(id, req, ct);

    [HttpGet("{id:guid}/exportar")]
    [Authorize(Policy = Permissoes.ClientesGerenciar)]
    public async Task<IActionResult> Exportar(Guid id, CancellationToken ct) =>
        File(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(await servico.ExportarAsync(id, ct),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { WriteIndented = true }),
            "application/json", $"dados-cliente-{id}.json");

    [HttpPost("{id:guid}/anonimizar")]
    [Authorize(Policy = Permissoes.ClientesAnonimizar)]
    public async Task<IActionResult> Anonimizar(Guid id, CancellationToken ct)
    {
        await servico.AnonimizarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/fornecedores")]
[Authorize(Policy = Politicas.FornecedoresConsultar)]
public sealed class FornecedoresController(ServicoFornecedores servico) : ControllerBase
{
    [HttpGet]
    public Task<Pagina<FornecedorResumoDto>> Listar([FromQuery] FiltroCadastro filtro, CancellationToken ct) =>
        servico.ListarAsync(filtro, ct);

    [HttpGet("{id:guid}")]
    public Task<FornecedorDto> Obter(Guid id, CancellationToken ct) => servico.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Permissoes.FornecedoresGerenciar)]
    public async Task<ActionResult<FornecedorDto>> Criar(SalvarFornecedorRequest req, CancellationToken ct)
    {
        var f = await servico.CriarAsync(req, ct);
        return CreatedAtAction(nameof(Obter), new { id = f.Id }, f);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissoes.FornecedoresGerenciar)]
    public Task<FornecedorDto> Atualizar(Guid id, SalvarFornecedorRequest req, CancellationToken ct) =>
        servico.AtualizarAsync(id, req, ct);
}
