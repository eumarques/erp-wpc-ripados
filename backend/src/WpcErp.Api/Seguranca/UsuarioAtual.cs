using System.Security.Claims;
using WpcErp.Application.Comum;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Seguranca;

internal sealed class UsuarioAtual(IHttpContextAccessor accessor) : IUsuarioAtual
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? Id => Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public string? Nome => Principal?.FindFirstValue(ClaimsErp.Nome);
    public string? Ip => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
