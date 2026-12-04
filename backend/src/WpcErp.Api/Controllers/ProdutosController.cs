using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Application.Produtos;
using WpcErp.Domain.Sistema;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/produtos")]
[Authorize(Policy = Permissoes.ProdutosVisualizar)]
public sealed class ProdutosController(ServicoProdutos servico) : ControllerBase
{
    /// <summary>Custo e margem só aparecem para quem gerencia produtos (menor privilégio).</summary>
    private bool PodeVerCusto => User.HasClaim(Permissoes.TipoClaim, Permissoes.ProdutosGerenciar);

    [HttpGet]
    public Task<Pagina<ProdutoDto>> Listar([FromQuery] FiltroProdutos filtro, CancellationToken ct) =>
        servico.ListarAsync(filtro, PodeVerCusto, ct);

    [HttpGet("{id:guid}")]
    public Task<ProdutoDto> Obter(Guid id, CancellationToken ct) => servico.ObterAsync(id, PodeVerCusto, ct);

    [HttpPost]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public async Task<ActionResult<ProdutoDto>> Criar(SalvarProdutoRequest req, CancellationToken ct)
    {
        if (req.EstoqueInicial > 0 && !User.HasClaim(Permissoes.TipoClaim, Permissoes.EstoqueAjustar))
            return Problem("Informar estoque inicial exige a permissão de ajustar estoque.", statusCode: 403);
        var p = await servico.CriarAsync(req, ct);
        return CreatedAtAction(nameof(Obter), new { id = p.Id }, p);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public Task<ProdutoDto> Atualizar(Guid id, SalvarProdutoRequest req, CancellationToken ct) =>
        servico.AtualizarAsync(id, req, ct);

    [HttpPost("{id:guid}/situacao")]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public async Task<IActionResult> AlterarSituacao(Guid id, AlterarSituacaoRequest req, CancellationToken ct)
    {
        await servico.AlterarSituacaoAsync(id, req.Ativo, ct);
        return NoContent();
    }

    /// <summary>Foto do produto. A URL leva ?v=versão, então o navegador pode guardar em cache por muito tempo.</summary>
    [HttpGet("{id:guid}/foto")]
    public async Task<IActionResult> Foto(Guid id, CancellationToken ct)
    {
        var foto = await servico.ObterFotoAsync(id, ct);
        if (foto is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(foto.Conteudo, foto.TipoConteudo);
    }

    /// <summary>Envia a foto como corpo bruto (image/jpeg, image/png ou image/webp), até 1 MB.</summary>
    [HttpPut("{id:guid}/foto")]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    [RequestSizeLimit(ServicoProdutos.TamanhoMaximoFoto + 1024)]
    public async Task<ProdutoDto> SalvarFoto(Guid id, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms, ct);
        return await servico.SalvarFotoAsync(id, ms.ToArray(), ct);
    }

    [HttpDelete("{id:guid}/foto")]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public async Task<IActionResult> RemoverFoto(Guid id, CancellationToken ct)
    {
        await servico.RemoverFotoAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/categorias")]
[Authorize(Policy = Permissoes.ProdutosVisualizar)]
public sealed class CategoriasController(ServicoCategorias servico) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CategoriaDto>> Listar(CancellationToken ct) => servico.ListarAsync(ct);

    [HttpPost]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public async Task<ActionResult<CategoriaDto>> Criar(SalvarCategoriaRequest req, CancellationToken ct) =>
        StatusCode(201, await servico.CriarAsync(req, ct));

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissoes.ProdutosGerenciar)]
    public Task<CategoriaDto> Atualizar(Guid id, SalvarCategoriaRequest req, CancellationToken ct) =>
        servico.AtualizarAsync(id, req, ct);
}
