using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Application.Produtos;

public sealed class ServicoCategorias(IAppDbContext db, IAuditoria auditoria)
{
    public async Task<IReadOnlyList<CategoriaDto>> ListarAsync(CancellationToken ct) =>
        await db.Categorias.AsNoTracking()
            .OrderBy(c => c.Nome)
            .Select(c => new CategoriaDto(c.Id, c.Nome, c.Ativo, db.Produtos.Count(p => p.CategoriaId == c.Id)))
            .ToListAsync(ct);

    public async Task<CategoriaDto> CriarAsync(SalvarCategoriaRequest req, CancellationToken ct)
    {
        var nome = req.Nome.Trim();
        await GarantirNomeUnicoAsync(nome, null, ct);
        var c = new Categoria { Nome = nome, Ativo = req.Ativo };
        db.Categorias.Add(c);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Categoria.Criada", nameof(Categoria), c.Id.ToString(), valoresNovos: new { c.Nome, c.Ativo }, ct: ct);
        return new CategoriaDto(c.Id, c.Nome, c.Ativo, 0);
    }

    public async Task<CategoriaDto> AtualizarAsync(Guid id, SalvarCategoriaRequest req, CancellationToken ct)
    {
        var c = await db.Categorias.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NaoEncontradoException("Categoria não encontrada.");
        var nome = req.Nome.Trim();
        await GarantirNomeUnicoAsync(nome, id, ct);

        var antes = new { c.Nome, c.Ativo };
        c.Nome = nome;
        c.Ativo = req.Ativo;
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Categoria.Atualizada", nameof(Categoria), c.Id.ToString(), antes, new { c.Nome, c.Ativo }, ct);
        return new CategoriaDto(c.Id, c.Nome, c.Ativo, await db.Produtos.CountAsync(p => p.CategoriaId == id, ct));
    }

    private async Task GarantirNomeUnicoAsync(string nome, Guid? ignorarId, CancellationToken ct)
    {
        var existe = await db.Categorias.AnyAsync(c => c.Nome.ToLower() == nome.ToLower() && c.Id != ignorarId, ct);
        if (existe) throw new ConflitoException($"Já existe a categoria \"{nome}\".");
    }
}
