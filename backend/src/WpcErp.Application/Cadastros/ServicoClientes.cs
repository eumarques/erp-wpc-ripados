using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Cadastros;

public sealed class ServicoClientes(IAppDbContext db, IAuditoria auditoria, TimeProvider relogio)
{
    public const string NomeAnonimizado = "Cliente anonimizado";

    public async Task<Pagina<ClienteResumoDto>> ListarAsync(FiltroCadastro f, CancellationToken ct)
    {
        var q = db.Clientes.AsNoTracking().AsQueryable();
        if (f.Ativo is { } ativo) q = q.Where(c => c.Ativo == ativo);
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            var padrao = Consultas.PadraoContem(f.Busca);
            var digitos = DocumentoFiscal.SomenteDigitos(f.Busca);
            q = digitos.Length >= 4
                ? q.Where(c => EF.Functions.Like(c.Nome.ToLower(), padrao, @"\")
                               || (c.Documento != null && c.Documento.Contains(digitos))
                               || (c.Telefone != null && c.Telefone.Contains(digitos)))
                : q.Where(c => EF.Functions.Like(c.Nome.ToLower(), padrao, @"\")
                               || (c.Email != null && EF.Functions.Like(c.Email.ToLower(), padrao, @"\")));
        }

        var pagina = await q.OrderBy(c => c.Nome).PaginarAsync(f.Pagina, f.Tamanho, ct);
        return new Pagina<ClienteResumoDto>(pagina.Itens.Select(c => new ClienteResumoDto(c.Id, c.Nome, c.TipoPessoa,
                DocumentoFiscal.Mascarar(c.Documento), c.Telefone, c.Email, c.Endereco.Cidade, c.Endereco.Uf, c.Ativo)).ToList(),
            pagina.Total, pagina.NumeroPagina, pagina.Tamanho);
    }

    public async Task<ClienteDto> ObterAsync(Guid id, CancellationToken ct) =>
        Mapear(await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
               ?? throw new NaoEncontradoException("Cliente não encontrado."));

    public async Task<ClienteDto> CriarAsync(SalvarClienteRequest req, CancellationToken ct)
    {
        var c = new Cliente { Nome = req.Nome.Trim() };
        await Aplicar(c, req, ct);
        db.Clientes.Add(c);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Cliente.Criado", nameof(Cliente), c.Id.ToString(), ct: ct);
        return Mapear(c);
    }

    public async Task<ClienteDto> AtualizarAsync(Guid id, SalvarClienteRequest req, CancellationToken ct)
    {
        var c = await db.Clientes.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Cliente não encontrado.");
        if (c.Nome == NomeAnonimizado && c.Documento is null && !c.Ativo)
            throw new RegraNegocioException("Cliente anonimizado não pode ser editado.");
        await Aplicar(c, req, ct);
        await db.SaveChangesAsync(ct);
        // Auditoria sem dados pessoais (LGPD): só registra que houve alteração.
        await auditoria.RegistrarAsync("Cliente.Atualizado", nameof(Cliente), c.Id.ToString(), ct: ct);
        return Mapear(c);
    }

    /// <summary>LGPD (portabilidade/acesso): todos os dados do titular e suas compras.</summary>
    public async Task<object> ExportarAsync(Guid id, CancellationToken ct)
    {
        var c = await ObterAsync(id, ct);
        var compras = await db.Vendas.AsNoTracking().Where(v => v.ClienteId == id).OrderBy(v => v.Data)
            .Select(v => new
            {
                v.Numero, v.Data, Status = v.Status.ToString(), v.Total,
                Itens = v.Itens.Select(i => new { i.Produto!.Nome, i.Quantidade, i.PrecoUnitario, i.Total }),
            }).ToListAsync(ct);
        await auditoria.RegistrarAsync("Cliente.DadosExportados", nameof(Cliente), id.ToString(), ct: ct);
        return new { geradoEm = relogio.GetUtcNow(), cliente = c with { Documento = DocumentoFiscal.Formatar(c.Documento) }, compras };
    }

    /// <summary>
    /// LGPD (eliminação): remove os dados pessoais e mantém as vendas (obrigação fiscal/contábil),
    /// que passam a apontar para um registro sem identificação. Irreversível.
    /// </summary>
    public async Task AnonimizarAsync(Guid id, CancellationToken ct)
    {
        var c = await db.Clientes.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Cliente não encontrado.");
        c.Nome = NomeAnonimizado;
        c.Documento = null;
        c.InscricaoEstadual = null;
        c.Email = null;
        c.Telefone = null;
        c.Endereco = new Endereco();
        c.Observacoes = null;
        c.ConsentimentoLgpdEm = null;
        c.Ativo = false;
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Cliente.Anonimizado", nameof(Cliente), id.ToString(), ct: ct);
    }

    private async Task Aplicar(Cliente c, SalvarClienteRequest req, CancellationToken ct)
    {
        var documento = DocumentoFiscal.Normalizar(req.Documento);
        if (documento is not null)
        {
            if (req.TipoPessoa == TipoPessoa.Fisica && documento.Length != 11) throw new RegraNegocioException("Pessoa física: informe um CPF.");
            if (req.TipoPessoa == TipoPessoa.Juridica && documento.Length != 14) throw new RegraNegocioException("Pessoa jurídica: informe um CNPJ.");
            if (await db.Clientes.AnyAsync(x => x.Documento == documento && x.Id != c.Id, ct))
                throw new ConflitoException("Já existe um cliente com este documento.");
        }

        c.Nome = req.Nome.Trim();
        c.TipoPessoa = req.TipoPessoa;
        c.Documento = documento;
        c.InscricaoEstadual = NormalizacaoCadastro.InscricaoEstadual(req.InscricaoEstadual, req.TipoPessoa);
        c.Email = NormalizacaoCadastro.Texto(req.Email)?.ToLowerInvariant();
        c.Telefone = NormalizacaoCadastro.Telefone(req.Telefone);
        c.Endereco = NormalizacaoCadastro.Endereco(req.Endereco);
        c.Observacoes = NormalizacaoCadastro.Texto(req.Observacoes);
        c.Ativo = req.Ativo;
        if (req.ConsentimentoLgpd) c.ConsentimentoLgpdEm ??= relogio.GetUtcNow().UtcDateTime;
        else c.ConsentimentoLgpdEm = null;
    }

    private static ClienteDto Mapear(Cliente c) => new(c.Id, c.Nome, c.TipoPessoa, c.Documento, c.Email, c.Telefone,
        NormalizacaoCadastro.Dto(c.Endereco), c.Observacoes, c.ConsentimentoLgpdEm, c.Ativo, c.CriadoEm, c.InscricaoEstadual);
}
