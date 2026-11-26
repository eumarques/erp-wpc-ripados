using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Financeiro;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/caixa")]
[Authorize(Policy = Permissoes.CaixaOperar)]
public sealed class CaixaController(ServicoCaixa servico) : ControllerBase
{
    /// <summary>Caixa aberto (ou 204 se fechado).</summary>
    [HttpGet("atual")]
    public async Task<ActionResult<ResumoCaixaDto>> Atual(CancellationToken ct) =>
        await servico.ResumoAbertoAsync(ct) is { } r ? r : NoContent();

    [HttpGet("historico")]
    public Task<Pagina<ResumoCaixaDto>> Historico([FromQuery] int pagina = 1, [FromQuery] int tamanho = 20, CancellationToken ct = default) =>
        servico.HistoricoAsync(pagina, tamanho, ct);

    [HttpPost("abrir")]
    public Task<ResumoCaixaDto> Abrir(AbrirCaixaRequest req, CancellationToken ct) => servico.AbrirAsync(req, ct);

    [HttpPost("suprimento")]
    public Task<ResumoCaixaDto> Suprimento(MovimentoCaixaRequest req, CancellationToken ct) => servico.MovimentarAsync(true, req, ct);

    [HttpPost("sangria")]
    public Task<ResumoCaixaDto> Sangria(MovimentoCaixaRequest req, CancellationToken ct) => servico.MovimentarAsync(false, req, ct);

    [HttpPost("fechar")]
    public Task<ResumoCaixaDto> Fechar(FecharCaixaRequest req, CancellationToken ct) => servico.FecharAsync(req, ct);
}

[ApiController]
[Route("api/financeiro")]
[Authorize(Policy = Permissoes.FinanceiroVisualizar)]
public sealed class FinanceiroController(ServicoContas contas, ServicoLancamentos lancamentos) : ControllerBase
{
    // ---------- Contas a pagar / receber ----------

    [HttpGet("contas-{tipo}")]
    public Task<ContasPaginaDto> Contas(string tipo, [FromQuery] FiltroContas filtro, CancellationToken ct) =>
        contas.ListarAsync(Tipo(tipo), filtro, ct);

    [HttpPost("contas-{tipo}")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<IReadOnlyList<ContaDto>> Criar(string tipo, NovaContaRequest req, CancellationToken ct) =>
        contas.CriarAsync(Tipo(tipo), req, ct);

    [HttpPost("contas-{tipo}/{id:guid}/quitar")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<ContaDto> Quitar(string tipo, Guid id, QuitarContaRequest req, CancellationToken ct) =>
        contas.QuitarAsync(Tipo(tipo), id, req, ct);

    [HttpPost("contas-{tipo}/{id:guid}/estornar")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<ContaDto> Estornar(string tipo, Guid id, MotivoRequest req, CancellationToken ct) =>
        contas.EstornarAsync(Tipo(tipo), id, req.Motivo, ct);

    [HttpPost("contas-{tipo}/{id:guid}/cancelar")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<ContaDto> Cancelar(string tipo, Guid id, MotivoRequest req, CancellationToken ct) =>
        contas.CancelarAsync(Tipo(tipo), id, req.Motivo, ct);

    // ---------- Fluxo de caixa, categorias e resultado ----------

    [HttpGet("lancamentos")]
    public Task<FluxoCaixaDto> Lancamentos([FromQuery] FiltroLancamentos filtro, CancellationToken ct) => lancamentos.ListarAsync(filtro, ct);

    [HttpPost("lancamentos")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<LancamentoDto> NovoLancamento(NovoLancamentoRequest req, CancellationToken ct) => lancamentos.CriarAsync(req, ct);

    [HttpGet("categorias")]
    public Task<IReadOnlyList<CategoriaFinanceiraDto>> Categorias(CancellationToken ct) => lancamentos.CategoriasAsync(ct);

    [HttpPost("categorias")]
    [Authorize(Policy = Permissoes.FinanceiroGerenciar)]
    public Task<CategoriaFinanceiraDto> NovaCategoria(NovaCategoriaRequest req, CancellationToken ct) => lancamentos.CriarCategoriaAsync(req, ct);

    [HttpGet("resultado")]
    public Task<ResultadoDto> Resultado([FromQuery] DateOnly de, [FromQuery] DateOnly ate, CancellationToken ct) =>
        lancamentos.ResultadoAsync(de, ate, ct);

    private static TipoConta Tipo(string tipo) => tipo switch
    {
        "pagar" => TipoConta.Pagar,
        "receber" => TipoConta.Receber,
        _ => throw new Domain.Comum.NaoEncontradoException("Rota inexistente."),
    };
}
