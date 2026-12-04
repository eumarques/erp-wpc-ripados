# PROGRESS.md — ERP WPC Ripados

| # | Etapa | Status |
|---|---|---|
| 0 | Proposta de arquitetura | ✅ Aprovada |
| 1 | Arquitetura e banco de dados | ✅ Concluída (2026-11-25) |
| 2 | Autenticação e segurança | ✅ Concluída (2026-11-25) |
| 3 | Produtos e estoque | ✅ Concluída (2026-11-25) |
| 4 | Vendas e PDV | ✅ Concluída (2026-11-25) |
| 5 | Clientes e fornecedores | ✅ Concluída (2026-11-25) |
| 6 | Compras | ✅ Concluída (2026-11-25) |
| 7 | Financeiro | ✅ Concluída (2026-11-25) |
| 8 | Dashboard e relatórios | ✅ Concluída (2026-11-25) |
| 9 | Testes, auditoria e produção | ✅ Concluída (2026-11-27) |

## Como rodar (desenvolvimento)
```powershell
copy .env.example .env            # e troque a senha
docker compose up -d --wait       # PostgreSQL em 127.0.0.1:${POSTGRES_PORT}

cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=wpc_erp;Username=wpc_erp;Password=<senha do .env>" --project src/WpcErp.Api
dotnet user-secrets set "AdminInicial:Usuario" "admin" --project src/WpcErp.Api
dotnet user-secrets set "AdminInicial:Senha" "<senha temporária forte>" --project src/WpcErp.Api
dotnet run --project src/WpcErp.Api --launch-profile http   # http://localhost:5270 (aplica migrations em Development)

cd ../frontend
npm install
npx ng serve                        # http://localhost:4200 (proxy /api → 5270)
```
Testes: `dotnet test` em `backend/` (requer Docker) · `npx ng test --watch=false` em `frontend/`.

Nova migration: `dotnet ef migrations add <Nome> --project src/WpcErp.Infrastructure --startup-project src/WpcErp.Api --output-dir Persistencia/Migrations`

## Etapa 1 — entregue
- Solução .NET 10 (Domain, Application, Infrastructure, Api + testes), modelo de dados completo, migration `Inicial`, constraints, concorrência otimista em `Produtos`, seed de configurações e categorias financeiras, docker-compose.

## Etapa 2 — entregue
- **Backend:** Identity com cookie HttpOnly, login + 2FA TOTP (obrigatório para admin) + códigos de recuperação, troca obrigatória de senha temporária, bloqueio por tentativas, rate limiting, CSRF, cabeçalhos de segurança, permissões por policy, gestão de usuários, auditoria, mensagens em PT-BR, admin inicial via variáveis.
- **Frontend:** Angular 22 + Material, login (senha → 2FA / recuperação), troca de senha, configuração de 2FA com QR code, layout responsivo com menu lateral, gestão de usuários (busca, ordenação, paginação, permissões por módulo, redefinir senha/2FA, desbloquear), interceptor global de erros, locale pt-BR/BRL.
- **Testes:** backend 20 (2 unitários + 18 integração, incluindo fluxo completo de 2FA, bloqueio, CSRF, 429, permissões); frontend 9 (guards, validadores). Teste manual ponta a ponta via proxy OK.

## Etapa 3 — entregue
- **Backend:** categorias (CRUD + ativar/desativar), produtos (lista paginada com busca, filtros por categoria/situação/estoque baixo e ordenação; cadastro com estoque inicial; edição; ativar/desativar), ajustes manuais com justificativa, histórico de movimentações com filtros por produto/tipo/origem/período. Bloqueio de linha garante integridade sob concorrência. Auditoria de todas as alterações.
- **Frontend:** tela de Produtos (tabela paginada no servidor, filtros, margem, alerta de estoque baixo), diálogos de produto, categorias e ajuste (prévia do saldo final), tela de Movimentações com filtro por período. Menu: Produtos, Estoque.
- **Testes:** backend 37 (10 unitários + 27 integração, incl. 12 retiradas simultâneas com saldo 5 → exatamente 5 aceitas e histórico consistente); frontend 11.

## Etapa 4 — entregue
- **Backend:** cálculo de venda no domínio (desconto manual com limite, desconto PIX configurável, troco, parcelas, taxas da maquininha, rateio), simulação, registro transacional com baixa de estoque e lançamentos financeiros, cancelamento com estorno completo, histórico com filtros (número, situação, forma, período), configurações editáveis (parâmetros de venda, dados da empresa, taxas por forma/parcelas) com validação e auditoria.
- **Frontend:** PDV (busca/leitor de SKU com Enter, carrinho, desconto em R$ ou %, PIX com desconto automático, múltiplos pagamentos, parcelas com taxa, troco, pendências em tempo real, atalhos F2/F9), diálogo de venda concluída, comprovante 80 mm para impressão, histórico de vendas com detalhe e cancelamento, tela de Configurações. Menu: PDV, Vendas, Configurações.
- **Testes:** backend 59 (23 unitários + 36 integração, incl. última unidade disputada por 4 vendas simultâneas e 5 cancelamentos simultâneos); frontend 12.

## Revisão UI/UX (após etapa 4)
- Fonte Inter local, modo escuro (sistema/claro/escuro), foco visível forte, link "pular para o conteúdo", foco no conteúdo ao navegar, menu agrupado por seção, página inicial com atalhos, mostrar/ocultar senha, spinner nos botões de login e finalizar venda, pendências do PDV anunciadas a leitores de tela, selos de status padronizados com texto, estados vazios com ação, números tabulares, `100dvh` no celular, suporte a movimento reduzido. Build e 12 testes do frontend OK.

## Ajustes a pedido (2026-11-25)
- 2FA de administrador desativado no ambiente de desenvolvimento (`appsettings.Development.json`). Em produção continua obrigatório. Senha do `admin` local redefinida a pedido (sem troca obrigatória).

## Etapa 5 — entregue
- **Backend:** clientes (PF/PJ, CPF/CNPJ com dígito verificador, telefone, e-mail, endereço com UF/CEP validados, consentimento LGPD) e fornecedores; busca por nome/documento/telefone; CPF mascarado em listagens e para quem só consulta; exportação dos dados do titular (JSON com compras) e anonimização irreversível com permissão própria `Clientes.Anonimizar`; auditoria sem dados pessoais; consulta de fornecedores liberada também para `Compras.Gerenciar`; filtro de vendas por cliente.
- **Frontend:** telas de Clientes e Fornecedores (busca, situação, paginação, diálogos com endereço reutilizável, formatação de CPF/CNPJ/telefone), ações LGPD (exportar/anonimizar com confirmação), "Ver compras" do cliente, seleção e cadastro rápido de cliente no PDV.
- **Testes:** backend 75 (32 unitários + 43 integração); frontend 15.

## Etapa 6 — entregue
- **Backend:** registro de compra em transação (bloqueio dos produtos, **custo médio ponderado**, entrada de estoque, à vista = conta quitada + saída no caixa; a prazo = contas a pagar parceladas mês a mês), cancelamento com saída de estoque e cancelamento/estorno do pagamento (bloqueado se parcela já paga ou se as mercadorias já foram vendidas), `xmin` contra cancelamento duplo, filtros por número/NF/situação/período.
- **Correção encontrada pelos testes:** o bloqueio de produtos recarregava entidades já alteradas na transação e descartava o custo médio; agora só recarrega as inalteradas.
- **Frontend:** lista de compras, tela "Nova compra" (fornecedor, itens com custo, à vista/a prazo com prévia das parcelas), detalhe com parcelas e cancelamento. Menu: Operação › Compras.
- **Testes:** backend 83 (36 unitários + 47 integração); frontend 17.

## Etapa 7 — entregue
- **Caixa:** abertura, suprimento, sangria (não excede o esperado), fechamento com conferência (diferença exige observação), histórico. **Venda e estorno em dinheiro exigem caixa aberto** e ficam vinculados a ele; PDV avisa e desabilita "Dinheiro" com o caixa fechado.
- **Contas a pagar/receber:** criação manual parcelada, quitação (valor com juros/desconto, data, forma; dinheiro passa pelo caixa), estorno com lançamento inverso, cancelamento; totais (em aberto, vencido, vence hoje, 7 dias); parcelas de compra só se cancelam pela compra; `xmin` contra quitação dupla.
- **Fluxo de caixa:** lançamentos realizados com filtros e totais; receitas/despesas avulsas (categorias automáticas bloqueadas); categorias financeiras.
- **Resultado (DRE):** receita bruta, descontos, receita líquida, CMV, lucro bruto, taxas de cartão, despesas operacionais por categoria, outras receitas, lucro líquido e margens — vendas canceladas excluídas.
- **Correção:** consultas filtravam depois da projeção para DTO (não traduzível pelo EF); filtros movidos para a entidade.
- **Testes:** backend 90 (39 unitários + 51 integração); frontend 17.

## Etapa 8 — entregue
- **Backend:** painel por período (faturamento, vendas, ticket médio, lucro bruto, margem e comparação com o período anterior de mesma duração; série diária; formas de pagamento; top 10 produtos com lucro; vendas por vendedor; valor do estoque a custo; estoque mínimo; contas a pagar/receber em 7 dias e vencidas) e exportações CSV (vendas, produtos vendidos, posição de estoque) no padrão Excel pt-BR, com proteção contra injeção de fórmulas e auditoria de exportação.
- **Frontend:** Painel (KPIs com variação + seta + texto, gráfico de linhas Chart.js com tooltip, legenda e alternativa em tabela, rankings em barras HTML com valores escritos) e Relatórios (download dos CSVs). Paleta de dados validada com o validador da skill dataviz (CVD, contraste, claridade) nos temas claro e escuro.
- **Testes:** backend 92 (39 unitários + 53 integração); frontend 19.

## Etapa 9 — entregue
- **Auditoria:** API `/api/auditoria` (filtros por período, ação, usuário, entidade; permissão `Auditoria.Visualizar`) e tela **Administração › Auditoria** com valores antes/depois. Migration `AuditoriaImutavel`: gatilhos impedem UPDATE/DELETE em `LogsAuditoria`, `MovimentacoesEstoque` e `LancamentosFinanceiros`.
- **Produção:** `Program.cs` com ForwardedHeaders (`Proxy__Ativo`), DataProtection persistente (`/chaves`), logs JSON e `--migrar`; Dockerfiles da API e da web; nginx com HTTPS, HSTS, CSP e rate limit; `docker-compose.prod.yml` (banco sem porta exposta, migrador antes da API, rotação de logs); backup periódico com teste automático de restauração (`ops/backup`); guia `docs/OPERACAO.md` (deploy, Let's Encrypt, atualização, backup/restauração).
- **Correções na revisão:** webroot do certbot virou pasta comum (o volume nomeado não era acessível ao certbot do servidor) e certificados copiados com `cp -L` (links simbólicos do Let's Encrypt quebram ao montar); `ADMIN_SENHA_INICIAL` deixou de ser obrigatória para poder ser apagada após o 1º acesso; acento corrompido no `.gitignore`.
- **Verificações:** `dotnet list package --vulnerable --include-transitive` e `npm audit --omit=dev` sem vulnerabilidades; `docker compose -f docker-compose.prod.yml config` válido (e recusa sem `POSTGRES_PASSWORD`); `backup.sh` + `testar-restauracao.sh` executados contra o banco de dev: OK (26 tabelas, 6 migrations, admin presente). Imagens de produção não foram construídas localmente (pouco disco).
- **Testes:** backend 94 (39 unitários + 55 integração); frontend 22.

## Ajustes pós-produção (2026-11-27 a 2026-12-03)
- Orçamento (pela parede/quantidade, Black Friday, cortes e sobra por placa, presilhas opcionais, 10% de acabamento), Frete (cotação para WhatsApp), botão "Pedir dados do cliente", Vendedores e comissões, acréscimo no crédito (7% até 5x, 10% de 6x), busca local rápida no PDV, presilhas por peça, comprovante salvo em PDF.
- Cliente PJ com Inscrição Estadual; CEP preenche rua, bairro, cidade e UF (clientes e fornecedores).
- Backup local verificado com restauração (`ops/backup-local.ps1`).
- Máscaras de CEP, CPF/CNPJ e telefone; desconto PIX opcional no PDV (desligado por padrão).
- **Cliente obrigatório em toda venda** (PDV mostra pendência, API recusa) e "Vincular cliente" no detalhe de venda antiga sem cliente (permissão de cancelar vendas, auditado, não troca cliente já informado).
- Atalho de início abre o navegador na hora (`ops/carregando.html` entra no sistema quando ele responde). Desempenho no uso diário: UI em `--configuration production` e `--host '::'` (fim da espera de ~200 ms por conexão IPv6→IPv4; rede local liberada no firewall, porta 4200), API em Release sem log de SQL no console, buscas com espera menor (200–250 ms).
- Foto do produto: cadastro (adicionar/trocar/remover, reduzida no navegador), miniatura na lista de produtos e no PDV. 11 fotos das cores importadas da pasta "Cores WPC" (vídeos ficaram de fora: pesados e sem uso no balcão).
- Estoque mínimo de todos os produtos ajustado para 70 (direto no banco, a pedido; fora da auditoria).
- Revisão de código: achados em aberto (taxa do crédito sobre o total, critério do acréscimo no DRE × painel, paredes acima de 2,90 m no orçamento, vendedores admin fora da lista, corrida no relatório de comissões).

## Pendências conhecidas
- Build das imagens de produção ainda não testado (fazer no servidor, ver `docs/OPERACAO.md`).
- Aviso de build `expo/tsconfig.base` vem de `C:\Users\Tiago Marques\Downloads\tsconfig.json` (fora do projeto); inofensivo.

## Ambiente verificado (2026-11-25)
.NET 10.0.402 · Node 24.19.0 · npm 11.17.0 · Docker 29.8.2 · Git 2.55.0 · Angular 22.3.0.

## Histórico
- 2026-11-25 — Arquitetura aprovada; etapas 1 a 8 concluídas.
- 2026-11-27 — Etapa 9 concluída.
- 2026-12-03 — Ajustes pós-produção, Inscrição Estadual, CEP automático e backup local.
