# PROGRESS.md — ERP WPC Ripados

| # | Etapa | Status |
|---|---|---|
| 0 | Proposta de arquitetura | ✅ Aprovada |
| 1 | Arquitetura e banco de dados | ✅ Concluída (2026-11-25) |
| 2 | Autenticação e segurança | ⏳ Próxima |
| 3 | Produtos e estoque | ⏳ Pendente |
| 4 | Vendas e PDV | ⏳ Pendente |
| 5 | Clientes e fornecedores | ⏳ Pendente |
| 6 | Compras | ⏳ Pendente |
| 7 | Financeiro | ⏳ Pendente |
| 8 | Dashboard e relatórios | ⏳ Pendente |
| 9 | Testes, auditoria e produção | ⏳ Pendente |

## Como rodar (desenvolvimento)
```powershell
copy .env.example .env            # e troque a senha
docker compose up -d --wait       # PostgreSQL em 127.0.0.1:${POSTGRES_PORT}
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=wpc_erp;Username=wpc_erp;Password=<senha do .env>" --project src/WpcErp.Api
dotnet run --project src/WpcErp.Api   # aplica migrations em Development; GET /api/saude
dotnet test                            # requer Docker (Testcontainers)
```
Nova migration: `dotnet ef migrations add <Nome> --project src/WpcErp.Infrastructure --startup-project src/WpcErp.Api --output-dir Persistencia/Migrations`

## Etapa 1 — entregue
- Solução .NET 10: Domain, Application, Infrastructure, Api + UnitTests, IntegrationTests.
- Entidades de todos os módulos, mapeamentos, constraints (CHECK, UNIQUE), concorrência otimista em `Produtos` (xmin), um único caixa aberto.
- Migration `Inicial` (26 tabelas) + seed de configurações (desconto PIX 5%, desconto máx. vendedor 10%, 12 parcelas) e categorias financeiras.
- Tratamento global de erros (ProblemDetails), endpoint `/api/saude`.
- docker-compose com PostgreSQL 17; segredos via `.env` / user-secrets.
- Testes: 11 aprovados (2 unitários, 9 de integração com PostgreSQL real).

## Pendências conhecidas
- Frontend Angular será criado na etapa 2 (tela de login é o primeiro uso).
- Dockerfiles da API/web, nginx/HTTPS e backup: etapa 9.

## Ambiente verificado (2026-11-25)
.NET 10.0.402 · Node 24.19.0 · npm 11.17.0 · Docker 29.8.2 · Git 2.55.0.

## Histórico
- 2026-11-25 — Arquitetura aprovada; etapa 1 concluída.
