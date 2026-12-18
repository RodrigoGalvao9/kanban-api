# Kanban API

API REST para gerenciar quadros, colunas e cartões, no estilo Kanban.
Este repositório contém apenas o **back-end**. O front-end (Angular) fica no repositório separado [kanban-web](https://github.com/RodrigoGalvao9/kanban-web).

> **Atenção:** a API exige login (JWT) e separa os dados por usuário, e limita a taxa de tentativas por IP, mas ainda faltam proteções para a internet (CORS por configuração, cabeçalhos de segurança e a configuração do proxy), listadas em [segurança](docs/seguranca.md). Não a exponha a uma rede antes de concluí-las.

## Tecnologias

- .NET 10 / ASP.NET Core Web API (com Controllers)
- Entity Framework Core 10 com PostgreSQL (Npgsql)
- Swagger UI (via `Swashbuckle.AspNetCore.SwaggerUI`) sobre o documento OpenAPI nativo

## Pré-requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Docker, para o PostgreSQL local, para o Compose e para os testes

```bash
dotnet tool install --global dotnet-ef --version "10.*"
```

## Como rodar

Você precisa de um PostgreSQL. O jeito mais simples é um container (no WSL 2 com Docker):

```bash
docker run -d --name pg-kanban -e POSTGRES_USER=kanban -e POSTGRES_PASSWORD=dev \
  -e POSTGRES_DB=kanban -p 5432:5432 postgres:17
```

Depois, no PowerShell:

```powershell
git clone --recurse-submodules https://github.com/RodrigoGalvao9/kanban-api.git
cd kanban-api

# cria ou atualiza o esquema do banco
$env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=kanban;Username=kanban;Password=dev"
dotnet run --project database\Kanban.Database

# sobe a API (em Development ela usa a connection string do appsettings.Development.json)
dotnet run --project Kanban.Api
```

A API responde em `http://localhost:5049`.

| O quê | Endereço |
|---|---|
| Swagger UI | `http://localhost:5049/swagger` |
| Documento OpenAPI (JSON) | `http://localhost:5049/openapi/v1.json` |

Se a porta for outra, ela está em `Kanban.Api/Properties/launchSettings.json`.

## Como rodar com Docker Compose

No WSL 2 com Docker disponível, execute na raiz do repositório (para este workspace, `/mnt/c/Users/Rodrigo/Desktop/Codigo/kanban-api`):

```bash
cd /mnt/c/Users/Rodrigo/Desktop/Codigo/kanban-api
cp .env.example .env     # e defina POSTGRES_PASSWORD (ex.: openssl rand -hex 24)
docker compose up --build
```

O Compose inicia três serviços:

- `postgres`: o banco, com os dados no volume `kanban-pgdata` e sem porta publicada no host.
- `migrator`: roda as migrations do `kanban-database` e termina.
- `api`: só sobe depois que o `migrator` conclui com sucesso.

A API roda em `Production`, então o Swagger e o OpenAPI **não** são expostos. Ela fica em `http://localhost:5049`, acessível só a partir da própria máquina.

Para validar a imagem e a inicialização real do container, rode o teste de fumaça no WSL 2 com Docker disponível:

```sh
cd /mnt/c/Users/Rodrigo/Desktop/Codigo/kanban-api
bash tests/container-smoke.sh
```

O teste constrói as imagens do `migrator` e da API sem cache, sobe o Postgres, o `migrator` e a API com uma senha descartável e espera até 90 segundos que a listagem de quadros responda (o que prova que as migrations rodaram e que a API conversa com o banco). Ele usa uma porta e um projeto Compose isolados e remove os containers e volumes temporários ao terminar.

Para parar os containers, use `Ctrl+C` ou execute `docker compose down`. Os dados do banco permanecem no volume `kanban-pgdata`; para removê-los também, execute `docker compose down --volumes`.

## Estrutura do projeto

Um único projeto, com as camadas do modelo C4 representadas como **pastas**:

```
Kanban.Api/
├── Controllers/       Recebem a requisição HTTP e delegam ao Service
├── Application/       Casos de uso (Services), DTOs e exceções de negócio
│   ├── Dtos/
│   └── Excecoes/
├── Domain/            Entidades: Quadro, Coluna, Cartao e o enum Cor
├── Infrastructure/    KanbanDbContext (EF Core) e tratamento global de exceções
├── Migrations/        Esquema está em outro projeto, mas as migrations são copiadas para cá(kanban-database)
├── Program.cs         Configuração e registro de serviços
└── appsettings*.json  Configuração (a connection string de produção vem do ambiente; a de desenvolvimento está no appsettings.Development.json)
```

Fluxo de uma requisição: **Controller → Service (Application) → DbContext (Infrastructure)**.
Regra de negócio fica no Service; o Controller só traduz HTTP.

## Rotas

Todas sob `/api/v1`.

### Autenticação

| Método | Rota | Operação |
|---|---|---|
| POST | `/auth/registrar` | Criar uma conta (e-mail e senha de 10 a 128 caracteres) |
| POST | `/auth/entrar` | Entrar e receber um token JWT (`accessToken`, `tipoDoToken`, `expiraEm`) |
| GET | `/auth/eu` | Dados do usuário do token (exige `Authorization: Bearer <token>`) |

Todas as demais rotas exigem `Authorization: Bearer <token>` e respondem 401 sem ele. O segredo que assina os tokens vem do ambiente:

| Variável | Para quê |
|---|---|
| `Jwt__Key` | Segredo de assinatura, mínimo de 32 caracteres. Obrigatório: a API não inicia sem ele (no Compose, `JWT_KEY` do `.env`) |
| `Jwt__MinutosDeValidade` | Validade do token (padrão 60) |
| `Registro__Habilitado` | `false` fecha o cadastro de novos usuários (padrão `true`) |
| `LimitesDeTaxa__Login__Limite` e `__JanelaSegundos` | Tentativas de login por IP numa janela (padrão 10 a cada 300 s); passou, a resposta é 429 |
| `LimitesDeTaxa__Registro__Limite` e `__JanelaSegundos` | Cadastros por IP numa janela (padrão 5 por hora) |
| `LimitesDeTaxa__Global__Limite` e `__JanelaSegundos` | Teto geral de requisições por IP (padrão 300 por minuto) |

Em desenvolvimento, o `appsettings.Development.json` traz uma chave própria para desenvolvimento. No Swagger de desenvolvimento (`/swagger`), chame `POST /auth/entrar`, clique em **Authorize**, cole **só o token** (sem a palavra `Bearer`) e confirme; ele fica salvo no navegador. Em outros clientes HTTP, envie o cabeçalho `Authorization: Bearer <token>`.\n
### Quadro

| Método | Rota | Operação |
|---|---|---|
| POST | `/quadros` | Criar quadro |
| GET | `/quadros` | Listar quadros (sem colunas e cartões, ordenados por nome) |
| GET | `/quadros/{quadroId}` | Abrir quadro completo (colunas e cartões ordenados por posição) |
| PUT | `/quadros/{quadroId}` | Editar quadro |
| DELETE | `/quadros/{quadroId}` | Apagar quadro (apaga colunas e cartões) |

### Coluna

| Método | Rota | Operação |
|---|---|---|
| POST | `/quadros/{quadroId}/colunas` | Criar coluna (vai para o fim do quadro) |
| PUT | `/colunas/{colunaId}` | Editar coluna |
| PATCH | `/colunas/{colunaId}/posicao` | Mover coluna |
| DELETE | `/colunas/{colunaId}` | Apagar coluna (apaga seus cartões) |

### Cartão

| Método | Rota | Operação |
|---|---|---|
| POST | `/colunas/{colunaId}/cartoes` | Criar cartão (vai para o fim da coluna) |
| PUT | `/cartoes/{cartaoId}` | Editar cartão |
| PATCH | `/cartoes/{cartaoId}/posicao` | Mover cartão (dentro da coluna ou para outra do mesmo quadro) |
| DELETE | `/cartoes/{cartaoId}` | Apagar cartão |

## Regras de negócio

- `Nome`: obrigatório, até 250 caracteres.
  - Quadro: único no sistema.
  - Coluna: único **dentro do quadro**.
  - Cartão: único **dentro da coluna**.
- `Cor`: obrigatória, valores de 1 a 4.
- `Descricao` (cartão): opcional, até 2500 caracteres. Vazia ou só com espaços vira `null`.
- `Posicao`: gerada pelo sistema, nunca informada pelo cliente.
- Apagar um quadro apaga suas colunas e os cartões delas. Apagar uma coluna apaga seus cartões.

### Mover (coluna e cartão)

O cliente informa o item **anterior** e o **posterior** (vazio = início ou fim). O sistema calcula a nova posição entre os dois. As posições são espaçadas de 1000 em 1000; quando não há mais espaço entre dois vizinhos, a lista inteira é reindexada (1000, 2000, 3000...).

Corpo para mover coluna:

```json
{ "colunaAnteriorId": 3, "colunaPosteriorId": 5 }
```

Corpo para mover cartão:

```json
{ "colunaDestinoId": 2, "cartaoAnteriorId": 8, "cartaoPosteriorId": null }
```

## Erros

Os erros seguem o formato `ProblemDetails` (RFC 9457), com `status`, `title` e `detail`.

| Status | Quando |
|---|---|
| 400 | Dados inválidos (nome vazio, cor fora de 1-4, texto grande demais) ou referências de posição incoerentes |
| 401 | E-mail ou senha inválidos no login, ou token ausente ou inválido |
| 403 | Cadastro de novos usuários desabilitado |
| 404 | Quadro, coluna ou cartão não encontrado |
| 409 | Nome duplicado dentro do seu escopo; `detail` é genérico e não repete o nome enviado |
| 413 | Corpo da requisição acima do limite de 64 KB no Kestrel |
| 500 | Erro inesperado (bug) |

As respostas de erro incluem `status`, `title` e `detail`. O formato é `ProblemDetails`; a validação do MVC usa `application/problem+json`, enquanto o handler global atualmente responde com `application/json`.

## CORS

Liberado apenas para `http://localhost:4200` (o front em desenvolvimento). Se a porta do front mudar, ajuste a política `front` no `Program.cs`.

## Banco de dados

O banco é PostgreSQL e o esquema é mantido no repositório kanban-database (migrations com FluentMigrator). Para mudá-lo, crie uma nova migration lá, faça push, rode git submodule update --remote database aqui e ajuste o mapeamento na API.

## Documentação adicional

- [Diário de bordo](docs/diario-de-bordo.md): o passo a passo da construção e o que foi aprendido
- [Decisões de engenharia](docs/decisoes-de-engenharia.md): o que foi decidido e por quê
- [Estratégia de testes](docs/estrategia-de-testes.md): organização, execução, cobertura e itens pendentes
- [Diário de testes](docs/diario-de-testes.md): histórico da criação e evolução da suíte
- [Segurança](docs/seguranca.md): ameaças cobertas, limitações e checklist antes de publicar

## Comunidade

- [Como contribuir](.github/CONTRIBUTING.md)
- [Código de Conduta](.github/CODE_OF_CONDUCT.md)
- [Política de Segurança](.github/SECURITY.md): como relatar uma vulnerabilidade
- [Acessibilidade](.github/ACCESSIBILITY.md): como relatar uma barreira

## Testes

```bash
dotnet test
```

Estrutura, etiquetas, cobertura e o que ainda falta estão em [docs/estrategia-de-testes.md](docs/estrategia-de-testes.md). O histórico está em [docs/diario-de-testes.md](docs/diario-de-testes.md).

## Convenção de commits

O projeto segue [Conventional Commits](https://www.conventionalcommits.org/pt-br/) (`tipo(escopo): descrição`).

## Status

As 13 operações do back-end estão implementadas. A suíte automatizada cobre regras funcionais, segurança e infraestrutura; execute `dotnet test` para verificar o estado atual.
