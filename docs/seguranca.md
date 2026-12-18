# Segurança

Resumo das ameaças consideradas, de como cada uma é coberta por teste e das limitações conhecidas. Complementa a [estratégia de testes](estrategia-de-testes.md) e as [decisões de engenharia](decisoes-de-engenharia.md).

## Escopo e premissas

- **A API exige login (JWT) em todas as rotas, exceto registrar e entrar, e cada usuário só alcança os próprios dados** (D39 e D40). Ainda assim, ela não está pronta para a internet: faltam itens do checklist no fim, como o CORS por configuração, os cabeçalhos de segurança e a configuração do proxy.
- A API guarda texto livre (nome e descrição) e quem o exibe é o front. A defesa contra XSS depende do front.
- O banco é PostgreSQL, acessado só pelo EF Core. Em produção, a senha vem do ambiente (`.env`, fora do Git); a senha `dev` do `appsettings.Development.json` é só de um container local descartável.

## Ameaças, testes e defesas

| Ameaça | Defesa | Como é verificada (etiqueta `Ameaca`) |
|---|---|---|
| Overposting (campos extras no JSON: `Id`, `Posicao`, `ColunaId`, `QuadroId`) | DTOs próprios, sem esses campos; entidades nunca expostas nem recebidas | `Overposting`: testes HTTP em criar, editar e mover; testes de estrutura por reflexão (controllers, services e DTOs de entrada) |
| Entradas malformadas (JSON quebrado, tipos trocados, `Content-Type` errado, ids absurdos, métodos errados) | Validação por Data Annotations, restrição `:int` nas rotas, só JSON aceito | `EntradaMalformada`: respostas 400, 404, 405 ou 415, nunca 500 |
| Vazamento de detalhes em erros de JSON | Resposta de modelo inválido sanitizada | `EntradaMalformada`: o corpo não contém tipos internos, posições do leitor nem nomes de exceção |
| SQL injection | EF Core parametriza; nenhum SQL escrito à mão | `Injecao`: payloads em nome e descrição, contagem das tabelas antes e depois, segunda ordem; varredura estática |
| XSS armazenado | A API grava o texto como veio; quem exibe escapa | `ConteudoHostil`: o texto volta idêntico, em resposta JSON, sem `<` nem `>` crus no corpo bruto |
| Eco de entrada em conflito 409 | O handler substitui mensagens específicas de conflito por um detalhe genérico | `HtmlHostilTests` e `ExcecaoGlobalHandlerTests`: duplicidade com payload hostil retorna JSON sem ecoar o payload |
| CORS permissivo | Uma origem permitida, sem curinga e sem credenciais | `Cors`: origem permitida e negadas, preflight de todos os métodos, respostas de erro, requisições "simples" recusadas com 415 |
| MIME sniffing | `X-Content-Type-Options: nosniff` em toda resposta | `Cabecalhos`: sucesso, erros e 500 |
| Exposição do mapa da API | Swagger e OpenAPI só em `Development` | `ExposicaoDeInformacao`: 404 em produção |
| Detalhes internos em erro 500 | Handler global devolve `ProblemDetails` genérico | `ExposicaoDeInformacao`: corpo sem exceção, tabela, stack trace nem namespaces |
| Rota usada sem login | Política padrão exige usuário autenticado; só registrar e entrar são anônimas | `ProtecaoDasRotasTests` (lê todas as rotas do OpenAPI) e `AnonimatoDasRotasTests` (reflexão) |
| Token forjado, adulterado, expirado ou de outro algoritmo | HS256 fixo, e assinatura, emissor, destinatário e validade conferidos; qualquer recusa dá a mesma resposta 401, sem o motivo | `ValidacaoDeTokenTests` (15 ataques, com um caso de controle) |
| Acesso a dados de outro usuário trocando o id na rota | Toda consulta filtra pelo dono; o recurso alheio responde 404, idêntico ao de um id inexistente | `IsolamentoDeQuadros/Colunas/CartoesTests` e `IsolamentoGenericoDasRotasTests`, que percorre todas as rotas com id |
| Adivinhar senhas no login ou criar contas em massa | Limite por IP (geral, login e cadastro), com 429 e `Retry-After`; o /64 conta como um cliente no IPv6 (D42) | `LimiteDeTaxaTests` (limites apertados, IPs diferentes, IPv6) |
| Erro do cliente virando 500 (ex.: corpo grande demais) | Handler devolve o status original do servidor, com mensagem fixa | `ExposicaoDeInformacao`: teste do handler; verificação manual com `curl` (413) |
| Dependência vulnerável | `NuGetAuditMode=all` e build falhando com severidade alta ou crítica; o Dependabot propõe as atualizações (D41) | `dotnet list package --vulnerable --include-transitive`; experimento com versão vulnerável conhecida |
| Corpo de requisição enorme | Limite de 64 KB no Kestrel | Só verificação manual (o servidor de teste não é o Kestrel) |

## Achados e correções

1. **Erros de JSON vazavam detalhes internos.** O leitor de JSON do ASP.NET incluía nomes de tipos e posições na mensagem de erro. Corrigido com uma resposta de modelo inválido que troca essas mensagens por um texto genérico. Os testes de vazamento guardam a correção.
2. **Faltava `X-Content-Type-Options: nosniff`.** O teste nasceu vermelho. A correção usa `OnStarting`, porque o tratador de exceções limpa a resposta e um cabeçalho colocado direto se perderia nos erros.
3. **Corpo grande demais devolvia 500 em vez de 413.** Descoberto na verificação manual do limite de tamanho. O handler global não reconhecia a exceção do servidor. Corrigido para devolver o status original, com mensagem fixa, e coberto por teste do handler.

## Comportamentos conhecidos (aceitos por ora)

- Campos desconhecidos no corpo são **ignorados em silêncio**, e não recusados.
- Nome e descrição **não são sanitizados**. `<script>` é gravado e devolvido como veio.
- Conflitos 409 usam o detalhe fixo `Já existe um recurso com os dados informados.`; o nome ou payload enviado não é repetido no `detail`.
- Os erros do handler global saem como `application/json`, e os de validação do MVC como `application/problem+json`. É só uma inconsistência de formato.

## Para o front-end

- Nunca usar `[innerHTML]` com nome, descrição ou o `detail` dos erros.
- Nunca usar `bypassSecurityTrust*` com esses campos.
- Exibir sempre por interpolação (`{{ }}`), que escapa sozinha.
| Caractere nulo (U+0000) em nome ou descrição | Recusado na entrada com 400 (`[SemCaractereNulo]`); o Postgres não o aceita | `CaractereNuloTests` |

## Limitações e lacunas conhecidas

- Há cadastro e login com JWT (D40), todas as rotas de dados exigem token e os dados são filtrados pelo dono (D39), e há limitação de taxa por IP (D42), mas ainda falta a auditoria de acessos. O limite é por IP: atrás de um proxy ele só vale depois que a API confiar nos cabeçalhos de encaminhamento dele (próximo passo), e um ataque distribuído por muitos IPs não é contido.
- O limite de corpo do Kestrel, o cabeçalho `Server: Kestrel` e o HSTS não são exercitados pelos testes (o servidor de teste não é o Kestrel e não usa HTTPS).
- A origem do CORS está escrita no código. Para outro ambiente, deve vir da configuração.
- Criar e mover coluna ou cartão travam a linha do quadro (D37); `ConcorrenciaMovimentosTests` verifica que movimentações na mesma lacuna e criações simultâneas não persistem posições duplicadas. Excluir durante um movimento do mesmo item não é coberto.

## Checklist antes de publicar a API

1. Autenticação e autorização: **feitas** (D39 e D40). Falta reavaliar o CORS (credenciais, origens por ambiente).
2. Ler a lista de origens do CORS da configuração.
3. Ligar HSTS e manter o redirecionamento para HTTPS.
4. Esconder o cabeçalho `Server` (`AddServerHeader = false` no Kestrel).
5. Limitação de taxa: **feita**, por IP (D42). Atrás de um proxy, só é correta com `UseForwardedHeaders` configurado (próximo passo).
6. Revisar o log para não registrar corpos de requisição.
7. Rodar `dotnet list package --vulnerable --include-transitive` e a varredura `scripts/varredura-seguranca.ps1`.

## Como verificar

```powershell
dotnet test --filter "Categoria=Seguranca"
dotnet list Kanban.slnx package --vulnerable --include-transitive
powershell -ExecutionPolicy Bypass -File scripts/varredura-seguranca.ps1
```
