# Diário de testes

Registro, em ordem, de como a suíte de testes foi construída. Complementa o [diário de bordo](diario-de-bordo.md) (que cobre a construção da API) e a [estratégia de testes](estrategia-de-testes.md) (que descreve o resultado).

## Conversa inicial: o que testar e como

- Pontos de partida: experiência prévia com xUnit, testes unitários, de integração e de componente, mas pouca base conceitual.
- Objetivos: validação e segurança, e a prática de caixa-preta/branca/cinza, regressão, exploratório, cobertura, bateria, camadas, particionamento, valor-limite, tabela de decisão e transição de estados.
- Avaliação de escopo: a lista só vira excesso se cada item for uma suíte separada. Vários itens são **lentes** sobre uma suíte só (caixa-preta/branca/cinza descrevem quanto se sabe do interior; regressão é o uso da suíte; exploratório é manual).
- Plano em cinco fases: fundação, regras e Mover, técnicas, segurança, extras.

## Fase 1: fundação

### Projeto e fábrica

- Projeto `Kanban.Api.Tests` em `tests/`, com solução na raiz.
- `Program` precisou ser tornado público (`public partial class Program { }`) para o `WebApplicationFactory`.
- `KanbanApiFactory`: cada teste recebe um SQLite em memória isolado (nome com `Guid`), mantido vivo por uma conexão aberta, com as **migrations reais** aplicadas.
- Trava de segurança: se a connection string de teste não estiver em uso, a fábrica lança erro antes de rodar migrations.

### Decisões de estilo

- `DisplayName` em frases legíveis em todos os testes (preferência registrada).
- Os testes de caixa-preta declaram os próprios tipos de resposta, em vez de reaproveitar os DTOs da API. Assim uma mudança acidental no contrato é percebida.
- Os testes não conferem o valor exato de `Posicao`, só a ordem (a caixa-branca confere números).

### Cobertura funcional por HTTP

- 2 testes de fumaça, depois CRUD de Quadro (13 testes), Coluna (13), Cartão (14) e cascade (3): **43 testes**.
- Experimento de falha provocada: comentar a checagem de nome duplicado e ver o teste de 409 falhar.

### Observação da fase

Remover o `OrderBy(Posicao)` do "Abrir quadro" não quebrava nenhum teste da fase 1. A ordem de criação coincide com a ordem de posição enquanto nada é movido.

## Fase 2: Mover, cobertura e erro inesperado

### Mover Coluna (+27 testes, total 70)

- **Caixa-branca (Service, 17 testes):** um teste por ramo do algoritmo (fim, início, meio, mover para onde já está, diferença de 2 que ainda cabe, diferença de 1 que força reindexação, início sem espaço, isolamento entre quadros) e cada validação de erro.
- **Caixa-preta (HTTP, 8 testes):** a ordem das colunas depois de mover e os códigos 400 e 404.
- **Caixa-cinza (2 testes):** reindexação conferida direto no banco (cenário montado com `UPDATE` pela própria fábrica, sem usar o DBeaver) e coerência entre resposta e banco.
- Infraestrutura nova: `BancoEmMemoria` (Service sem HTTP), `Semente` (posições exatas), `LerBancoAsync` e `AlterarBancoAsync` na base HTTP.
- Cada etapa do teste de Service usa um `DbContext` novo, para a conferência ler do banco e não da memória do contexto.

### Tentativa de migrar para o Microsoft.Testing.Platform

- Dúvida levantada sobre a sigla MTP (que também é usada para outros assuntos de IA). Aqui significa Microsoft.Testing.Platform, o motor de execução de testes do .NET.
- Foi recomendado migrar. Ao ligar o `global.json`, o `dotnet test` reclamou que o projeto usava o executor VSTest.
- **Causa:** o `.csproj` tinha `xunit` 2.9.3, ou seja, xUnit **v2**. A propriedade `UseMicrosoftTestingPlatformRunner` só funciona no v3. A recomendação tinha assumido o v3 sem conferir o arquivo do projeto.
- **Decisão:** voltar ao VSTest com xUnit v2 e `coverlet.collector`. Migrar para o v3 e o MTP fica como tarefa futura isolada.

### Mover Cartão (+40 testes, total 110)

- **Caixa-branca (23):** os mesmos ramos, em duas situações (mesma coluna e outra coluna), mais coluna de destino vazia, reindexação do destino sem tocar na origem, e as validações (destino inexistente, outro quadro, nome duplicado no destino, referências incoerentes).
- **Caixa-preta (14) e caixa-cinza (3):** cartão na coluna e ordem certas; corpo sem coluna de destino; e movimentos recusados (409) conferidos no banco para provar que nada mudou.
- Regras acrescentadas na API (não estavam na especificação): destino deve ser do mesmo quadro (400) e nome repetido no destino (409). Ambas têm teste.

### Cobertura

- **Primeira medição: 100%, mas suspeito.** O resumo mostrava 90 linhas, 2 ramos e 15 métodos.
- **Causa:** o `coverlet.runsettings` excluía `CompilerGeneratedAttribute`, que cobre o corpo dos métodos `async` e as propriedades automáticas. Os Services, entidades e DTOs ficaram de fora da medição.
- **Correção:** manter só `GeneratedCodeAttribute`. A segunda medição mostrou 429 linhas, 96 ramos e 85 métodos, com cobertura de 99,5% de linhas e 97,9% de ramos.
- **Achado:** o único ponto descoberto era o caminho de erro inesperado do `ExcecaoGlobalHandler`.

### Erro inesperado (+3 testes, total 113)

- A fábrica e a base de testes passaram a aceitar o ambiente (`Development` por padrão). O teste usa `Production`, porque vazamento de detalhes é questão de produção.
- Para provocar um erro que a API não prevê, o teste apaga a tabela `Quadros` do banco de teste e chama o `GET /quadros`.
- Verificado: devolve 500 (sem se disfarçar de 404/409), o corpo não contém nome da exceção, mensagem do banco, nome da tabela, stack trace ou namespaces da aplicação, e a resposta segue o formato padrão de erro.
- Depois dos testes, a cobertura do relatório da bateria completa chegou a 100%.

## Estado ao fim da fase 2

- 113 testes, todos passando.
- Cobertura de linhas e de ramos em 100% no relatório da bateria completa, com a ressalva de que isso mede execução e não qualidade dos asserts.
- Pendências para as próximas fases: particionamento e valor-limite nas entradas, tabela de decisão formal do Mover Cartão, restante dos testes de segurança, snapshot do contrato, concorrência, mutation testing e a primeira sessão exploratória registrada.
- Experimento opcional ainda não registrado: comparar a cobertura de ramos do `MoverAsync` rodando só `Camada=Service`, só `Camada=Http` e tudo.

## Fase 3: técnicas de desenho de casos

As contagens de testes desta fase foram calculadas somando os casos de cada suíte; confirmar com `dotnet test`.

### Bloco 1: particionamento de equivalência (+167, total 280)

- Classes derivadas das regras: para `Nome` (texto simples, acentos, símbolos, emoji, espaços internos, um caractere, espaços nas pontas; vazio, só espaços, tabulação e quebra de linha, nulo, ausente, acima do limite), para `Cor` (1, 2, 3, 4; zero, negativa, acima da faixa, texto, ausente) e para `Descricao` (texto, várias linhas, emoji, bordas, vazia, só espaços, nula, omitida; acima do limite).
- Desenho: um mesmo caso roda nos **6 pares** recurso × operação (quadro, coluna, cartão × criar, editar), com `[MemberData]` e uma base comum (`ParticionamentoBase`). Isso também pega validação esquecida em um dos seis DTOs.
- Distribuição: 87 testes de Nome, 60 de Cor e 20 de Descrição.
- Dois testes de caracterização: nomes que diferem só na caixa (esperado 201) e cor ausente (esperado 400).
- Foi criada a etiqueta `Desenho` para a técnica do caso.

### Bloco 2: análise de valor-limite (+118, total 398)

- Pontos testados: `min-1`, `min`, `min+1`, `max-1`, `max`, `max+1`. Nome: 1, 2, 249, 250, 251, 252. Descrição: 1, 2499, 2500, 2501. Cor: os extremos do tipo numérico (maior e menor `int`, estouro, decimal), já que 0, 1, 4 e 5 estavam no particionamento.
- Três perguntas que a especificação não responde, registradas como testes de caracterização: o limite vale antes ou depois do aparo (hoje, antes); o limite conta unidades UTF-16 (um emoji vale 2); o decimal `1.5` como cor é recusado.
- Limiar da reindexação nos Services de coluna e de cartão: diferenças 1, 2, 3 e 4 entre vizinhos, e primeira posição 1, 2, 3 e 4 no início da lista. A diferença 0 ficou de fora de propósito, porque a API nunca a produz.
- Distribuição: 66 de Nome, 24 de Cor, 12 de Descrição e 16 de reindexação.

### Bloco 3: tabela de decisão do Mover Cartão (+16, total 414)

- Seis condições e quatro resultados (200, 400, 404, 409). Uma tabela colapsada com 7 regras e, além delas, 8 casos de precedência com falhas simultâneas. Detalhes em [estratégia de testes](estrategia-de-testes.md).
- Cada caso confere também o estado final: só o sucesso muda o cartão de coluna, e todo erro traz o formato padrão com mensagem.
- Um teste extra fixa que, com cartão e destino inexistentes, a mensagem fala do cartão.

### Experimentos de falha provocada (propostos, resultados não registrados)

Sugeridos ao fim de cada bloco, para provar que os testes derrubam o bug certo: remover um `[StringLength]` de um só DTO, trocar `?? 0` por `?? 1`, reordenar a checagem de nome no Mover Cartão, remover um `[EnumDataType]`. Registrar aqui o resultado quando forem feitos.

## Estado ao fim da fase 3

- Técnicas aplicadas: particionamento, valor-limite e tabela de decisão.
- Total esperado: 414 testes.
- Decisões de produto que os testes de caracterização deixaram em aberto: sensibilidade a maiúsculas no nome, limite antes ou depois do aparo, contagem UTF-16.
- Cobertura não remedida depois da fase 3.

## Fase 4: segurança

As contagens desta fase foram calculadas somando os casos de cada suíte; confirmar com `dotnet test`.

### Bloco 1: overposting (+13)

- Campos de controle (`id`, `quadroId`, `colunaId`, `posicao`) e campos alheios enviados em criar, editar e mover, além de `quadroId` e `colunaDestinoId` na query string.
- A prova é sempre pela **ordem** (enviar `posicao = 1` colocaria o item em primeiro se fosse obedecido) e pelo recurso que não mudou.
- Registrada a postura permissiva: campos desconhecidos são ignorados em silêncio.
- Foi criada a etiqueta `Ameaca`.

### Bloco 2: entradas malformadas (+367)

- JSON quebrado ou de forma errada, tipos trocados, `Content-Type` fora do padrão, corpo gigante, texto hostil (caractere nulo, RTL, substituto solto), ids inválidos na rota e no corpo, métodos errados e rotas inexistentes.
- Testes que não gravam nada passaram a compartilhar uma fábrica por classe (`IClassFixture`).
- **Achado:** os erros de JSON vazavam nomes de tipos e posições internas. Corrigido com uma resposta de modelo inválido sanitizada, e os testes de vazamento guardam a correção.
- Observação de produto ainda em aberto: um nome feito só de espaço de largura zero parece vazio.

### Bloco 3: injeção e conteúdo hostil (+228)

- SQL injection em nome e descrição, com a contagem das três tabelas conferida no banco depois de cada ataque, e um caso de segunda ordem (nome malicioso já gravado, relido numa checagem de duplicidade).
- HTML e script: o texto é devolvido idêntico, em JSON, sem `<` nem `>` crus no corpo bruto. A mensagem de 409 repete o nome enviado, o que fica registrado como risco para o front.
- Varredura estática confirmou que não há SQL escrito à mão.

### Bloco 4: CORS e cabeçalhos (+43)

- Origem permitida (incluindo respostas de erro), origens negadas (porta, esquema, prefixo, `null`, subdomínio), preflight de todos os métodos e rotas, preflight que não executa a ação, requisições "simples" de origem negada recusadas com 415.
- **Achado:** faltava `X-Content-Type-Options: nosniff`. Corrigido com um middleware que usa `OnStarting`, porque o tratador de exceções limpa a resposta.

### Bloco 5: dependências e varredura (+7, e depois +4)

- Auditoria de dependências sem achados, `Directory.Build.props` para falhar o build com vulnerabilidade alta ou crítica, e varredura estática (`scripts/varredura-seguranca.ps1`) sem ocorrências.
- Testes de arquitetura por reflexão: nenhuma ação de controller recebe entidade, nenhum Service devolve entidade, nenhum DTO de entrada declara campos de controle.
- Documentação (Swagger e OpenAPI) só em desenvolvimento.
- **Achado:** na verificação manual do limite de 64 KB do Kestrel, o corpo grande devolveu **500** em vez de 413. O handler global não reconhecia a exceção do servidor. Correção implementada: devolver o status original com mensagem fixa, coberta por teste do handler (+4 testes). A verificação manual do 413 depois da correção ainda precisa ser registrada.
- Cobertura medida de novo: 100% das linhas (491), 99% dos ramos (107 de 108), 86 de 86 métodos.

### Lições da fase

- **Testes de segurança são mais valiosos quando nascem vermelhos.** Dois dos três achados (vazamento no JSON e `nosniff`) apareceram como testes falhando; o terceiro (413 virando 500) só apareceu na verificação manual, porque o servidor de teste não é o Kestrel.
- **O que o ambiente de teste não exercita precisa de verificação manual registrada** (limite do Kestrel, `Server`, HSTS).
- **Um teste por reflexão fecha a porta antes de alguém usá-la:** o campo perigoso no DTO é barrado pela estrutura, e não só pelo comportamento.

## Estado ao fim da fase 4

- A estimativa histórica de 1076 casos, calculada somando as suítes, diverge da descoberta atual: o Test Explorer lista 1067 testes como aprovados nesta revisão. Use `dotnet test` para verificar a suíte no ambiente local; a quantidade pode mudar com os casos gerados por teorias.
- Segurança coberta em famílias de ameaça documentadas em [seguranca.md](seguranca.md).
- Pendências para a fase 5: snapshot do contrato, sequências de movimentos, concorrência, velocidade da suíte e mutation testing.

## Atualização posterior: conflito 409 sem eco do payload

- As exceções de conflito agora são convertidas pelo handler global para o detalhe fixo `Já existe um recurso com os dados informados.`, independentemente do recurso.
- Um teste de infraestrutura verifica que a mensagem específica do serviço não aparece na resposta; o teste HTTP de conteúdo hostil também verifica o status 409, o JSON e a ausência do payload na resposta.
- A contagem e as medições de cobertura acima devem ser tratadas como snapshots; consulte o Test Explorer e gere um novo relatório para obter os valores atuais.

## Fase 5: piloto de mutation testing com Stryker.NET

- Ferramenta local fixada em `dotnet-stryker` 5.2.0 no manifesto `.config/dotnet-tools.json`; `dotnet tool restore` restaura a versão do projeto.
- Configuração do piloto original em `stryker-config.json`: executava a partir de `Kanban.Api`, usava `Kanban.Api.csproj`, selecionava `CartaoService.cs` e `ColunaService.cs`, sem filtro de testes. A descoberta do VSTest (`dotnet test tests/Kanban.Api.Tests/Kanban.Api.Tests.csproj -c Release --no-build --list-tests`) listou **1.084 casos**; a suíte foi descoberta e usada pelo Stryker, mas não houve uma execução convencional posterior de `dotnet test` nesta etapa.
- Comando usado no PowerShell (raiz do repositório): `Push-Location Kanban.Api; dotnet stryker --config-file ../stryker-config.json --configuration Release --concurrency 4 --output ../StrykerOutput/piloto-suite-completa; $resultado = $LASTEXITCODE; Pop-Location; exit $resultado`.
- Resultado do Stryker 5.2.0: 441 mutantes criados; 237 ignorados pelo filtro de mutação e 17 pelo filtro de blocos já cobertos; 187 testados, 172 mortos, 15 sobreviventes, zero timeout e zero erros. Score oficial **91,98%**. Duração total indicada: 2min51,9s.
- Relatório HTML: `StrykerOutput/piloto-suite-completa/reports/mutation-report.html` (saída ignorada pelo Git). No relatório, os 15 sobreviventes incluem 11 em métodos fora de `MoverAsync`, embora estejam nos dois arquivos selecionados. Nos métodos de movimentação, foram identificadas mutações `OrderBy` → `OrderByDescending` em cada serviço e alterações de mensagem de validação; revisar o detalhe no HTML e avaliar testes que comprovem ordem/regras e contrato de erro.
- Limite de escopo descoberto: limitar `mutate` aos dois caminhos seleciona arquivos completos; tentativas com faixas `{80..154}` e `{78..127}` foram ignoradas pelo Stryker (441 mutantes removidos; sem score). Portanto, 91,98% é o resultado dos **arquivos** com a suíte descoberta, não uma pontuação isolada apenas dos métodos de movimentação.
- Experimentos de escopo não comparáveis: com os mesmos arquivos e filtro de 40 testes, o score foi 51,34% (96 mortos, 15 sobreviventes entre 187 testados); esse valor não representa a suíte completa. Com `**/*.cs`, foram 205 testados, 148 mortos, 57 sobreviventes e 37,19%, mas o escopo era amplo demais. Não usar nenhum dos dois como score atual.
- Aprendizado: iniciar a CLI dentro de `Kanban.Api` é necessário porque a configuração informa um projeto de teste explicitamente; executar a partir da raiz coloca o Stryker em contexto de solução. Após executar, conferir o caminho impresso pelo Stryker e abrir o relatório HTML para ver caminho/linha/substituição; não presumir diretório sem consultar a saída.
- Na execução piloto inicial ainda não havia threshold nem integração com CI; a decisão posterior e o gate configurado estão registrados abaixo. O mutation testing complementa, mas não substitui, a suíte normal e a cobertura.

### Integração ao CI e threshold inicial

- Decisão: configurar 90% como faixa boa (`high`), 80% como mínimo aceitável (`low`) e falha (`break`) abaixo de 80%, para os arquivos selecionados. O piloto com a suíte descoberta marcou 91,98%; há 11,98 pontos até a falha e 1,98 ponto acima da faixa boa. Isso evita que uma queda grande (como 51,34% da execução anterior com só 40 testes) passe como resultado aceitável. É um ponto de partida operacional, a ser revisto com histórico de execuções, não um padrão universal.
- `.github/workflows/tests.yml` restaura o manifesto local de ferramentas, executa a suíte normal, depois roda Stryker 5.2.0 e publica o HTML como artifact `relatorio-stryker-<run_id>-<run_attempt>` mesmo em caso de falha.
- `stryker-config.json` define `thresholds.high=90`, `thresholds.low=80` e `thresholds.break=80`. `high` marca score bom, `low` a faixa aceitável com alerta e `break` faz o Stryker retornar código não-zero abaixo do mínimo; então o GitHub Actions marca o job como falho.
- Para diagnosticar uma falha, abrir o artifact na execução do workflow, revisar `Survived`/`NoCoverage`, corrigir lacunas relevantes nos testes e executar novamente. Não baixar o limite apenas para contornar falha; mudanças legítimas de escopo exigem documentar a nova linha de base.

## Atualização posterior: escopo do Stryker

- `stryker-config.json` agora inclui `Application/QuadroService.cs`, além de `CartaoService.cs` e `ColunaService.cs`. O workflow usa essa mesma configuração, sem uma lista de arquivos duplicada.
- O score de 91,98% acima é do piloto histórico com os dois serviços de cartão e coluna; não representa o escopo ampliado.
- Primeira execução completa com os três serviços: 1.083 testes descobertos; 443 mutantes criados, 222 ignorados, 221 testados, 201 mortos, 20 sobreviventes, zero timeout/erro e score **90,95%**. O gate mínimo de 80% passou. Duração aproximada: 2min45s; relatório em `StrykerOutput/piloto-com-quadro/reports/mutation-report.html` (saída ignorada pelo Git).

## Atualização posterior: concorrência em movimentos

- `CartaoService.MoverAsync` e `ColunaService.MoverAsync` agora executam leitura, validação, cálculo e gravação dentro de uma transação, evitando que movimentos simultâneos calculem a posição a partir do mesmo estado antigo no SQLite.
- `Movimentos/ConcorrenciaMovimentosTests` coordena dois movimentos para a mesma lacuna na mesma coluna; um é aplicado e o outro é recusado porque os vizinhos informados deixaram de ser adjacentes. O banco permanece sem posições duplicadas.
- O teste anterior demonstrava o defeito (dois cartões persistidos em `1001`); ele foi substituído por uma regressão que verifica o comportamento corrigido.

## Atualização posterior: inicialização do container

- Adicionado `tests/container-smoke.sh`, executado no WSL 2 localmente e no GitHub Actions em Ubuntu. O teste faz build sem cache, verifica presença, permissão, shebang, sintaxe e ausência de CRLF no entrypoint dentro da imagem, inicia o serviço e valida o documento OpenAPI.
- O Compose aceita `KANBAN_API_PORT` com padrão `5049`, permitindo que o teste use uma porta isolada sem alterar a porta de desenvolvimento padrão.

## Convenção de commits

Daqui em diante, Conventional Commits. Exemplos usados nesta fase:

- `chore(test): adiciona runsettings do coverlet e ignora saída de cobertura`
- `fix(test): corrige exclusão de código na configuração de cobertura`
- `refactor(test): permite escolher o ambiente na fábrica de testes`
- `test(api): cobre erro inesperado com 500 sem vazar detalhes internos`
