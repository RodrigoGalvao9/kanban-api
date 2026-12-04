# Diário de bordo

Registro, em ordem, de como o back-end foi construído e do que foi entendido em cada passo.
Contexto: primeira experiência com ASP.NET Core e com a arquitetura em camadas deste projeto. A construção foi feita em passos pequenos, testando cada um no Swagger antes de seguir.

## Ponto de partida

- Entrada: diagrama C4 (contexto, contêineres e componentes), tabela de rotas e a especificação de cada operação (entradas, saídas, regras e efeitos).
- Stack: Angular (front, repositório separado) e ASP.NET Core Web API com SQLite (back).
- Decisão inicial: um repositório para o back e outro para o front; dentro do back, **um único projeto** com as camadas do C4 como **pastas**.

## Passo 1: ambiente e projeto vazio

- Criado o projeto `Kanban.Api` com `dotnet new webapi --use-controllers`.
- **Problema:** `/swagger` retornava 404.
- **Causa:** o SDK instalado era o .NET 10. Desde o .NET 9 o template não inclui mais a interface do Swagger, só gera o documento OpenAPI (em `/openapi/v1.json`).
- **Solução:** pacote `Swashbuckle.AspNetCore.SwaggerUI` e uma linha no `Program.cs` apontando para `/openapi/v1.json`.
- **Aprendizado:** a versão do SDK define o que o template gera e quais versões de pacote combinam. Os pacotes do EF Core precisam seguir a mesma versão principal do SDK (10.x), e não a 8.x sugerida no início.

## Passo 2: entidades (`Domain/`)

- Criados `Cor` (enum 1 a 4), `Quadro`, `Coluna` e `Cartao`.
- Cada relação tem dois lados: a chave estrangeira (`QuadroId`), que vai para o banco, e a propriedade de navegação (`Quadro`), que facilita o acesso pelo código. O EF entende que andam juntas pelo nome.
- `= null!` em propriedades de navegação diz ao compilador que o EF vai preencher o valor.
- `string?` marca uma propriedade como opcional (usado em `Descricao`).

## Passo 3: banco de dados (`Infrastructure/`)

- Pacotes `Microsoft.EntityFrameworkCore.Sqlite` e `.Design` na versão 10, e a ferramenta `dotnet-ef`.
- `KanbanDbContext` com um `DbSet` por entidade e a configuração no `OnModelCreating`:
  - `HasMaxLength(250).IsRequired()` para os nomes.
  - Índices únicos compostos: `(QuadroId, Nome)` em Coluna e `(ColunaId, Nome)` em Cartão. É assim que "único dentro do quadro/coluna" vira regra do banco.
  - `OnDelete(Cascade)` para os efeitos de apagar quadro e coluna.
- Connection string em `appsettings.json`, `AddDbContext` no `Program.cs`.
- Migration `Inicial` e `dotnet ef database update`. O arquivo `kanban.db` entra no `.gitignore`; a pasta `Migrations/` é commitada.
- Conexão ao banco pelo DBeaver, abrindo o arquivo `.db` diretamente. Lembrar do F5 para atualizar a tela.

## Passo 4: Criar Quadro

- Primeira operação completa, seguindo o fluxo do C4: Controller, Service, DbContext.
- DTO de entrada com Data Annotations (`[Required]`, `[StringLength]`, `[EnumDataType]`): o ASP.NET devolve 400 sozinho para entrada inválida.
- `ConflitoException` lançada pelo Service quando o nome já existe.
- `Trim()` no nome, para que `" Trabalho "` e `"Trabalho"` sejam o mesmo nome.
- Injeção de dependência: o Service pede o `KanbanDbContext` no construtor e registra-se com `AddScoped`.

## Passo 5: Listar Quadros

- `AsNoTracking()` em consultas só de leitura.
- `Select` para um DTO faz o EF pedir só as colunas necessárias.
- `ToListAsync()` é o ponto em que a consulta realmente executa.
- Observação: a ordenação de texto no SQLite diferencia maiúsculas de minúsculas e acentos. Não foi tratado por ora.

## Passo 6: Abrir Quadro

- Resposta aninhada (quadro, colunas, cartões) montada com `Select` aninhado e `OrderBy` por `Posicao` em cada nível, em vez de `Include/ThenInclude`.
- `NaoEncontradoException` quando o quadro não existe.
- O cartão no "Abrir" traz só `Id`, `Nome` e `Cor`, como na especificação.

## Passo 7: tratamento global de exceções

- Dúvida levantada: vale criar exceções próprias? Decidido que sim (ver decisões).
- Os `try/catch` repetidos nos controllers foram trocados por um único `IExceptionHandler` (`ExcecaoGlobalHandler`), que traduz exceção em código HTTP e responde em `ProblemDetails`.
- Quando o handler devolve `false`, o erro segue o fluxo padrão (500). Assim, um bug real não se disfarça de 404 ou 409.
- **Problema:** depois de simplificar o controller, o build falhou com muitos erros de "tipo não encontrado".
- **Causa:** o trecho do controller estava sem os `using` e o `namespace`.
- **Aprendizado:** erro `CS0246` em cascata quase sempre é `using` faltando.

## Passo 8: Editar Quadro

- DTO de edição separado do de criação (mesmo conteúdo hoje, mas evoluem por motivos diferentes).
- Entidade carregada **sem** `AsNoTracking`, para o EF detectar as mudanças e gerar o `UPDATE`.
- Checagem de duplicidade excluindo o próprio registro (`q.Id != quadroId`), para poder editar só a cor.

## Passo 9: Apagar Quadro

- O `Cascade` do DbContext faz o banco apagar colunas e cartões em cadeia; o código só remove o quadro.
- Resposta 204 (sem corpo). Fechado o CRUD de Quadro e feito o primeiro commit de marco.

## Passo 10: Criar Coluna

- Primeiro uso de `Posicao`: a nova coluna vai para o fim, com `MaxAsync(c => (long?)c.Posicao)`. O cast para `long?` evita erro quando ainda não existe nenhuma coluna.
- Posições espaçadas de 1000 em 1000, para permitir inserir no meio sem reescrever tudo.
- Controller com `[Route("api/v1")]` e o caminho completo em cada método, porque as rotas de coluna têm dois formatos (`/quadros/{id}/colunas` e `/colunas/{id}`).
- 201 com `StatusCode(...)`, já que ainda não há rota `GET` de coluna individual para o `Location`.

## Passos 11 e 12: Editar e Apagar Coluna

- Mesma estrutura do Quadro. A duplicidade de nome é checada só dentro do mesmo quadro, usando o `QuadroId` da própria coluna encontrada.
- A edição não altera `Posicao`: isso é responsabilidade do Mover.
- Testado o cascade Quadro para Colunas pelo DBeaver.

## Passo 13: Mover Coluna

- Algoritmo:
  1. Carrega as **outras** colunas do quadro, ordenadas.
  2. Acha o ponto de inserção a partir da coluna anterior.
  3. Valida que a posterior informada é mesmo a vizinha desse ponto.
  4. Calcula a posição: fim = anterior + 1000; meio/início = média entre os limites.
  5. Se a diferença entre os limites for menor que 2, reindexa o quadro inteiro (1000, 2000, ...).
- Nova `RequisicaoInvalidaException` (400) para referências incoerentes, registrada no handler global.
- O índice de `Posicao` não é único no banco, para a reindexação não sofrer conflito temporário no SQLite.
- Teste da reindexação: forçar duas posições coladas (`UPDATE ... SET Posicao = 1001`) pelo DBeaver e mover outra coluna para o meio.

## Passo 14: Criar Cartão

- `Posicoes.Passo` extraído para uma classe compartilhada, já que Coluna e Cartão usam o mesmo valor.
- `CartaoCompletoDto` (com `ColunaId` e `Posicao`) separado do `CartaoDto` do "Abrir quadro".

## Ajuste: Descrição opcional

- Decisão do projeto: criar um cartão só com nome e cor deve bastar; a descrição é preenchida depois, se quiser.
- `Descricao` opcional no Criar e no Editar, limite de 2500 caracteres no DTO (`[StringLength(2500)]`) e também no DbContext (`HasMaxLength(2500)`), com a migration `LimiteDescricaoCartao`.
- Descrição vazia ou só com espaços é gravada como `null`.
- Esclarecido: `new { ... }` só é necessário em `HasIndex` quando há mais de uma propriedade; para uma propriedade só, `x => x.Descricao` basta.
- O SQLite não impõe o limite de tamanho; quem protege de verdade é o DTO.

## Passo 15: Editar Cartão

- No `PUT`, o que é enviado substitui o estado: sem descrição no corpo, a descrição existente é apagada. O front deve enviar o cartão inteiro.

## Passo 16: Apagar Cartão

- Sem efeitos colaterais. Testados os cascades Coluna para Cartões e Quadro para Colunas para Cartões pelo DBeaver.

## Passo 17: Mover Cartão

- Mesma lógica do Mover Coluna, mas as "outras" são os cartões da **coluna de destino**, que pode ser outra coluna.
- Regras adicionadas (não estavam na especificação):
  - Destino deve ser do mesmo quadro (400 caso contrário).
  - Nome repetido na coluna de destino retorna 409.
- `ColunaId` só é alterado no fim, depois de todas as validações. Tudo em um único `SaveChangesAsync`, que roda em transação.

## Passo 18: CORS

- Política `front` liberando `http://localhost:4200`, aplicada com `app.UseCors("front")` antes do `MapControllers`.
- Verificado com `curl.exe` simulando o cabeçalho `Origin`, inclusive nas respostas de erro (o navegador esconde o corpo do erro se o cabeçalho faltar).

## Estado ao fim da implementação inicial (registro histórico)

- As 13 operações da especificação estão implementadas e testadas manualmente.
- Naquele momento, ainda não havia testes automatizados.
- Próximos passos: discutir a estratégia de testes e depois iniciar o front-end Angular em repositório separado.

## Atualização posterior

- A suíte automatizada foi criada em `tests/Kanban.Api.Tests`; consulte o [diário de testes](diario-de-testes.md) e a [estratégia de testes](estrategia-de-testes.md) para o estado e os comandos atuais.
- O tratamento de conflito foi padronizado: respostas 409 não expõem a mensagem específica do serviço nem repetem o conteúdo enviado pelo cliente.
