using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WpcErp.Infrastructure.Persistencia;

/// <summary>Usado apenas por "dotnet ef migrations add" (não conecta ao banco).</summary>
internal sealed class AppDbContextDesignFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var conexao = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Database=wpc_erp_design";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(conexao).Options;
        return new AppDbContext(options, TimeProvider.System);
    }
}
