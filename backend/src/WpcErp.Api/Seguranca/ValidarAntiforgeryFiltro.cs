using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WpcErp.Api.Seguranca;

/// <summary>Proteção CSRF: valida o token em toda requisição que altera dados (POST/PUT/PATCH/DELETE).</summary>
internal sealed class ValidarAntiforgeryFiltro(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metodo = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo)) return;

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = 400,
                Title = "Token de segurança inválido",
                Detail = "Recarregue a página e tente novamente.",
            }) { StatusCode = 400 };
        }
    }
}
