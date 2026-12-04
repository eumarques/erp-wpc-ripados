using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Configuracoes;
using WpcErp.Application.Vendas;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/vendas")]
public sealed class VendasController(ServicoVendas servico, ServicoConfiguracoes configuracoes) : ControllerBase
{
    private AutorizacoesVenda Autorizacoes => new(
        User.HasClaim(Permissoes.TipoClaim, Permissoes.VendasDescontoAcimaLimite),
        User.HasClaim(Permissoes.TipoClaim, Permissoes.EstoquePermitirNegativo));

    /// <summary>Parâmetros usados pelo PDV (desconto PIX, limite de desconto, parcelas e taxas).</summary>
    [HttpGet("parametros")]
    [Authorize(Policy = Permissoes.VendasRealizar)]
    public Task<ParametrosVendaDto> Parametros(CancellationToken ct) => configuracoes.ObterParametrosVendaDtoAsync(ct);

    [HttpPost("simular")]
    [Authorize(Policy = Permissoes.VendasRealizar)]
    public Task<SimulacaoVendaDto> Simular(VendaRequest req, CancellationToken ct) => servico.SimularAsync(req, Autorizacoes, ct);

    [HttpPost]
    [Authorize(Policy = Permissoes.VendasRealizar)]
    public async Task<ActionResult<VendaDetalheDto>> Registrar(VendaRequest req, CancellationToken ct)
    {
        var venda = await servico.RegistrarAsync(req, Autorizacoes, ct);
        return CreatedAtAction(nameof(Obter), new { id = venda.Id }, venda);
    }

    [HttpGet]
    [Authorize(Policy = Permissoes.VendasVisualizar)]
    public Task<Pagina<VendaResumoDto>> Listar([FromQuery] FiltroVendas filtro, CancellationToken ct) => servico.ListarAsync(filtro, ct);

    /// <summary>Detalhe/comprovante: também liberado a quem acabou de vender no PDV.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissoes.VendasRealizar)]
    public Task<VendaDetalheDto> Obter(Guid id, CancellationToken ct) => servico.ObterAsync(id, ct);

    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Policy = Permissoes.VendasCancelar)]
    public Task<VendaDetalheDto> Cancelar(Guid id, CancelarVendaRequest req, CancellationToken ct) =>
        servico.CancelarAsync(id, req.Motivo, ct);

    /// <summary>Corrige venda antiga sem cliente. Mesma permissão do cancelamento (gestão de vendas).</summary>
    [HttpPost("{id:guid}/cliente")]
    [Authorize(Policy = Permissoes.VendasCancelar)]
    public Task<VendaDetalheDto> VincularCliente(Guid id, VincularClienteRequest req, CancellationToken ct) =>
        servico.VincularClienteAsync(id, req.ClienteId!.Value, ct);
}

[ApiController]
[Route("api/configuracoes")]
[Authorize(Policy = Permissoes.ConfiguracoesGerenciar)]
public sealed class ConfiguracoesController(ServicoConfiguracoes servico) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ConfiguracaoDto>> Listar(CancellationToken ct) => servico.ListarAsync(ct);

    [HttpPut("{chave}")]
    public Task<ConfiguracaoDto> Atualizar(string chave, AtualizarConfiguracaoRequest req, CancellationToken ct) =>
        servico.AtualizarAsync(chave, req.Valor, ct);

    [HttpGet("taxas-cartao")]
    public Task<IReadOnlyList<TaxaCartaoDto>> Taxas(CancellationToken ct) => servico.ListarTaxasAsync(ct);

    [HttpPut("taxas-cartao")]
    public Task<IReadOnlyList<TaxaCartaoDto>> SalvarTaxas(SalvarTaxasRequest req, CancellationToken ct) =>
        servico.SalvarTaxasAsync(req.Taxas, ct);
}
