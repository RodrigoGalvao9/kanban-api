## O que muda e por quê

<!-- Descreva a mudança e o motivo. Se resolve uma issue: "Fecha #123". -->

## Como testar

<!-- Passos para ver funcionando. Ex.: `dotnet test Kanban.slnx`, ou as chamadas feitas. -->

## Checklist

- [ ] `dotnet test Kanban.slnx` passa (com um PostgreSQL de teste)
- [ ] Código novo tem testes
- [ ] O commit/título segue o padrão `tipo(escopo): descrição`
- [ ] Nenhum segredo, senha ou token foi versionado

**Se mexe em rotas, dados ou segurança:**

- [ ] Rota nova exige login, ou a exceção foi discutida
- [ ] Consultas de dados filtram pelo dono; o recurso de outro usuário dá 404 (testado com dois usuários)
- [ ] O snapshot do OpenAPI foi regenerado e o diff foi revisado (`ATUALIZAR_SNAPSHOT=1`)

**Se mexe no banco ou em dependências:**

- [ ] A migration foi mesclada antes no `kanban-database` e o submódulo `database` aponta para ela
- [ ] A documentação foi atualizada (decisão nova em `docs/decisoes-de-engenharia.md`, `docs/seguranca.md` se for segurança)

## Notas para quem revisa

<!-- Algo que mereça atenção: trade-offs, partes que você quer que sejam vistas com mais cuidado. -->
