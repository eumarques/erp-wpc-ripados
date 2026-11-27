# API — build multi-estágio; imagem final só com o runtime e usuário sem privilégios.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY WpcErp.sln ./
COPY src/WpcErp.Domain/WpcErp.Domain.csproj src/WpcErp.Domain/
COPY src/WpcErp.Application/WpcErp.Application.csproj src/WpcErp.Application/
COPY src/WpcErp.Infrastructure/WpcErp.Infrastructure.csproj src/WpcErp.Infrastructure/
COPY src/WpcErp.Api/WpcErp.Api.csproj src/WpcErp.Api/
RUN dotnet restore src/WpcErp.Api/WpcErp.Api.csproj
COPY src/ src/
RUN dotnet publish src/WpcErp.Api/WpcErp.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    TZ=America/Sao_Paulo
COPY --from=build /app .
# Diretório das chaves de proteção de dados (volume), gravável pelo usuário não-root "app".
RUN mkdir -p /chaves && chown app:app /chaves
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "WpcErp.Api.dll"]
