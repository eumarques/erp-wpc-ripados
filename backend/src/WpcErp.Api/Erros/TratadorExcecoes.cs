using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WpcErp.Domain.Comum;

namespace WpcErp.Api.Erros;

/// <summary>Converte exceções conhecidas em ProblemDetails; as demais viram 500 genérico (logado).</summary>
internal sealed class TratadorExcecoes(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var (status, titulo, detalhe) = ex switch
        {
            NaoEncontradoException e => (404, "Não encontrado", e.Message),
            ConflitoException e => (409, "Conflito", e.Message),
            RegraNegocioException e => (400, "Operação não permitida", e.Message),
            DbUpdateConcurrencyException => (409, "Conflito",
                "O registro foi alterado por outro usuário. Recarregue e tente novamente."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (409, "Conflito", "Já existe um registro com estes dados."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CheckViolation } } =>
                (400, "Dados inválidos", "Os valores informados não são permitidos."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
                (400, "Dados inválidos", "Referência a um registro inexistente."),
            _ => (0, "", ""),
        };
        if (status == 0) return false;

        ctx.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            Exception = ex,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Detail = detalhe },
        });
    }
}
