using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Application.Cadastros;

public sealed class ServicoFornecedores(IAppDbContext db, IAuditoria auditoria)
{
    public async Task<Pagina<FornecedorResumoDto>> ListarAsync(FiltroCadastro f, CancellationToken ct)
    {
        var q = db.Fornecedores.AsNoTracking().AsQueryable();
        if (f.Ativo is { } ativo) q = q.Where(x => x.Ativo == ativo);
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            var padrao = Consultas.PadraoContem(f.Busca);
            var digitos = DocumentoFiscal.SomenteDigitos(f.Busca);
            q = q.Where(x => EF.Functions.Like(x.RazaoSocial.ToLower(), padrao, @"\")
                             || (x.NomeFantasia != null && EF.Functions.Like(x.NomeFantasia.ToLower(), padrao, @"\"))
                             || (digitos.Length >= 4 && x.Documento != null && x.Documento.Contains(digitos)));
        }

        var pagina = await q.OrderBy(x => x.NomeFantasia ?? x.RazaoSocial).PaginarAsync(f.Pagina, f.Tamanho, ct);
        return new Pagina<FornecedorResumoDto>(pagina.Itens.Select(x => new FornecedorResumoDto(x.Id, x.RazaoSocial, x.NomeFantasia,
                DocumentoFiscal.Formatar(x.Documento), x.Telefone, x.Email, x.Endereco.Cidade, x.Endereco.Uf, x.Ativo)).ToList(),
            pagina.Total, pagina.NumeroPagina, pagina.Tamanho);
    }

    public async Task<FornecedorDto> ObterAsync(Guid id, CancellationToken ct) =>
        Mapear(await db.Fornecedores.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
               ?? throw new NaoEncontradoException("Fornecedor não encontrado."));

    public async Task<FornecedorDto> CriarAsync(SalvarFornecedorRequest req, CancellationToken ct)
    {
        var f = new Fornecedor { RazaoSocial = req.RazaoSocial.Trim() };
        await Aplicar(f, req, ct);
        db.Fornecedores.Add(f);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Fornecedor.Criado", nameof(Fornecedor), f.Id.ToString(),
            valoresNovos: new { f.RazaoSocial, f.Documento }, ct: ct);
        return Mapear(f);
    }

    public async Task<FornecedorDto> AtualizarAsync(Guid id, SalvarFornecedorRequest req, CancellationToken ct)
    {
        var f = await db.Fornecedores.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Fornecedor não encontrado.");
        var antes = new { f.RazaoSocial, f.NomeFantasia, f.Documento, f.Ativo };
        await Aplicar(f, req, ct);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Fornecedor.Atualizado", nameof(Fornecedor), f.Id.ToString(), antes,
            new { f.RazaoSocial, f.NomeFantasia, f.Documento, f.Ativo }, ct);
        return Mapear(f);
    }

    private async Task Aplicar(Fornecedor f, SalvarFornecedorRequest req, CancellationToken ct)
    {
        var documento = DocumentoFiscal.Normalizar(req.Documento);
        if (documento is not null && await db.Fornecedores.AnyAsync(x => x.Documento == documento && x.Id != f.Id, ct))
            throw new ConflitoException("Já existe um fornecedor com este documento.");

        f.RazaoSocial = req.RazaoSocial.Trim();
        f.NomeFantasia = NormalizacaoCadastro.Texto(req.NomeFantasia);
        f.Documento = documento;
        f.Email = NormalizacaoCadastro.Texto(req.Email)?.ToLowerInvariant();
        f.Telefone = NormalizacaoCadastro.Telefone(req.Telefone);
        f.Endereco = NormalizacaoCadastro.Endereco(req.Endereco);
        f.Observacoes = NormalizacaoCadastro.Texto(req.Observacoes);
        f.Ativo = req.Ativo;
    }

    private static FornecedorDto Mapear(Fornecedor f) => new(f.Id, f.RazaoSocial, f.NomeFantasia, f.Documento, f.Email,
        f.Telefone, NormalizacaoCadastro.Dto(f.Endereco), f.Observacoes, f.Ativo);
}
