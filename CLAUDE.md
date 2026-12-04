# ERP WPC Ripados — instruções para o Claude Code

## Como trabalhar neste projeto
- **Responder sempre em português (pt-BR).**
- O projeto segue 9 etapas, **uma por vez**: implementar → testar → corrigir → resumo curto → commit/push (só com aprovação do usuário).
- Economia de tokens: não repetir explicações, não reescrever arquivos sem necessidade, ler o código antes de alterar, mudanças pequenas.
- Sem serviços pagos sem autorização. Segurança, integridade dos dados e funcionamento real são prioridade.
- Antes de continuar, ler `PROGRESS.md` (andamento) e `ARCHITECTURE.md` (decisões técnicas). Manter os dois atualizados.
- Repositório privado: `github.com/eumarques/erp-wpc-ripados` (branch `main`). Commits terminam com a linha de coautoria do Claude.

## Ambiente (Windows, PowerShell 5.1)
- **Não** reescrever código com `Get-Content | Set-Content` (corrompe acentos UTF-8). Usar Edit/Write ou `[IO.File]::ReadAllText/WriteAllText` com `UTF8Encoding($false)`.
- Pare a API antes de `dotnet build/test` (`Get-Process WpcErp.Api | Stop-Process -Force`): ela trava os arquivos de `bin/`.
- **Disco C: tem pouco espaço** (~10 GB). Não construir as imagens Docker de produção localmente (SDK .NET + Node ≈ 3–4 GB) — isso já encheu o disco uma vez.
- Testes de integração usam Testcontainers (Docker Desktop precisa estar aberto).

## Como rodar (desenvolvimento)
```powershell
docker compose up -d --wait                                            # PostgreSQL em 127.0.0.1:5433
cd backend;  dotnet run --project src/WpcErp.Api --launch-profile http  # API http://localhost:5270
cd frontend; npx ng serve                                              # UI  http://localhost:4200 (proxy /api)
```
Uso diário na loja: atalho "ERP WPC (local)" → `ops/iniciar-local.ps1` (API em Release, UI em modo produção acessível na rede local).
Testes: `dotnet test` em `backend/` · `npx ng test --watch=false` em `frontend/`.
Segredos de dev ficam no user-secrets da API e no `.env` (fora do Git). 2FA de admin desligado só em Development.

## Situação atual — as 9 etapas estão concluídas
Etapa 9 entregue em 2026-11-27 (auditoria imutável + tela, deploy Docker/nginx/HTTPS, backup com teste de restauração, `docs/OPERACAO.md`).
Pendente: testar o build das imagens de produção no servidor (não localmente). Próximos passos: só a pedido do usuário.

Ambiente de demonstração (opcional, não usado no dia a dia): banco `wpc_erp_demo`, API 5271 e UI 4201, usuário `demo`.
