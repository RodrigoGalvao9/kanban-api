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

### D6. SQLite

- **Escolha:** definida no requisito inicial. Atenção às particularidades: não impõe tamanho de texto e a ordenação diferencia maiúsculas e acentos.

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
- **Motivo:** durante a reindexação, atualizar posições uma a uma poderia gerar conflito momentâneo no SQLite.
- **Risco:** duas requisições simultâneas poderiam gerar posições iguais. Para um projeto de uso individual é aceitável.
- **Revisitar quando:** houver uso concorrente real.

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

## Pontos em aberto

- Testes automatizados (a discutir).
- Não existe `GET` de cartão ou coluna individual, então a descrição só é lida na resposta de criar/editar/mover. O "Abrir quadro" não traz descrição, como na especificação.
- Nomes reais das cores.
- Ordenação do SQLite sensível a maiúsculas e acentos.
- Concorrência em movimentações simultâneas (ver D12).
- Paginação na listagem de quadros, se o volume crescer.
