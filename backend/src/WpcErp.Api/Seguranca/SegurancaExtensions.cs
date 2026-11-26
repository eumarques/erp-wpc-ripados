using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Application.Comum;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Seguranca;

public static class SegurancaExtensions
{
    public const string PoliticaLimiteLogin = "login";
    public const string CookieXsrf = "XSRF-TOKEN";

    public static IServiceCollection AddSeguranca(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        // Em produção os cookies só trafegam por HTTPS.
        var politicaSecure = env.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

        services.AddHttpContextAccessor();
        services.AddScoped<IUsuarioAtual, UsuarioAtual>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "wpc.sessao";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = politicaSecure;
            o.ExpireTimeSpan = TimeSpan.FromHours(10);
            o.SlidingExpiration = true;
            // API: responder 401/403 em vez de redirecionar para página de login.
            o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, o =>
        {
            o.Cookie.Name = "wpc.2fa";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = politicaSecure;
        });
        services.Configure<SecurityStampValidatorOptions>(o =>
        {
            // Alterações de permissão/desativação derrubam a sessão em até 1 minuto.
            o.ValidationInterval = TimeSpan.FromMinutes(1);
            o.OnRefreshingPrincipal = c =>
            {
                var mfa = c.CurrentPrincipal?.FindFirst(ClaimsErp.MetodoAutenticacao);
                if (mfa is not null && c.NewPrincipal?.Identity is ClaimsIdentity nova
                    && !nova.HasClaim(ClaimsErp.MetodoAutenticacao, mfa.Value))
                    nova.AddClaim(new Claim(ClaimsErp.MetodoAutenticacao, mfa.Value));
                return Task.CompletedTask;
            };
        });

        services.AddSingleton<PoliticaDoisFatores>();
        services.AddSingleton<IAuthorizationHandler, AcessoLiberadoHandler>();
        services.AddAuthorization(o =>
        {
            var padrao = new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .AddRequirements(new AcessoLiberadoRequirement()).Build();
            o.DefaultPolicy = padrao;
            o.FallbackPolicy = padrao; // tudo exige login, salvo [AllowAnonymous]
            o.AddPolicy(Politicas.SomenteAutenticado, p => p.RequireAuthenticatedUser());
            o.AddPolicy(Politicas.FornecedoresConsultar, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => c.User.HasClaim(Permissoes.TipoClaim, Permissoes.FornecedoresGerenciar)
                                       || c.User.HasClaim(Permissoes.TipoClaim, Permissoes.ComprasGerenciar))
                .AddRequirements(new AcessoLiberadoRequirement()));
            foreach (var permissao in Permissoes.Todas)
                o.AddPolicy(permissao, p => p.RequireAuthenticatedUser()
                    .RequireClaim(Permissoes.TipoClaim, permissao)
                    .AddRequirements(new AcessoLiberadoRequirement()));
        });

        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";
            o.Cookie.Name = "wpc.af";
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = politicaSecure;
        });

        var limites = config.GetSection("LimiteRequisicoes");
        var globalPorMinuto = limites.GetValue("GlobalPorMinuto", 300);
        var loginPorMinuto = limites.GetValue("LoginPorMinuto", 10);
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(ctx), _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = globalPorMinuto, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy(PoliticaLimiteLogin, ctx =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(ctx), _ => new FixedWindowRateLimiterOptions
                    { PermitLimit = loginPorMinuto, Window = TimeSpan.FromMinutes(1) }));
            o.OnRejected = async (ctx, ct) =>
            {
                var problem = new ProblemDetails
                {
                    Status = 429, Title = "Muitas requisições",
                    Detail = "Aguarde um minuto e tente novamente.",
                };
                await ctx.HttpContext.Response.WriteAsJsonAsync(problem, ct);
            };
        });

        return services;
    }

    private static string Ip(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    /// <summary>Cabeçalhos de segurança para todas as respostas da API.</summary>
    public static IApplicationBuilder UseCabecalhosSeguranca(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            // OnStarting: aplica inclusive em respostas de erro (o ExceptionHandler limpa os cabeçalhos).
            ctx.Response.OnStarting(() =>
            {
                var h = ctx.Response.Headers;
                h.XContentTypeOptions = "nosniff";
                h.XFrameOptions = "DENY";
                h["Referrer-Policy"] = "no-referrer";
                h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                return Task.CompletedTask;
            });
            await next();
        });

    /// <summary>
    /// Em cada GET da API, emite o token antiforgery no cookie XSRF-TOKEN (lido pelo Angular e
    /// devolvido no cabeçalho X-XSRF-TOKEN). Deve vir depois de UseAuthentication.
    /// </summary>
    public static IApplicationBuilder UseTokenXsrf(this IApplicationBuilder app, IHostEnvironment env) =>
        app.Use(async (ctx, next) =>
        {
            if (HttpMethods.IsGet(ctx.Request.Method) && ctx.Request.Path.StartsWithSegments("/api"))
            {
                var tokens = ctx.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(ctx);
                ctx.Response.Cookies.Append(CookieXsrf, tokens.RequestToken!, new CookieOptions
                {
                    HttpOnly = false, // precisa ser lido pelo JavaScript do próprio site
                    SameSite = SameSiteMode.Strict,
                    Secure = env.IsProduction() || ctx.Request.IsHttps,
                    Path = "/",
                });
            }
            await next();
        });
}
