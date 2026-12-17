# Estratégia de testes

Como os testes do back-end estão organizados, por que foram feitos assim e o que ainda falta.

## Objetivos

- **Validação:** a API respeita as regras da especificação (nomes únicos por escopo, cores de 1 a 4, efeitos de apagar, regras de mover).
- **Segurança:** a API reage bem a entradas hostis e não vaza detalhes internos em erros.
- **Rede de segurança:** poder mudar o código (e depois o front) sabendo que um comportamento antigo quebrado será percebido.
- **Aprendizado:** praticar caixa-preta, branca e cinza, regressão, exploratório, cobertura e as técnicas de desenho de casos de teste.

## Ferramentas

| Ferramenta | Uso |
|---|---|
| xUnit 2.9.x | framework de testes |
| `Microsoft.AspNetCore.Mvc.Testing` | `WebApplicationFactory`, que sobe a API inteira em memória |
| PostgreSQL real (Testcontainers, ou `KANBAN_TEST_POSTGRES`) | banco dos testes (com as migrations reais aplicadas) |
| `coverlet.collector` | coleta de cobertura |
| ReportGenerator | relatório de cobertura em HTML |
| Stryker.NET 5.2.0 | mutation testing dos serviços de quadro, coluna e cartão; ferramenta local fixada em `.config/dotnet-tools.json` |

O projeto de testes fica em `tests/Kanban.Api.Tests`, ao lado do projeto da API, e os dois são ligados por uma solução na raiz.
O teste de fumaça do container fica separado em `tests/container-smoke.sh`: exige Bash, Docker Compose e é executado localmente no WSL 2; também roda no workflow do GitHub Actions em Ubuntu.

## Estrutura

```
tests/Kanban.Api.Tests/
├── Support/
│   ├── PostgresDeTeste.cs      um Postgres para toda a execução; cria um banco novo por pedido
│   ├── KanbanApiFactory.cs     sobe a API com banco isolado e trava de segurança
│   ├── ApiTestBase.cs          base dos testes HTTP (cliente + acesso ao banco)
│   ├── BancoDeTeste.cs         banco para testes de Service, sem HTTP
│   ├── Semente.cs              monta quadros, colunas e cartões em posições exatas
│   ├── ClienteExtensions.cs    atalhos para preparar dados e chamar PATCH
│   └── Respostas.cs            tipos de resposta declarados pelos próprios testes
├── Quadros/        CRUD de Quadro (caixa-preta)
├── Colunas/        CRUD de Coluna, Mover Coluna (preta, branca e cinza) e limiares de reindexação
├── Cartoes/        CRUD de Cartão, Mover Cartão (preta, branca e cinza), limiares e tabela de decisão
├── Cascata/        efeitos de apagar quadro e coluna
├── Particionamento/ classes de equivalência de Nome, Cor e Descricao (+ ParticionamentoBase)
├── ValorLimite/    bordas de tamanho de Nome e Descricao e valores extremos de Cor
├── Seguranca/      overposting, entradas malformadas, injeção, conteúdo hostil, CORS, cabeçalhos,
│                   documentação em produção, login e token, proteção das rotas, isolamento entre
│                   usuários e testes de arquitetura por reflexão
└── Infraestrutura/ erro inesperado (500) e tratamento de erros do servidor (handler global)
```

## Etiquetas (traits)

Todo teste carrega etiquetas que permitem rodar só uma parte da bateria.

| Etiqueta | Valores |
|---|---|
| `Camada` | `Http`, `Service`, `Estrutura`, `Infraestrutura` |
| `Tecnica` | `CaixaPreta`, `CaixaBranca`, `CaixaCinza` |
| `Categoria` | `Seguranca` |
| `Desenho` | `Particionamento`, `ValorLimite`, `TabelaDeDecisao` (técnica de desenho do caso) |
| `Ameaca` | `Overposting`, `EntradaMalformada`, `Injecao`, `ConteudoHostil`, `Cors`, `Cabecalhos`, `ExposicaoDeInformacao` |

Os testes usam `DisplayName` com uma frase legível, para o relatório de falhas dizer em português o que quebrou.

## Como rodar

```bash
# bateria inteira
dotnet test

# por etiqueta
dotnet test --filter "Camada=Service"
dotnet test --filter "Tecnica=CaixaBranca"
dotnet test --filter "Categoria=Seguranca"
dotnet test --filter "Desenho=ValorLimite"
dotnet test --filter "Ameaca=Cors"
```

### Container Docker (WSL 2)

```bash
bash tests/container-smoke.sh
```

Esse teste de integração constrói as imagens do `migrator` e da API sem cache, sobe Postgres, `migrator` e API com uma senha descartável e aguarda por até 90 segundos que a listagem de quadros responda (o OpenAPI não existe em Production). Usa uma porta e um projeto Compose próprios, removendo os recursos temporários ao final. Para escolher uma porta do host manualmente, defina `KANBAN_API_PORT` antes de executar o script.

### Banco dos testes (Docker)

Os testes precisam de um Postgres. Há duas formas:

- **Testcontainers (padrão):** sobe um container `postgres:17` sozinho. Exige que o processo do `dotnet test` alcance o Docker; no Windows com o Docker no WSL, isso não vale para o PowerShell, então rode o `dotnet test` dentro do WSL.
- **Servidor existente:** defina `KANBAN_TEST_POSTGRES` com a connection string de um usuário que possa criar bancos. É o que o CI faz, e serve para rodar do PowerShell com o Postgres no WSL:

```bash
docker run -d --name pg-kanban-test -e POSTGRES_PASSWORD=postgres -p 5433:5432 postgres:17
```

```powershell
$env:KANBAN_TEST_POSTGRES = "Host=localhost;Port=5433;Database=postgres;Username=postgres;Password=postgres"
dotnet test Kanban.slnx
```

Cada fábrica ou `BancoDeTeste` cria um banco `kanban_test_<guid>` dentro desse servidor; eles ficam lá até o servidor ser descartado (`docker rm -f pg-kanban-test`).

### Cobertura (PowerShell, na raiz do repositório)

Instalação única do gerador de relatório:

```powershell
dotnet tool install --global dotnet-reportgenerator-globaltool
```

Cada execução:

```powershell
Remove-Item -Recurse -Force TestResults, coveragereport -ErrorAction SilentlyContinue

dotnet test --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults

reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:"coveragereport" -reporttypes:"Html;TextSummary"
```

O `Remove-Item` é necessário: cada execução cria uma pasta nova em `TestResults/`, e o gerador junta todas as que encontra. Abra `coveragereport/index.html` para navegar.

Antes de olhar o percentual, confira o total que o sustenta (linhas, ramos e métodos "coberturáveis"). Ver a seção de lições.

## Princípios adotados

1. **Isolamento total:** cada fábrica (ou `BancoDeTeste`) recebe um banco novo dentro do Postgres compartilhado, então a ordem de execução não importa.
2. **Banco de verdade:** Postgres real, o mesmo motor de produção, e não o provider `InMemory` do EF, que não aplica índices únicos nem cascade nem permite testar concorrência.
3. **Trava de segurança na fábrica:** se a troca da connection string falhar, o teste aborta em vez de rodar migrations no banco de desenvolvimento (só aceita bancos com o prefixo `kanban_test_`).
4. **A caixa-preta não depende de números internos:** verifica a **ordem** das colunas e cartões, não o valor da `Posicao`. A caixa-branca é quem confere posições exatas.
5. **Contextos separados por etapa:** nos testes de Service, preparar, executar e conferir usam `DbContext` diferentes, para a conferência ler do banco e não da memória do contexto.
6. **Erros também são contrato:** os testes de 4xx conferem o corpo (`ProblemDetails`), porque o front vai ler esses campos.
7. **Um movimento recusado não altera nada:** conferido no banco (atomicidade).
8. **Convenção de commits:** Conventional Commits (`tipo(escopo): descrição`).

## Matriz: técnica × onde foi aplicada

| Técnica ou conceito | Estado | Onde |
|---|---|---|
| Caixa-preta | feito | `Quadros/`, `Colunas/`, `Cartoes/`, `Cascata/`, testes HTTP de Mover |
| Caixa-branca | feito | `MoverColunaServiceTests`, `MoverCartaoServiceTests` (cada ramo do algoritmo) |
| Caixa-cinza | feito | `MoverColunaCinzaTests`, `MoverCartaoCinzaTests`, `ErroInesperadoTests` |
| Testes por camadas | feito | etiqueta `Camada` (HTTP e Service; o Domain quase não tem lógica) |
| Bateria de testes | feito | a suíte inteira, organizada por etiquetas |
| Cobertura | feito | seção "Cobertura" acima; ver resultado abaixo |
| Regressão | em andamento | a suíte inteira roda a cada mudança; bug novo vira teste antes do conserto |
| Exploratório | pendente | sessões registradas (ver modelo abaixo) |
| Particionamento de equivalência | feito | `Particionamento/`: `Nome`, `Cor` e `Descricao`, cada caso nos 6 pares recurso × operação |
| Análise de valor-limite | feito | `ValorLimite/` (tamanhos e valores extremos) e `Mover*LimitesTests` (limiar de reindexação: diferenças 1, 2, 3 e 4) |
| Tabela de decisão | feito | `MoverCartaoDecisaoTests`: 7 regras e 8 casos de precedência |
| Transição de estados | fase 5 | sequências de movimentos com invariantes |
| Segurança | feito | `Seguranca/` e `Infraestrutura/`; panorama completo em [seguranca.md](seguranca.md) |
| Contrato (snapshot do OpenAPI) | fase 5 | pendente |
| Concorrência | feito | `Movimentos/ConcorrenciaMovimentosTests`: movimentos simultâneos para a mesma lacuna não persistem posições duplicadas |
| Mutation testing | integrado ao CI | Stryker nos arquivos `QuadroService.cs`, `ColunaService.cs` e `CartaoService.cs`; gate mínimo de 80% |

## Medições de cobertura registradas

- Fim da fase 2: 100% das linhas e dos ramos no relatório da bateria então existente.
- Fim da fase 4: 100% das linhas (491 de 491), 99% dos ramos (107 de 108) e 86 de 86 métodos.
- Essas medições são históricas, não foram refeitas para a suíte atual e não devem ser tomadas como a cobertura atual. Gere um novo relatório conforme a seção "Cobertura" antes de usar esses percentuais como estado presente.
- O que o 100% **não** diz: apenas que cada linha foi executada, e não que algum teste confere o resultado dela. Quem responde se os testes pegam bugs é o mutation testing.

## Mutation testing (Stryker.NET)

Mutation testing altera temporariamente expressões do código de produção (por exemplo, `>=` para `>`), executa testes e verifica se eles percebem a mudança. Um mutante **morto** foi detectado por pelo menos um teste; um **sobrevivente** não mudou o resultado observado; **NoCoverage** significa que os testes daquela execução não passaram pela linha. Sobrevivente não é automaticamente bug: revise o código e o relatório antes de acrescentar teste ou descartar a mutação como equivalente.

### Como instalar/restaurar e executar (PowerShell, na raiz)

O manifesto local fixa a versão para que todos usem a mesma ferramenta. Na primeira vez, ou depois de clonar:

```powershell
dotnet tool restore
```

Execute o piloto configurado. O diretório atual precisa ser `Kanban.Api`, porque o Stryker deve detectar o projeto da API, não o contexto de solução:

```powershell
Push-Location Kanban.Api
dotnet stryker --config-file ../stryker-config.json --configuration Release --concurrency 4
$resultado = $LASTEXITCODE
Pop-Location
```

Para propagar corretamente o código de saída ao terminal/CI, acrescente `exit $resultado` após `Pop-Location`. O comando usa os dois arquivos definidos em `mutate` e, sem `test-case-filter`, todos os testes descobertos no projeto configurado. Para uma investigação rápida, pode-se passar `--test-case-filter` na linha de comando; nesse caso, registre que o resultado é de uma seleção de testes, não da suíte inteira.

O relatório HTML é gerado em `StrykerOutput/<execução>/reports/mutation-report.html` (o diretório está no `.gitignore`). Abra o arquivo no navegador e selecione cada serviço para ver linhas, substituições e status. Consulte primeiro `Survived` e `NoCoverage`; para sobreviventes de uma regra, crie ou fortaleça um teste que confira o comportamento observável, e execute de novo o piloto.

No GitHub Actions, o workflow `Testes` roda primeiro a suíte normal e depois o Stryker. O HTML fica disponível em **Actions → execução do workflow → Artifacts**, no artifact `relatorio-stryker-<run_id>-<run_attempt>`, inclusive quando o threshold falha (se o Stryker tiver gerado o arquivo).

### Como interpretar o score

- O score oficial do Stryker considera os mutantes que a ferramenta inclui no cálculo; não compare resultados com escopos ou seleções de testes diferentes.
- Mutantes `Ignored` podem ter sido removidos pelo filtro ou por otimização; o relatório/log explica o motivo. `NoCoverage` não foi exercitado e não deve ser contado como “morto”.
- O piloto histórico restringiu **arquivos**, não métodos: o Stryker 5.2.0 aceitou `Application/CartaoService.cs` e `Application/ColunaService.cs`, mas os padrões com faixas `{início..fim}` testados aqui ignoraram todos os mutantes. Assim, o score desse piloto inclui código fora de `MoverAsync` e não inclui `QuadroService`.
- Resultado histórico do piloto de dois serviços: 1.084 testes descobertos; 441 mutantes criados, 254 ignorados, 187 testados, 172 mortos, 15 sobreviventes, zero timeout/erro e score 91,98%. Tempo total aproximado: 2min52s. O relatório guardado localmente fica em `StrykerOutput/piloto-suite-completa/reports/mutation-report.html`.
- Primeira medição com o escopo atual de três serviços: 1.083 testes descobertos; 443 mutantes criados, 222 ignorados e 221 testados; 201 mortos, 20 sobreviventes, zero timeout/erro e score **90,95%**. Duração aproximada: 2min45s. Relatório local: `StrykerOutput/piloto-com-quadro/reports/mutation-report.html`.
- No relatório histórico de dois serviços, dos 15 sobreviventes, 11 estão fora de `MoverAsync`, em outros métodos desses serviços. Nos métodos de movimentação, o relatório aponta duas alterações de `OrderBy` para `OrderByDescending` (ordem usada para determinar vizinhos) e duas mutações em mensagens de validação. Verifique se os testes confirmam a ordem e o contrato de erro; a pontuação total não isola esses métodos.
- O resultado anterior de 51,34% usava os mesmos arquivos e apenas 40 testes selecionados; não é comparável ao piloto com a suíte completa.
- **Gate do CI:** `thresholds.break = 80` é o mínimo aceitável; abaixo disso Stryker retorna código diferente de zero e o workflow falha. `thresholds.high = 90` marca a faixa de score bom e `thresholds.low = 80` a faixa aceitável com alerta. A primeira medição do escopo atual marcou 90,95%, 10,95 pontos acima da falha e 0,95 ponto acima da faixa boa. O piloto histórico de dois serviços marcou 91,98%, mas não representa o escopo atual.
- Os limites são uma política inicial, não uma meta universal. Score de 90% ou mais está na faixa boa; entre 80% e 90% permanece aceitável, mas deve gerar investigação; abaixo de 80% falha o CI. Ao receber alerta/falha, baixe o artifact, inspecione sobreviventes, adicione asserts para comportamentos relevantes e rode o workflow de novo. Não reduza ou ignore o limite apenas para tornar o pipeline verde; se o escopo dos arquivos mudar legitimamente, registre a justificativa e estabeleça uma nova referência com execução completa.

O mutation testing complementa cobertura de linha/ramo; não a substitui. O gate mede os arquivos `QuadroService.cs`, `ColunaService.cs` e `CartaoService.cs`, incluindo código fora de `MoverAsync`; o handler global de exceções permanece fora da medição. O gate também não substitui a etapa normal de testes do workflow.

## Tabela de decisão do Mover Cartão

Colapsada: `-` significa "tanto faz, porque uma condição anterior já decidiu". A tabela assume que o cartão **troca de coluna** (na mesma coluna a checagem de nome não se aplica).

| Condição | R1 | R2 | R3 | R4 | R5 | R6 | R7 |
|---|---|---|---|---|---|---|---|
| Cartão existe? | N | S | S | S | S | S | S |
| Coluna de destino existe? | - | N | S | S | S | S | S |
| Destino é do mesmo quadro? | - | - | N | S | S | S | S |
| Nome livre no destino? | - | - | - | N | S | S | S |
| Anterior é válido? | - | - | - | - | N | S | S |
| Posterior é o vizinho certo? | - | - | - | - | - | N | S |
| **Resultado** | 404 | 404 | 400 | 409 | 400 | 400 | 200 |

**Ordem de validação no `CartaoService.MoverAsync`** (a tabela espelha esta ordem):

1. Cartão existe (404)
2. Coluna de destino existe (404)
3. Destino é do mesmo quadro (400)
4. Se muda de coluna: nome livre no destino (409)
5. Anterior pertence ao destino (400)
6. Posterior é o vizinho do ponto de inserção (400)

Além das 7 regras, 8 casos de **precedência** (P1 a P8) combinam falhas simultâneas para fixar essa ordem. Se alguém reordenar as validações num refatoramento, o status devolvido muda e esses testes acusam. Exemplo: nome repetido (409) vence referência inválida (400).

## Testes de caracterização

Alguns testes registram o comportamento **atual** em pontos que a especificação não define. Eles não afirmam que o comportamento é o ideal, só que ele não muda sem querer. Mudar o comportamento passa a exigir mudar o teste de propósito.

| Comportamento registrado | Teste |
|---|---|
| `"Trabalho"` e `"trabalho"` são nomes diferentes (comparação sensível a maiúsculas) | `NomeParticionamentoTests` |
| O limite de 250 (e de 2500) vale para o texto enviado, **antes** de remover espaços das pontas | `NomeLimitesTests`, `DescricaoLimitesTests` |
| O limite conta unidades UTF-16: um emoji vale 2 | `NomeLimitesTests` |
| Cor ausente no corpo é recusada (o valor padrão 0 não existe no enum) | `CorParticionamentoTests` |
| Precedência entre erros de validação do Mover Cartão | `MoverCartaoDecisaoTests` |

Os três primeiros são **decisões ainda não tomadas** (ver "Pontos em aberto" em `decisoes-de-engenharia.md`).

## Lições aprendidas

### Cobertura de 100% sobre quase nada

A primeira medição mostrou 100% de linhas, mas com apenas 90 linhas, 2 ramos e 15 métodos. O motivo era a configuração: o `coverlet.runsettings` excluía o atributo `CompilerGeneratedAttribute`, que o compilador coloca no corpo de todo método `async` e nas propriedades automáticas. Isso escondeu os Services, as entidades e os DTOs. Depois da correção, o relatório passou a medir 429 linhas, 96 ramos e 85 métodos.

Regra prática: **antes de confiar no percentual, confira o denominador.**

### Uma ordenação que nenhum teste exigia

Na fase 1, remover o `OrderBy(Posicao)` do "Abrir quadro" não quebrava nenhum teste, porque sem movimentações a ordem de criação coincide com a ordem de posição. Só os testes de Mover passaram a exigir esse `OrderBy`.

### O 500 sem teste

O primeiro relatório de cobertura realista mostrou um único ponto descoberto: o caminho de erro inesperado do `ExcecaoGlobalHandler`. Era o caminho que decide se um bug vira 500 honesto ou se disfarça de 404/409, e se o corpo vaza detalhes internos. Ganhou testes de segurança rodando em ambiente `Production`.

### MTP e xUnit v2

Tentamos ligar o Microsoft.Testing.Platform (via `global.json`), mas o projeto usava `xunit` 2.9.3 (v2), e a propriedade `UseMicrosoftTestingPlatformRunner` só vale no xUnit v3. Decisão: manter xUnit v2 com VSTest e `coverlet.collector`. A migração para o v3 e o MTP fica como tarefa isolada futura.

### Cruzar recursos e operações

Rodar cada caso de Nome e Cor nos 6 pares (quadro, coluna, cartão × criar, editar) pega um defeito que testes por recurso deixam passar: esquecer uma validação em **um** dos seis DTOs. Os casos são gerados por `[MemberData]`, então cada combinação aparece como um teste próprio no relatório.

### Bug que só a borda enxerga

Trocar o limite inferior do início da lista (`?? 0` por `?? 1`) não quebra o teste com a primeira coluna em 1000, porque `1 + 999/2` dá o mesmo 500. Só as posições 2, 3 e 4 expõem o erro. É o motivo de testar a fronteira, e não só um representante da classe.

### Precedência é contrato

Testes de falha única não detectam reordenação das validações. Só os casos com duas falhas simultâneas percebem que um 409 virou 400.

## Modelo de sessão exploratória

Sessões de 30 a 45 minutos, com um objetivo e registro do que foi encontrado. Copie o bloco abaixo para cada sessão.

```
### Sessão: <título>
- Data:
- Duração:
- Objetivo (carta): "Explorar <área> usando <abordagem> para descobrir <risco>"
- Como foi feito (Swagger, curl...):
- O que encontrei:
  - ...
- Bugs ou dúvidas:
  - ...
- Testes automatizados que nasceram disso:
  - ...
```

Sugestão para a primeira sessão: "Explorar o Mover Cartão pelo Swagger, tentando combinações estranhas de referências, para descobrir caminhos que os testes não imaginaram."

## Próximas fases

1. Fundação: feita.
2. Regras e Mover: feita.
3. Técnicas (particionamento, valor-limite, tabela de decisão): feita.
4. Segurança: feita (ver [seguranca.md](seguranca.md)).
5. Extras: mutation testing piloto feito; snapshot do contrato, sequências de movimentos, concorrência e velocidade da suíte permanecem como itens da fase, conforme o diário.
