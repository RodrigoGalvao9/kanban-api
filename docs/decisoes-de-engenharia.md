# Decisões de engenharia

Cada decisão com o contexto, a escolha e o motivo. Quando relevante, o que mudaria a decisão no futuro.

## Estrutura

### D1. Dois repositórios, um para o back e outro para o front

- **Escolha:** `kanban-api` e `kanban-web`, independentes.
- **Motivo:** simplicidade para quem está começando nas duas tecnologias. A única ligação entre eles é o contrato HTTP (rotas e JSON).
- **Consequência:** a sincronia entre as interfaces do front e os DTOs do back é manual.

### D2. Um único projeto, com as camadas como pastas

- **Escolha:** `Controllers/`, `Application/`, `Domain/`, `Infrastructure/` dentro de `Kanban.Api`.
- **Motivo:** mantém a separação conceitual do C4 sem a burocracia de vários projetos.
- **Revisitar quando:** o projeto crescer ou for preciso impor a separação (um projeto não pode referenciar o outro). Separar é mover as pastas para novos projetos.

### D3. Regra de negócio no Service, não no Controller

- **Escolha:** o Controller só recebe a requisição e devolve o código HTTP; o Service aplica as regras e fala com o DbContext.
- **Motivo:** é o que o C4 define, e deixa as regras testáveis sem passar por HTTP.

## Tecnologia

### D4. .NET 10 e EF Core 10

- **Contexto:** o SDK instalado era o 10. Uma sugestão inicial de usar pacotes 8.x não combinava.
- **Escolha:** pacotes do EF Core na mesma versão principal do SDK.

### D5. Swagger UI via `Swashbuckle.AspNetCore.SwaggerUI` sobre o OpenAPI nativo

- **Contexto:** o template do .NET 9+ não traz mais a interface.
- **Escolha:** manter o gerador nativo (`AddOpenApi`/`MapOpenApi`) e adicionar só a UI.
- **Alternativa considerada:** Scalar. Fica como opção.

### D6. PostgreSQL

- **Escolha:** PostgreSQL, acessado pelo EF Core com Npgsql; o esquema é aplicado pelo migrador do `kanban-database` (FluentMigrator).
- **Histórico:** o requisito inicial era SQLite. A troca veio com a decisão de publicar a aplicação com vários usuários, o que pede um banco com escritores concorrentes de verdade, backup por `pg_dump` e um servidor separado da API.
- **Diferenças que importaram na troca:** o Postgres impõe o tamanho dos textos (`varchar`), recusa o caractere nulo em texto (D38) e roda em `READ COMMITTED`, o que tornou necessário o bloqueio de quadro (D37). A ordenação por nome passou a depender da collation do banco.
- **Sem dados migrados:** os dados que existiam eram de teste e foram descartados; a M001 foi reescrita em dialeto Postgres, em vez de ganhar uma migration de conversão.

## Modelo de dados

### D7. Unicidade de nome por escopo, no banco

- **Escolha:** índice único em `Nome` (Quadro), `(QuadroId, Nome)` (Coluna) e `(ColunaId, Nome)` (Cartão).
- **Motivo:** o banco é a última defesa contra duplicidade, inclusive em requisições simultâneas. O Service faz uma checagem antes só para devolver uma mensagem clara (409).

### D8. Cascade delete no banco

- **Escolha:** `OnDelete(Cascade)` de Quadro para Coluna e de Coluna para Cartão.
- **Motivo:** implementa os "efeitos" da especificação sem código extra.

### D9. `Cor` como enum de 1 a 4, com nomes provisórios

- **Escolha:** `Cor1` a `Cor4`.
- **Pendência:** trocar pelos nomes reais das cores quando forem definidos.

### D10. Descrição do cartão opcional, até 2500 caracteres

- **Motivo:** criar um cartão só com o nome deve bastar; o detalhe vem depois.
- **Comportamento:** vazia ou só com espaços vira `null`, para o banco guardar "sem descrição" de um único jeito.
- **Limite:** no DTO (quem barra de fato) e no DbContext (documenta o modelo).

## Posição e ordenação

### D11. Posições espaçadas de 1000 em 1000

- **Escolha:** nova posição no fim = última + 1000; no meio = média entre os vizinhos.
- **Motivo:** permite inserir entre dois itens sem reescrever os demais. Reindexação só quando os vizinhos não têm mais espaço.
- **Consequência:** apagar um item deixa "buracos" nas posições, o que não importa porque só a ordem conta.

### D12. Índice de `Posicao` não único no banco

- **Contexto:** a especificação diz que a posição é única dentro do quadro/coluna.
- **Escolha:** garantir a unicidade pela aplicação, mantendo o índice de `Posicao` sem `IsUnique`.
- **Motivo:** durante a reindexação, atualizar posições uma a uma poderia gerar conflito momentâneo, porque um índice único é verificado linha a linha (no Postgres, só uma constraint `DEFERRABLE` adiaria a checagem).
- **Risco:** o índice não impede duplicidades por si só. A serialização vem do bloqueio de quadro (D37); `ConcorrenciaMovimentosTests` verifica a mesma lacuna na mesma coluna e a criação simultânea de colunas e de cartões.
- **Revisitar quando:** houver escritores fora desses serviços (outro processo gravando posições) ou a unicidade precisar ser garantida pelo próprio banco.

### D13. Mover recebe os vizinhos, e o servidor calcula a posição

- **Escolha:** o cliente informa anterior e posterior; o servidor calcula e valida que são vizinhos (400 caso contrário).
- **Motivo:** o cliente nunca precisa conhecer os números de posição; funciona bem com drag-and-drop.

### D14. Regras extras do Mover Cartão

- **Destino no mesmo quadro:** mover para outro quadro retorna 400. Não estava na especificação e é fácil de remover (um bloco marcado no código).
- **Nome repetido no destino:** retorna 409 com mensagem clara, em vez de deixar o índice único do banco estourar com um erro genérico.

## API

### D15. Exceções próprias de negócio

- **Escolha:** `NaoEncontradoException`, `ConflitoException` e `RequisicaoInvalidaException`.
- **Motivo:** o .NET e o EF lançam `InvalidOperationException` e `KeyNotFoundException` por outros motivos. Capturá-las para devolver 404/409 poderia disfarçar bugs reais.
- **Alternativa:** Result pattern (retornar resultado em vez de lançar). Mais código e mais conceitos; descartado por ora.

### D16. Tratamento global com `IExceptionHandler`

- **Escolha:** um único lugar traduz exceção em status HTTP e responde em `ProblemDetails`.
- **Motivo:** evita repetir `try/catch` em cada método de cada controller. Exceções desconhecidas ficam como 500.

### D17. DTOs separados para criar, editar e ler

- **Motivo:** nunca expor a entidade diretamente, e deixar cada operação evoluir sozinha.
- **Validação:** Data Annotations nos DTOs de entrada; o ASP.NET devolve 400 automaticamente.

### D18. Códigos de resposta

- Criar: 201. Listar, abrir, editar e mover: 200. Apagar: 204.
- `PUT` substitui o estado: sem descrição no corpo, a descrição é apagada.
- Em criação de coluna e cartão usa-se `StatusCode(201, ...)`, porque ainda não há `GET` individual para montar o `Location`.

### D19. Leitura sem tracking, escrita com tracking

- Consultas de leitura usam `AsNoTracking()`. Edição e exclusão carregam a entidade com tracking, para o EF gerar o `UPDATE`/`DELETE`.

### D20. CORS restrito ao front local

- **Escolha:** política `front` liberando só `http://localhost:4200`.
- **Revisitar quando:** houver ambiente de produção.

## Testes e processo

### D21. Conventional Commits

- **Escolha:** mensagens no formato `tipo(escopo): descrição` (`feat`, `fix`, `test`, `docs`, `chore`, `refactor`).
- **Motivo:** histórico legível e padronizado. Aplicado desde o início da fase de testes.

### D22. xUnit v2 com VSTest e `coverlet.collector`

- **Contexto:** houve tentativa de migrar para o Microsoft.Testing.Platform, mas o projeto usava xUnit 2.9.3, e a propriedade necessária só existe no xUnit v3.
- **Escolha:** manter xUnit v2 com VSTest. Migrar para o v3 e o MTP fica como tarefa isolada futura.

### D23. Banco dos testes: PostgreSQL real

- **Escolha:** um Postgres real com as migrations reais, e não o provider `InMemory` do EF nem um SQLite no lugar do banco de produção.
- **Motivo:** o `InMemory` não aplica índices únicos nem cascade, e os testes de concorrência só significam algo no mesmo motor de produção.
- **Como:** um servidor para toda a execução (Testcontainers, ou o indicado em `KANBAN_TEST_POSTGRES`), com um banco novo por fábrica ou por `BancoDeTeste`. O CI usa um Postgres como serviço do job.
- **Sem pool de conexões:** cada banco de teste teria o seu pool, e as conexões ociosas esgotavam o limite de 100 clientes do Postgres (erro `53300`).
- **Trava de segurança:** a fábrica aborta se o banco em uso não tiver o prefixo `kanban_test_`.

### D24. Testes de caracterização para o que a especificação não define

- **Escolha:** onde o comportamento não está especificado, o teste registra o comportamento atual (ver `estrategia-de-testes.md`).
- **Consequência:** mudar esse comportamento exige mudar o teste de propósito.

### D25. Caixa-preta não depende do valor de `Posicao`

- **Escolha:** os testes HTTP verificam a ordem, não os números. A caixa-branca confere posições exatas.
- **Motivo:** o passo de 1000 é detalhe interno e pode mudar sem quebrar o contrato.

## Segurança

Panorama completo em [seguranca.md](seguranca.md).

### D26. Campos desconhecidos no corpo são ignorados em silêncio

- **Escolha:** postura permissiva, sem recusar o campo extra.
- **Alternativa:** recusar com 400 qualquer campo que a API não conheça. Pega erros de digitação do cliente, mas pode quebrar clientes antigos quando o contrato evoluir.
- **Garantia:** a defesa contra overposting é a ausência dos campos de controle nos DTOs de entrada, verificada por testes de comportamento e por reflexão.

### D27. A API não sanitiza nome nem descrição

- **Escolha:** gravar e devolver o texto como veio. Filtrar `<` e `>` no servidor bloquearia nomes legítimos e daria falsa sensação de segurança.
- **Consequência:** escapar é responsabilidade de quem exibe. No front, nunca usar `[innerHTML]` nem `bypassSecurityTrust*` com esses campos.

### D28. Mensagens de erro de JSON inválido são sanitizadas

- **Motivo:** a mensagem padrão revelava nomes de tipos e posições internas.
- **Escolha:** a resposta de modelo inválido troca as mensagens do leitor de JSON por um texto genérico e mantém as de validação.

### D29. `X-Content-Type-Options: nosniff` em toda resposta

- **Escolha:** middleware com `OnStarting`, porque o tratador de exceções limpa a resposta e um cabeçalho colocado direto se perderia nos erros.

### D30. CORS com uma origem fixa, sem credenciais e sem curinga

- **Escolha:** só `http://localhost:4200`, escrita no código.
- **Revisitar quando:** houver outro ambiente (ler da configuração).

### D31. Sem autenticação nem autorização

- **Escolha:** a API é só para uso local. Ver o checklist de publicação em `seguranca.md`.

### D32. Documentação da API só em desenvolvimento

- **Escolha:** Swagger e OpenAPI dentro de `IsDevelopment()`, com teste em ambiente de produção.

### D33. Build falha com vulnerabilidade alta ou crítica

- **Escolha:** `Directory.Build.props` com `NuGetAuditMode=all` e `NU1903;NU1904` como erro.
- **Custo:** uma advisory nova pode quebrar o build sem mudança no código. A saída é atualizar o pacote ou suprimir o aviso.

### D34. Erros de requisição do servidor devolvem o status original

- **Contexto:** o corpo acima do limite devolvia 500 porque o handler global não reconhecia a exceção do Kestrel.
- **Escolha:** o handler devolve o status da exceção (ex.: 413), com mensagem fixa, para não repassar detalhes do servidor. 500 continua reservado a bug real.

### D35. Limite de 64 KB no corpo da requisição

- **Motivo:** o maior corpo legítimo (uma descrição de 2500 caracteres) tem poucos KB, e o padrão do Kestrel é de dezenas de MB.
- **Verificação:** só manual, porque o servidor de teste não é o Kestrel.

### D36. Detalhe genérico para conflitos

- **Contexto:** as exceções de conflito continham mensagens específicas de cada recurso, que o handler global poderia expor em `detail`.
- **Escolha:** responder todo 409 com `Já existe um recurso com os dados informados.`, sem repassar mensagem específica nem conteúdo enviado pelo cliente.
- **Garantia:** teste do handler verifica a padronização; o teste HTTP de conteúdo hostil confirma que a resposta JSON não ecoa o payload.
- **Conflito vindo do banco:** quando duas requisições simultâneas passam pela checagem prévia e o índice único barra a segunda (erro `23505`), o handler também responde 409 com o mesmo detalhe genérico.

### D37. Posições calculadas sob bloqueio do quadro

- **Contexto:** no Postgres, cada transação roda em `READ COMMITTED`. Duas requisições simultâneas liam o mesmo estado, calculavam a mesma lacuna e gravavam posições duplicadas. Isso valia para mover e também para criar (ler a última posição e somar 1000).
- **Escolha:** criar e mover coluna ou cartão abrem uma transação e travam a linha do quadro (`SELECT ... FOR UPDATE`) antes de ler e calcular. A segunda requisição espera e lê o estado já atualizado.
- **Motivo:** uma única linha por quadro é simples, não gera deadlock e também impede que o quadro seja apagado no meio da operação.
- **Custo:** operações de posição no mesmo quadro são serializadas; irrelevante para o uso esperado.
- **Limite conhecido:** excluir coluna ou cartão não usa o bloqueio. Uma exclusão simultânea a um movimento do mesmo item pode terminar em erro 500 em vez de 404 (sem teste).
- **Garantia:** `ConcorrenciaMovimentosTests`.

### D38. Caractere nulo recusado na entrada

- **Contexto:** o PostgreSQL não aceita U+0000 em texto, e o SQLite aceitava. O teste de texto hostil já exigia que esse caractere não causasse erro 500.
- **Escolha:** o atributo `[SemCaractereNulo]` em `Nome` e `Descricao` responde 400, sem alterar o texto em silêncio.
- **Garantia:** `CaractereNuloTests`. O atributo não aparece no documento OpenAPI.

### D39. Dono do quadro e nome único por usuário

- **Escolha:** só o quadro tem dono (`Quadros.UsuarioId`, `NOT NULL`, FK com `ON DELETE CASCADE`). Colunas e cartões herdam o acesso pelo quadro, então não ganham coluna de dono.
- **Nome único por usuário:** o índice `(UsuarioId, Nome)` substitui o índice único global do nome do quadro.
- **Usuários:** e-mail único, guardado normalizado (minúsculas, sem espaços nas pontas) pela aplicação. O hash da senha será calculado pela aplicação, junto com a autenticação (Patch 4).
- **Quadros anteriores aos usuários:** a M002 os entrega a `legado@kanban.local`, cuja `SenhaHash` não confere com senha alguma; só existe se havia quadros.
- **Estado atual:** o dono do quadro criado é o usuário do token (`IUsuarioAtual`). Quadros (Patch 5a), colunas (5b) e cartões (5c) são filtrados por dono, e o nome do quadro é único por usuário. A posse de uma coluna vem do quadro, e a de um cartão vem da coluna e do quadro. O recurso de outro usuário responde 404, idêntico ao de um id que não existe (nunca 403), e um movimento só aceita coluna de destino e cartões de referência do próprio usuário.
- **Garantia:** `ModeloDeUsuariosTests`; o campo `UsuarioId` é proibido em DTOs de entrada (`ArquiteturaTests`) e ignorado no corpo (`OverpostingTests`).
- **Rede contra regressão:** `IsolamentoGenericoDasRotasTests` lê todas as operações do OpenAPI e, para cada rota com id, confere com dois usuários que o recurso alheio dá 404 idêntico ao de um id inexistente e que o dono consegue usá-lo. Ele **falha** se surgir uma rota sem id que não esteja na lista conferida, um parâmetro de rota sem mapeamento, ou uma rota com corpo sem corpo de exemplo; assim, uma rota nova não passa sem que alguém decida sobre a posse.

### D40. Autenticação com e-mail, senha e JWT

- **Escolha:** cadastro (`POST /auth/registrar`) e login (`POST /auth/entrar`) próprios, com a tabela `Usuarios` e o `PasswordHasher` do ASP.NET Core Identity usado isoladamente (PBKDF2 com sal por senha). O login devolve um JWT assinado com HS256.
- **Por que não o Identity completo:** o esquema pertence ao `kanban-database` (FluentMigrator); o Identity traria cerca de sete tabelas para escrever à mão na migration, sem uso para este projeto.
- **A chave vem do ambiente** (`Jwt__Key`, mínimo de 32 caracteres) e a API **não inicia** sem ela (`ValidateOnStart`). Em desenvolvimento há uma chave óbvia no `appsettings.Development.json`, que não é carregado em Production.
- **Issuer e audience são textos fixos**, nunca derivados do endereço do servidor, para o token continuar valendo se a URL mudar (por exemplo, com um túnel).
- **Token curto:** 60 minutos (`Jwt__MinutosDeValidade`), sem refresh token por ora. O token leva só `sub`, `email`, `jti` e as datas.
- **Sem vazamento de quais e-mails existem no login:** e-mail inexistente e senha errada dão a mesma resposta 401, e o tempo é equalizado conferindo a senha contra um hash de equilíbrio. Hash inválido no banco (como o do usuário legado) vale como senha errada, nunca como 500.
- **Cadastro aberto, com chave para fechá-lo** (`Registro__Habilitado=false`; quem já tem conta continua entrando). Registrar um e-mail que já existe responde 409; isso revela que o e-mail existe. É o preço de não ter verificação por e-mail.
- **Senha:** entre 10 e 128 caracteres; o teto evita que uma senha gigante vire trabalho caro de hash. Sem regras de composição.
- **Validação do token:** assinatura, emissor, destinatário e validade (folga de 30 s). O algoritmo é fixo em HS256, então `alg: none` e outros algoritmos são recusados. Os claims mantêm os nomes originais (`MapInboundClaims` desligado): o usuário vem de `sub`, que só vale como inteiro positivo.
- **Recusa sem pista:** qualquer token inválido recebe a mesma resposta 401, com `WWW-Authenticate: Bearer` e sem dizer o motivo (expirado, assinatura, destinatário...). O token só é lido do cabeçalho `Authorization`, nunca da query string.
- **Token de usuário apagado:** `GET /auth/eu` consulta o banco e responde 401, em vez de confiar só no token.
- **Login exigido em tudo, por padrão:** uma política padrão (`FallbackPolicy`) exige usuário autenticado em toda rota; só `registrar` e `entrar` declaram `[AllowAnonymous]` (e o documento OpenAPI, só em desenvolvimento). Uma rota nova nasce protegida, e dois testes impedem exceções sem querer: um por reflexão (só esses dois métodos são anônimos) e um que lê todas as operações do OpenAPI e exige 401 sem token.
- **Swagger de desenvolvimento com o botão Authorize:** o documento OpenAPI declara o esquema Bearer (JWT), exigido globalmente, e as duas operações anônimas o dispensam. Isso só descreve a API para o Swagger UI; quem barra as requisições sem token continua sendo a política de autorização.
- **O dono vem do token:** `IUsuarioAtual` lê o `sub` do token já validado; o cliente nunca informa o dono. Ao criar um quadro confere-se que a conta ainda existe: token de conta apagada recebe 401.
- **Estado atual:** os dados já são separados por usuário (D39), e há limitação de taxa por IP no login e no cadastro (D42).
- **Garantia:** `AutenticacaoTests`, `ValidacaoDeTokenTests`, `AuthServiceTests` e `ConfiguracaoJwtTests`.

### D41. Dependências: auditoria como erro e Dependabot

- **Escolha:** `NuGetAuditMode=all`, com NU1903 e NU1904 como erro (o build falha com vulnerabilidade alta ou crítica, inclusive em dependência transitiva), mais o Dependabot para propor as atualizações.
- **Por quê:** a auditoria sozinha só avisa quando o CI já quebrou. Caso real: a advisory `GHSA-jhxf-6qff-p2jg` (dezembro de 2026) derrubou o `dotnet restore`; a saída foi fixar `Microsoft.Bcl.Cryptography` na 10.0.16, versão que o `Microsoft.IdentityModel.Tokens` não pedia.
- **Segurança x versão:** atualizações de segurança são individuais e imediatas, e o cooldown não as atrasa. Atualizações de versão são semanais, agrupadas (`dotnet`, `testes`, `acoes`) e esperam 5 dias depois do lançamento, para não adotar uma versão publicada às pressas ou comprometida.
- **Majors ignorados** nos pacotes presos ao .NET (AspNetCore, EF Core, Extensions, Bcl, System, Npgsql), nas imagens `dotnet/*` e no `postgres`: subir de major é decisão manual. No Postgres, em particular, a imagem nova não abre o volume da versão antiga; exige migrar os dados.
- **Versões flutuantes** (`10.*`, `8.*`, `4.*`) no `.csproj` não são tocadas pelo Dependabot: resolvem para a mais nova a cada restore, e quem as vigia é a auditoria.
- **O labeler não roda em PRs do Dependabot:** o token de um workflow disparado por ele é somente leitura. O próprio Dependabot aplica os rótulos (`dependências` e, nas imagens e nos workflows, `infra`), e esses rótulos precisam existir no repositório.
- **Fora do alcance:** a imagem `postgres:17` do job de testes do CI e a dos `docker run` da documentação não são vistas pelo Dependabot e acompanham a do Compose à mão. O submódulo do banco também não é monitorado (o ecossistema `gitsubmodule` poderia fazê-lo).

### D42. Limitação de taxa por IP

- **Escolha:** o limitador nativo do ASP.NET Core (`AddRateLimiter`), com janela fixa por IP e três regras: um teto **geral** (300 requisições por minuto) e dois limites mais apertados, **login** (10 por 5 minutos) e **cadastro** (5 por hora). Passou do limite, a resposta é **429** com `Retry-After` e uma mensagem genérica. Tudo configurável em `LimitesDeTaxa` (por exemplo, `LimitesDeTaxa__Login__Limite`).
- **Por que o limite de login importa:** sem ele, qualquer cliente testa senhas à vontade. Com 10 tentativas a cada 5 minutos, um IP chega a cerca de 2.900 por dia, o que torna inviável adivinhar uma senha de 10 caracteres ou mais.
- **Antes da autenticação no pipeline:** quem erra em série é barrado sem gastar o hash PBKDF2 de cada tentativa. Tentativas certas e erradas contam do mesmo jeito: depois do limite, nem a senha certa passa.
- **No IPv6, o /64 conta como um cliente:** quem controla um bloco /64 troca de endereço à vontade, então o IP inteiro seria um limite fácil de contornar. O IPv4 mapeado em IPv6 vale como o IPv4.
- **Limite por IP, e só isso:** um ataque distribuído (muitos IPs contra uma conta) não é contido, e não há bloqueio por conta. Bloquear por conta teria o preço de deixar qualquer pessoa trancar a conta de outra. A decisão fica para quando houver motivo.
- **Atrás de um proxy:** o IP que o limitador enxerga é o do proxy, a não ser que a API confie nos cabeçalhos de encaminhamento (`X-Forwarded-For`). Sem isso, todos os clientes dividem um único limite, que segue seguro, mas um atacante pode esgotá-lo para todos. Confiar nesses cabeçalhos sem restringir quais proxies valem seria pior (o atacante escolheria o próprio IP), então isso é tratado junto com o Nginx e o túnel (próximo passo).
- **Nos testes**, todos os requests vêm do mesmo "cliente", então os limites ficam altíssimos por padrão e só os testes de limitação os apertam. Um filtro de teste permite escolher o IP por cabeçalho.
- **Garantia:** `LimiteDeTaxaTests`.

## Pontos em aberto

- Testes automatizados: fases 1 a 4 concluídas; falta a fase 5 (extras). Ver `estrategia-de-testes.md`.
- Comportamentos hoje registrados por testes de caracterização, **sem decisão tomada**:
  - O nome é sensível a maiúsculas (`"Trabalho"` e `"trabalho"` são nomes diferentes).
  - O limite de tamanho vale para o texto enviado, antes de remover espaços das pontas.
  - O limite conta unidades UTF-16, então um emoji vale 2.
- Nome feito só de caracteres invisíveis (como o espaço de largura zero): os testes só garantem que não dá erro 500; é preciso decidir se isso deve ser aceito.
- Origem do CORS na configuração, em vez de fixa no código.
- Para uma eventual publicação: HSTS e ocultar o cabeçalho `Server` (autenticação e limitação de taxa já existem; ver `seguranca.md`).
- A última medição conhecida de cobertura é histórica (fim da fase 4); gerar novo relatório para identificar o estado atual dos ramos cobertos.
- Não existe `GET` de cartão ou coluna individual, então a descrição só é lida na resposta de criar/editar/mover. O "Abrir quadro" não traz descrição, como na especificação.
- Nomes reais das cores.
- Ordenação por nome depende da collation do banco (na imagem padrão do Postgres, `en_US.utf8`); com o SQLite era binária. Decidir se a collation deve ser fixada.
- Excluir coluna ou cartão durante um movimento do mesmo item (ver D37).
- Paginação na listagem de quadros, se o volume crescer.
