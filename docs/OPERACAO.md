# Operação em produção — ERP WPC Ripados

Guia para instalar, atualizar, proteger com HTTPS e fazer backup/restauração do sistema em um servidor Linux.
Todos os comandos são executados **no servidor**, na pasta do projeto (ex.: `/opt/wpc-erp`).

## 1. Requisitos

- Servidor Linux (Ubuntu 24.04 LTS ou similar) com pelo menos 2 GB de RAM e 20 GB de disco.
- Docker Engine e o plugin Docker Compose instalados.
- Um domínio (ex.: `erp.suaempresa.com.br`) apontando (registro DNS A/AAAA) para o IP do servidor.
- Portas 80 e 443 liberadas no firewall. **Nenhuma outra porta precisa ficar aberta** (o banco não é exposto).

## 2. Componentes

| Serviço    | Função                                                                 |
|------------|------------------------------------------------------------------------|
| `db`       | PostgreSQL 17 (volume `pgdata`). Só acessível pela rede interna.        |
| `migrador` | Aplica as migrations e cria o administrador inicial; encerra em seguida. |
| `api`      | API .NET. Só recebe tráfego do nginx.                                   |
| `web`      | nginx: HTTPS, cabeçalhos de segurança, interface Angular e proxy `/api`. |
| `backup`   | `pg_dump` periódico + teste automático de restauração.                  |

As chaves de proteção de dados (cookies de login) ficam no volume `chaves`: se ele for perdido, todos precisam entrar de novo.

## 3. Primeira instalação

```bash
git clone https://github.com/eumarques/erp-wpc-ripados.git /opt/wpc-erp
cd /opt/wpc-erp
cp .env.prod.example .env.prod
chmod 600 .env.prod
openssl rand -base64 32        # use para POSTGRES_PASSWORD
nano .env.prod                 # preencha POSTGRES_PASSWORD e ADMIN_SENHA_INICIAL
```

Antes de subir, emita o certificado HTTPS (seção 4). Depois:

```bash
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
docker compose -f docker-compose.prod.yml --env-file .env.prod ps
```

No primeiro acesso (`https://seu-dominio`), entre com `ADMIN_USUARIO` e a senha inicial: o sistema exige a troca da
senha e a configuração da verificação em duas etapas (2FA) do administrador. Em seguida, **apague o valor de
`ADMIN_SENHA_INICIAL`** do `.env.prod` e rode `up -d` de novo (ela só é usada se ainda não existir administrador;
sem ela e sem administrador, o `migrador` registra um aviso no log).

> Sem `POSTGRES_PASSWORD` a compose não sobe: ela recusa com a mensagem "defina no .env.prod".

## 4. HTTPS com Let's Encrypt (gratuito)

O nginx espera `fullchain.pem` e `privkey.pem` em `CERTIFICADOS_DIR` (padrão `./ops/nginx/certs`) como arquivos
comuns. Os arquivos de `/etc/letsencrypt/live/` são links simbólicos, por isso são **copiados com `cp -L`**.

### 4.1 Emissão inicial (antes de subir o `web`)

```bash
sudo apt install certbot
sudo certbot certonly --standalone -d erp.suaempresa.com.br --agree-tos -m seu-email@dominio --no-eff-email
sudo mkdir -p ops/nginx/certs ops/nginx/certbot
sudo cp -L /etc/letsencrypt/live/erp.suaempresa.com.br/{fullchain,privkey}.pem ops/nginx/certs/
sudo chmod 600 ops/nginx/certs/privkey.pem
```

### 4.2 Renovação automática

Com o sistema no ar, a renovação usa o webroot servido pelo nginx (`CERTBOT_WEBROOT`, padrão `./ops/nginx/certbot`).
Mude a renovação para webroot e instale o gancho que copia os certificados e recarrega o nginx:

```bash
sudo certbot reconfigure --cert-name erp.suaempresa.com.br --webroot -w /opt/wpc-erp/ops/nginx/certbot
sudo tee /etc/letsencrypt/renewal-hooks/deploy/wpc-erp.sh >/dev/null <<'EOF'
#!/bin/sh
cp -L "$RENEWED_LINEAGE/fullchain.pem" "$RENEWED_LINEAGE/privkey.pem" /opt/wpc-erp/ops/nginx/certs/
chmod 600 /opt/wpc-erp/ops/nginx/certs/privkey.pem
cd /opt/wpc-erp && docker compose -f docker-compose.prod.yml --env-file .env.prod exec -T web nginx -s reload
EOF
sudo chmod +x /etc/letsencrypt/renewal-hooks/deploy/wpc-erp.sh
sudo certbot renew --dry-run    # deve terminar sem erros
```

O pacote `certbot` já agenda a renovação (timer do systemd). Confira com `systemctl list-timers | grep certbot`.

## 5. Atualização de versão

```bash
cd /opt/wpc-erp
docker compose -f docker-compose.prod.yml --env-file .env.prod exec backup sh /scripts/backup.sh   # backup antes
git pull
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
docker image prune -f
```

O `migrador` roda de novo e aplica apenas as migrations novas; a API só sobe se ele terminar com sucesso.
Se a atualização falhar, volte o código (`git checkout <versão anterior>`), suba de novo e, se a migration já tiver
alterado o banco, restaure o backup feito antes (seção 7).

## 6. Backup

- O serviço `backup` gera `BACKUP_DIR/wpc_erp_AAAAMMDD_HHMMSS.dump` a cada `BACKUP_INTERVALO_HORAS` (padrão 24 h) e
  apaga os mais antigos que `BACKUP_RETENCAO_DIAS` (padrão 30).
- Após cada backup, ele **restaura o arquivo em um banco temporário** e confere tabelas, migrations e administrador.
  O resultado fica em `BACKUP_DIR/ULTIMO_STATUS` (`OK …` ou `FALHA …`).
- O arquivo é gravado primeiro como `.parcial` e só depois renomeado, para nunca existir um backup pela metade.

Verificação rápida:

```bash
cat backups/ULTIMO_STATUS
ls -lh backups/
docker compose -f docker-compose.prod.yml --env-file .env.prod logs --tail 50 backup
```

Backup manual a qualquer momento:

```bash
docker compose -f docker-compose.prod.yml --env-file .env.prod exec backup sh /scripts/backup.sh
```

> **Cópia externa é obrigatória.** Um backup que fica só no mesmo servidor se perde junto com ele. Copie a pasta
> `backups/` diariamente para outro lugar (outro servidor, armazenamento externo, HD criptografado), por exemplo com
> `rsync` ou `rclone` agendado no `cron`. Os arquivos contêm dados pessoais de clientes (LGPD): guarde-os com acesso restrito.

## 7. Restauração

### 7.1 Testar um backup específico (sem afetar o sistema)

```bash
docker compose -f docker-compose.prod.yml --env-file .env.prod exec backup \
  sh /scripts/testar-restauracao.sh /backups/wpc_erp_20261127_030000.dump
```

### 7.2 Restaurar de verdade (substitui os dados atuais)

```bash
C="docker compose -f docker-compose.prod.yml --env-file .env.prod"
$C exec backup sh /scripts/backup.sh                     # guarda o estado atual, por segurança
$C stop api web                                          # ninguém usando o sistema durante a restauração
$C exec backup dropdb --if-exists wpc_erp
$C exec backup createdb wpc_erp
$C exec backup pg_restore --no-owner --exit-on-error -d wpc_erp /backups/wpc_erp_20261127_030000.dump
$C up -d                                                 # migrador aplica migrations mais novas, se houver
```

Use o nome do banco definido em `POSTGRES_DB`. Depois de restaurar, entre no sistema e confira as últimas vendas e o saldo de estoque.

## 8. Rotina e monitoramento

| Quando        | O que verificar                                                                  |
|---------------|-----------------------------------------------------------------------------------|
| Diariamente   | `backups/ULTIMO_STATUS` = `OK` e cópia externa feita.                             |
| Semanalmente  | `docker compose … ps` (todos `running`; `db` `healthy`; `migrador` `exited (0)`), espaço em disco (`df -h`).     |
| Mensalmente   | Restauração manual de um backup antigo (7.1), atualizações do sistema operacional. |
| Ao atualizar  | Backup antes, `git pull`, `up -d --build`, conferir o login.                     |

Logs (JSON, com rotação do Docker): `docker compose -f docker-compose.prod.yml --env-file .env.prod logs -f api`.
Ações dos usuários ficam no menu **Administração › Auditoria** (somente leitura; o banco impede alterar ou apagar esses registros).

## 9. Segurança

- `.env.prod`, `backups/` e `ops/nginx/certs/` nunca vão para o Git (já estão no `.gitignore`).
- Mantenha o servidor atualizado (`apt upgrade`) e acesse por SSH com chave, sem senha.
- O banco não publica porta; para consultas pontuais use `docker compose … exec db psql -U wpc_erp wpc_erp`.
- O 2FA é obrigatório para administradores em produção.
