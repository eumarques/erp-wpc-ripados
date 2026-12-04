# ARCHITECTURE.md — ERP WPC Ripados

Status: **aprovada em 2026-11-25**

## 0. Decisões registradas
- **Versões fixadas na linha .NET 10 LTS** (EF Core/Identity 10.0.15, Npgsql 10.0.4). O NuGet já oferece 11.x (não-LTS) — não atualizar sem decisão explícita.
- **Permissões = claims do Identity** (`permissao` = `Modulo.Operacao`), em `AspNetUserClaims`/`AspNetRoleClaims`. Sem tabelas próprias. Catálogo em `Domain/Sistema/Sistema.cs`.
- **Chaves Guid v7** (ordenáveis). Números de venda/compra via coluna identity do PostgreSQL.
- **Sem retry automático no EF** para não conflitar com transações explícitas.
- **Exclusão em cascata desativada** para entidades do domínio (testado).
- Categorias financeiras padrão e configurações iniciais criadas via `HasData` na migration.
- Migrations aplicadas automaticamente só em Development; em produção, pelo serviço `migrador` (`--migrar`) antes de a API subir.
- **Validação no backend com DataAnnotations** (nativo do ASP.NET Core) em vez de FluentValidation — sem dependência extra; regras de negócio ficam nos serviços.
- **Angular 22** (standalone, signals, Vitest) + Angular Material 22; ícones `material-symbols` hospedados localmente (sem CDN externo); `qrcode` para o QR do 2FA.

## 0.8 Ajustes pós-produção (2026-12)
- **Consulta de CEP pela API** (`GET /api/cep/{cep}`, autenticado): a API consulta o ViaCEP (público, gratuito, sem chave) porque a CSP do frontend só permite `connect-src 'self'`. Só o CEP sai do sistema; cache de 1 dia em memória; timeout de 5 s; serviço fora do ar → 503 e o usuário preenche à mão. URL configurável em `Cep:Url` (nos testes aponta para porta fechada).
- **Inscrição Estadual do cliente** (`Clientes.InscricaoEstadual`): só pessoa jurídica; dígitos ou `ISENTO`. Preparação para NF-e (ainda não implementada).
- **Cliente obrigatório na venda:** `SimularAsync` devolve a pendência "Selecione o cliente da venda." e `RegistrarAsync` recusa (400) venda sem `ClienteId`. Vendas antigas sem cliente: `POST /api/vendas/{id}/cliente` (política `Vendas.Cancelar`) só preenche o cliente — não troca, não mexe em valores/estoque/financeiro — e registra `Venda.ClienteVinculado` na auditoria.
- **Foto do produto** (`ProdutoFotos`, 1 por produto, `bytea`): fica no banco para entrar no mesmo backup. Tabela separada para não pesar nas consultas; `Produtos.FotoAtualizadaEm` vira `fotoVersao` no DTO e vai na URL (`GET /api/produtos/{id}/foto?v=…`, cache `private, immutable`). Envio `PUT` com corpo bruto (até 1 MB, tipo conferido pelos bytes: JPEG/PNG/WebP), política `Produtos.Gerenciar`, auditado. O navegador reduz para 800 px (JPEG 85%) e a prévia usa data URL (a CSP não aceita `blob:`).
- **Backup local** (`ops/backup-local.ps1`): `pg_dump` do banco de desenvolvimento/loja em `backups/`, conferido com `pg_restore -l`, cópia opcional para pasta externa (`-Destino`), retenção de 30 arquivos.

## 0.7 Produção e auditoria (etapa 9)
- **Registros imutáveis no banco:** gatilhos PostgreSQL rejeitam UPDATE/DELETE em `LogsAuditoria`, `MovimentacoesEstoque` e `LancamentosFinanceiros` (correções são sempre lançamentos inversos). A consulta de auditoria é somente leitura.
- **Topologia:** nginx (único serviço com portas 80/443) → API (8080, rede interna) → PostgreSQL (sem porta publicada). `Proxy__Ativo=true` liga ForwardedHeaders para o IP real chegar à auditoria e ao rate limit.
- **HTTPS:** Let's Encrypt via certbot no servidor; certificados copiados com `cp -L` para `ops/nginx/certs` e webroot em `ops/nginx/certbot`.
- **Chaves DataProtection** em volume (`/chaves`) para manter sessões entre reinícios/atualizações.
- **Backup:** contêiner `postgres:17-alpine` com `pg_dump` custom a cada N horas, retenção em dias, gravação atômica (`.parcial` → final) e restauração de teste em banco temporário após cada backup (`ULTIMO_STATUS`). Cópia externa é responsabilidade da operação (`docs/OPERACAO.md`).
- **Logs:** JSON no console, rotação pelo driver `json-file` do Docker (5 × 10 MB).

## 0.6 Financeiro (etapa 7)
- **Caixa físico único** (índice parcial: um aberto). Todo lançamento em dinheiro carrega `CaixaId`; esperado = abertura + entradas em dinheiro − saídas em dinheiro (vendas, quitações, suprimento, sangria). PIX/cartão não entram na gaveta.
- **Regimes no DRE:** vendas por competência (data da venda, só concluídas: receita, descontos, CMV = custo congelado na venda, taxas); despesas e outras receitas por caixa (lançamentos líquidos de estornos), excluindo origens de venda, suprimento/sangria e a categoria "Compras de mercadorias" (vira estoque → CMV).
- Categoria "Suprimento e sangria" tem tipo `Transferencia` (não é receita nem despesa). Categorias automáticas (Vendas, Taxas, Compras, Transferências) não aceitam lançamento manual.
- Contas e caixa com `xmin` (concorrência otimista); quitação/estorno sempre geram lançamento (imutável) — nada é apagado.

## 0.5 Cadastros e compras (etapas 5–6)
- CPF/CNPJ validados por dígito verificador (`DocumentoFiscal`) no backend e no frontend; CPF mascarado em listagens e para quem não gerencia clientes; auditoria de clientes sem dados pessoais. LGPD: exportação (JSON) e anonimização (`Clientes.Anonimizar`), mantendo as vendas sem identificação.
- Compras: custo do produto = **custo médio ponderado** recalculado antes da entrada; cancelamento não recalcula custo. Pagamento ao fornecedor gera `ContasPagar` (à vista já quitada + lançamento de saída; a prazo em parcelas mensais, centavos na 1ª).
- `BloquearProdutosAsync` recarrega apenas entidades inalteradas (as modificadas na transação já foram lidas sob bloqueio).

## 0.4 Interface (revisão UI/UX após a etapa 4)
- Direção visual: **Flat + Swiss minimalista, densidade de dados**, cores neutras com status em semáforo (perfil "Inventory & Stock Management" do ui-ux-pro-max). Glassmorphism foi descartado por prejudicar a legibilidade no PDV.
- **Paleta própria** gerada por `ng g @angular/material:theme-color` em `src/_theme-colors.scss`: verde-floresta `#2F5D4E` (primária), madeira `#9C6B3C` (terciária), neutro esverdeado. Barra lateral escura fixa (`--barra-*`) com destaque cor de madeira; logotipo em CSS (ripas).
- Componentes M3 ajustados por `*-overrides` (sem `::ng-deep`): cantos de 8 px em botões/campos, diálogos e menus em `surface-container-lowest`, tabelas 44/48 px, filtros com densidade -4. Utilitários globais: `.superficie`, `.filtros`, `.selo`, `.estado-vazio`, `.botao-perigo`, `.numero`.
- Barra superior com trilha "Seção › Página" e data; página inicial com indicadores do dia calculados das vendas reais (concluídas) e estoque baixo.
- Só tokens M3 (`--mat-sys-*`); nada de cores fixas nos componentes, exceto no comprovante impresso (preto no branco). **Modo escuro** automático pelo sistema (`color-scheme: light dark`) e opção Claro/Escuro/Sistema no menu do usuário (`TemaService`, preferência local).
- Fonte **Inter** hospedada localmente (`@fontsource-variable/inter`), sem CDN externo (CSP/LGPD); números tabulares em valores e quantidades.
- Acessibilidade: `strong-focus-indicators`, link "Pular para o conteúdo", foco no `<main>` ao trocar de rota, `aria-current` no menu, pendências do PDV em região `aria-live`, status com texto + cor (selos `.selo.sucesso/.alerta/.perigo`), mostrar/ocultar senha, `prefers-reduced-motion`.
- Menu agrupado (Operação / Cadastros / Administração); a página inicial mostra atalhos reais para os módulos liberados ao usuário.

## 0.3 Vendas e PDV (etapa 4)
- **`CalculadoraVenda` (Domain) é a fonte única dos totais**: o PDV chama `POST /api/vendas/simular` a cada alteração e o registro recalcula tudo. O cliente envia só produto, quantidade, desconto e pagamentos — **nunca preço ou custo**.
- Regras: desconto manual em R$ limitado por `Vendas.DescontoMaximoVendedorPercentual` (acima disso exige `Vendas.DescontoAcimaLimite` e é auditado); **desconto PIX** (`Vendas.DescontoPixPercentual`, configurável) só quando 100% do pagamento é PIX e incide após o desconto manual; PIX/cartão não podem exceder o total; troco só sai do dinheiro; parcelamento só no crédito (até `Vendas.MaximoParcelasCredito`); **cartão exige taxa configurada** para a forma/parcelas (sem taxa = venda bloqueada, evitando lucro distorcido). Desconto rateado proporcionalmente nos itens (resíduo no maior item).
- Registro em uma transação: bloqueia produtos → calcula com preços do cadastro → grava venda (gera número) → baixa estoque (`ServicoEstoque`) → lança receita por forma de pagamento e taxa de cartão como despesa (`LancamentosFinanceiros`).
- **Cancelamento** não apaga: status `Cancelada` + motivo, estorno de estoque e lançamentos inversos (saldo financeiro da venda volta a zero). `xmin` na venda impede cancelamento duplo concorrente. CHECK no banco garante `Total = Subtotal - Desconto`.
- Comprovante não fiscal (80 mm) em rota fora do layout, aberto em nova janela para impressão.
- Lançamentos de cartão são registrados na data da venda pelo valor bruto (taxa como despesa). Recebíveis por parcela da operadora e vínculo com caixa ficam para a etapa 7.

## 0.2 Estoque (etapa 3)
- **Saldo só muda por `Produto.Movimentar`** (setter privado): valida quantidade > 0, justificativa em ajuste manual, bloqueia negativo (ou exige justificativa quando autorizado) e devolve a `MovimentacaoEstoque` com saldo anterior/posterior.
- **`ServicoEstoque.MovimentarAsync`** é o ponto único usado por ajustes e, nas próximas etapas, por vendas, cancelamentos e compras. Exige transação aberta; agrupa itens por produto e bloqueia as linhas com `SELECT ... FOR UPDATE` em ordem de Id (sem deadlock), recarregando entidades já rastreadas.
- Edição cadastral não toca no saldo; conflito de `xmin` causado por movimentação concorrente é resolvido atualizando só o token.
- Camada Application acessa o banco por `IAppDbContext` (DbSets + bloqueio), sem repositórios genéricos. Busca usa `LIKE` em `lower()` com curingas escapados.
- Custo e margem só são retornados a quem tem `Produtos.Gerenciar`. Estoque inicial no cadastro exige `Estoque.Ajustar`.
- Exceções de domínio → ProblemDetails (`TratadorExcecoes`): 400 regra, 404 não encontrado, 409 conflito/duplicidade/concorrência.
- Enums trafegam como texto no JSON.

## 0.1 Autenticação (etapa 2)
- Cookie `wpc.sessao` (HttpOnly, SameSite=Strict, Secure em produção), 10h deslizantes.
- **CSRF:** todo GET em `/api/*` emite o cookie legível `XSRF-TOKEN`; o Angular devolve no cabeçalho `X-XSRF-TOKEN`; filtro global `ValidarAntiforgeryFiltro` valida POST/PUT/PATCH/DELETE. Após login, o frontend faz `GET /api/auth/eu` para renovar o token (ele é vinculado ao usuário).
- **Política padrão (fallback)** exige login + `AcessoLiberadoRequirement`: bloqueia tudo enquanto houver senha temporária ou administrador sem sessão MFA (`amr=mfa`). Exceções: `/api/auth/*` e `/api/conta/*` (política `SomenteAutenticado`).
- **Permissões:** uma policy por permissão (`[Authorize(Policy = Permissoes.X)]`). Administrador recebe todas via claims do perfil; vendedor recebe claims individuais.
- Alterar usuário/permissões atualiza o *security stamp* → sessão revalidada em até 1 min.
- Bloqueio: 5 senhas erradas → 15 min. Rate limit por IP: login 10/min, global 300/min (configurável em `LimiteRequisicoes`).
- Primeiro admin criado por `AdminInicial__Usuario/Senha` (só se não existir admin), com troca de senha obrigatória.
- 2FA de administrador controlado por `Seguranca:Exigir2faAdministradores` (padrão `true`; `false` em `appsettings.Development.json` a pedido do proprietário). **Em Production é sempre obrigatório**, independentemente da configuração (`PoliticaDoisFatores`, coberto por teste).
- Auditoria (`LogsAuditoria`): login/falha/bloqueio, logout, troca de senha, 2FA, criação/edição/redefinições de usuário.

## 1. Stack

| Camada | Tecnologia | Motivo |
|---|---|---|
| Backend | .NET 10 LTS, ASP.NET Core Web API | Requisito; LTS |
| ORM | Entity Framework Core 10 + Npgsql | Migrations versionadas, consultas parametrizadas (anti SQL Injection) |
| Banco | PostgreSQL 17 (Docker) | Gratuito, transações robustas |
| Autenticação | ASP.NET Core Identity (cookie HttpOnly + antiforgery) | Evita token em localStorage (XSS); 2FA TOTP nativo |
| Frontend | Angular (versão estável atual) + Angular Material | Gratuito, componentes responsivos e acessíveis |
| Gráficos | Chart.js (ng2-charts) | Leve, open source |
| Logs | Serilog (console + arquivo) | Gratuito; logs estruturados |
| Testes | xUnit, Testcontainers (PostgreSQL real), Angular/Vitest | Testes de integração contra banco real |
| Infra | Docker Compose (api, web/nginx, db, backup) | Mesmo ambiente em dev e produção |

Nenhum serviço pago. Locale `pt-BR`, moeda `BRL`, fuso `America/Sao_Paulo`.

## 2. Estrutura de pastas

```
erp-wpc-ripados/
├── ARCHITECTURE.md
├── PROGRESS.md
├── docker-compose.yml            # db, api, web, backup
├── docker-compose.override.yml   # ajustes de desenvolvimento
├── .env.example                  # segredos via variáveis de ambiente (nunca commitar .env)
├── backend/
│   ├── WpcErp.sln
│   ├── src/
│   │   ├── WpcErp.Domain/          # entidades, enums, regras puras (sem dependências)
│   │   ├── WpcErp.Application/     # casos de uso, DTOs, validações (FluentValidation), interfaces
│   │   ├── WpcErp.Infrastructure/  # EF Core, DbContext, migrations, Identity, auditoria
│   │   └── WpcErp.Api/             # controllers, middlewares, autenticação, rate limiting
│   └── tests/
│       ├── WpcErp.UnitTests/         # regras de domínio (estoque, cálculos financeiros)
│       └── WpcErp.IntegrationTests/  # API + PostgreSQL real (Testcontainers)
├── frontend/
│   └── src/app/
│       ├── core/        # auth, guards, interceptors, tratamento de erros, formatação BR
│       ├── shared/      # componentes reutilizáveis (tabela paginada, filtros, diálogos)
│       ├── layout/      # menu lateral, cabeçalho, shell responsivo
│       └── features/    # dashboard, produtos, estoque, pdv, vendas, clientes,
│                        # fornecedores, compras, financeiro, relatorios, usuarios, configuracoes
├── ops/
│   ├── backup/          # script pg_dump agendado + script de teste de restauração
│   └── nginx/           # configuração HTTPS / headers de segurança
└── docs/                # documentação técnica complementar
```

Organização por módulo (feature) dentro de cada camada — sem abstrações extras (sem repositório genérico sobre o EF Core, sem CQRS/MediatR).

## 3. Modelo de dados (principais tabelas)

**Acesso:** tabelas do Identity (`AspNetUsers`, `AspNetRoles`, claims de permissão), `LogsAuditoria`.

**Cadastros:** `Categorias`, `Produtos` (SKU único, custo, preço, estoque atual, estoque mínimo, ativo), `Clientes`, `Fornecedores`.

**Estoque:** `MovimentacoesEstoque` (tipo: Entrada/Saída/Ajuste/Estorno, quantidade, saldo após, origem: Venda/Compra/Ajuste, justificativa, usuário, data).

**Vendas:** `Vendas` (status: Concluída/Cancelada), `VendaItens` (preço e custo congelados no momento da venda), `VendaPagamentos` (forma, valor, parcelas, taxa aplicada).

**Compras:** `Compras`, `CompraItens`.

**Financeiro:** `ContasPagar`, `ContasReceber`, `LancamentosCaixa` (receita/despesa, categoria), `Caixas` (abertura/fechamento), `TaxasCartao` (bandeira/forma/parcelas → %).

**Configurações:** `Configuracoes` (chave/valor tipado — ex.: desconto PIX = 5%, desconto máximo do vendedor).

## 4. Regras de integridade

- Valores monetários em `numeric(18,2)`; percentuais em `numeric(5,2)`. Nunca `float`.
- Toda operação de estoque/financeiro roda em **transação única** (venda + baixa de estoque + pagamentos + lançamento).
- Concorrência otimista no saldo do produto (`xmin` do PostgreSQL) — evita duas vendas consumirem o mesmo item.
- Estoque negativo bloqueado por padrão; liberado só com permissão `Estoque.PermitirNegativo` e registrado em auditoria.
- Cancelamento **não apaga** a venda: muda status e gera movimentação de estorno + estorno financeiro.
- Relatórios de receita filtram `Status = Concluída`.
- Ajuste manual exige justificativa obrigatória.
- Exclusão lógica (`Ativo = false`) para cadastros com histórico.

## 5. Segurança

- Identity: senha forte, bloqueio após 5 tentativas (lockout), 2FA TOTP **obrigatório** para administradores.
- Cookie `HttpOnly`, `Secure`, `SameSite=Strict` + token antiforgery (CSRF).
- Rate limiting nativo do ASP.NET Core (mais restrito no login).
- Autorização por *policies* geradas a partir das permissões (menor privilégio: vendedor só recebe o necessário).
- Angular faz sanitização padrão (XSS); headers CSP, HSTS, X-Content-Type-Options via nginx.
- HTTPS obrigatório em produção (HSTS + redirecionamento).
- Segredos (conexão do banco, senha do admin inicial) apenas em variáveis de ambiente.
- LGPD: coleta mínima de dados de clientes, CPF mascarado nas listagens, logs sem dados sensíveis, exportação/anonimização sob solicitação.
- Auditoria: quem, quando, o quê (valores antes/depois) para ajustes, cancelamentos, descontos, permissões e configurações.
- Backup diário com `pg_dump` (retenção configurável) + script de restauração testado em banco temporário.

## 6. Tratamento de erros e validação

- Middleware global → respostas `ProblemDetails` (RFC 9457), sem expor stack trace em produção.
- Validação no backend (DataAnnotations + regras nos serviços) é a fonte da verdade; frontend replica com Reactive Forms.

## 7. Etapas

1. Arquitetura e banco de dados
2. Autenticação e segurança
3. Produtos e estoque
4. Vendas e PDV
5. Clientes e fornecedores
6. Compras
7. Financeiro
8. Dashboard e relatórios
9. Testes, auditoria e preparação para produção
