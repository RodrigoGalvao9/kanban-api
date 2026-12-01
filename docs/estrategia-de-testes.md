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
| SQLite em memória | banco dos testes (com as migrations reais aplicadas) |
| `coverlet.collector` | coleta de cobertura |
| ReportGenerator | relatório de cobertura em HTML |

O projeto de testes fica em `tests/Kanban.Api.Tests`, ao lado do projeto da API, e os dois são ligados por uma solução na raiz.

## Estrutura

```
tests/Kanban.Api.Tests/
├── Support/
│   ├── KanbanApiFactory.cs     sobe a API com banco em memória isolado e trava de segurança
│   ├── ApiTestBase.cs          base dos testes HTTP (cliente + acesso ao banco)
│   ├── BancoEmMemoria.cs       banco para testes de Service, sem HTTP
│   ├── Semente.cs              monta quadros, colunas e cartões em posições exatas
│   ├── ClienteExtensions.cs    atalhos para preparar dados e chamar PATCH
│   └── Respostas.cs            tipos de resposta declarados pelos próprios testes
├── Quadros/        CRUD de Quadro (caixa-preta)
├── Colunas/        CRUD de Coluna e Mover Coluna (preta, branca e cinza)
├── Cartoes/        CRUD de Cartão e Mover Cartão (preta, branca e cinza)
├── Cascata/        efeitos de apagar quadro e coluna
└── Infraestrutura/ comportamento em erro inesperado (500)
```

## Etiquetas (traits)

Todo teste carrega etiquetas que permitem rodar só uma parte da bateria.

| Etiqueta | Valores |
|---|---|
| `Camada` | `Http`, `Service` |
| `Tecnica` | `CaixaPreta`, `CaixaBranca`, `CaixaCinza` |
| `Categoria` | `Seguranca` |

Os testes usam `DisplayName` com uma frase legível, para o relatório de falhas dizer em português o que quebrou.

## Como rodar

```bash
# bateria inteira
dotnet test

# por etiqueta
dotnet test --filter "Camada=Service"
dotnet test --filter "Tecnica=CaixaBranca"
dotnet test --filter "Categoria=Seguranca"
```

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

1. **Isolamento total:** cada teste cria a própria fábrica e o próprio banco, então a ordem de execução não importa.
2. **Banco de verdade em memória:** SQLite real, e não o provider `InMemory` do EF, que não aplica índices únicos nem cascade.
3. **Trava de segurança na fábrica:** se a troca da connection string falhar, o teste aborta em vez de rodar migrations no `kanban.db` de desenvolvimento.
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
| Particionamento de equivalência | fase 3 | entradas de `Nome`, `Cor`, `Descricao` |
| Análise de valor-limite | fase 3 (parcial) | já existe nos limiares de reindexação (diferença de 1, 2 e 3); falta nos tamanhos de texto |
| Tabela de decisão | fase 3 | Mover Cartão (hoje os casos de erro estão como testes avulsos) |
| Transição de estados | fase 5 | sequências de movimentos com invariantes |
| Segurança | fase 4 (começou) | erro inesperado sem vazamento; falta overposting, injeção, entradas malformadas, CORS |
| Contrato (snapshot do OpenAPI) | fase 5 | pendente |
| Concorrência | fase 5 | pendente |
| Mutation testing | fase 5 | pendente |

## Resultado da cobertura (fim da fase 2)

- Linhas: 100% (relatório da bateria completa, com 113 testes).
- Ramos: sem ramos descobertos no relatório da bateria completa.
- O que o 100% **não** diz: apenas que cada linha foi executada, e não que algum teste confere o resultado dela. Quem responde se os testes pegam bugs é o mutation testing.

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

3. Técnicas: particionamento, valor-limite e tabela de decisão como `[Theory]`.
4. Segurança: overposting, injeção, entradas malformadas, CORS, dependências.
5. Extras: snapshot do contrato, concorrência, mutation testing e sequências de movimentos.
