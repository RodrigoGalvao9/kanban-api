# Como contribuir

Obrigado pelo interesse! Este guia explica como preparar o ambiente e o que esperamos de uma contribuição. Ao participar, você concorda em seguir o [Código de Conduta](CODE_OF_CONDUCT.md).

- **Achou uma vulnerabilidade?** Não abra uma issue pública. Siga a [Política de Segurança](SECURITY.md).
- **Encontrou uma barreira de acessibilidade?** Veja [ACCESSIBILITY.md](ACCESSIBILITY.md).
- **Mudança grande?** Abra uma issue antes, para alinharmos a ideia e evitar trabalho perdido.

## Preparando o ambiente

Pré-requisitos: [.NET SDK 10](https://dotnet.microsoft.com/download) e Docker.

```bash
git clone --recurse-submodules https://github.com/RodrigoGalvao9/kanban-api.git
```

O passo a passo para rodar a API (banco, migrations e `dotnet run`) está no [README](../README.md). O esquema do banco **não mora neste repositório**: ele vem do submódulo `database`, que aponta para o [kanban-database](https://github.com/RodrigoGalvao9/kanban-database).

## Fluxo de trabalho

1. Crie uma branch a partir da `main`, com um prefixo e um nome curto: `feat/`, `fix/`, `chore/`, `refactor/` ou `docs/` (por exemplo, `feat/autorizacao-colunas`). O prefixo define o rótulo automático do PR.
2. Faça commits no padrão [Conventional Commits](https://www.conventionalcommits.org/pt-br/): `tipo(escopo): descrição em português`. Exemplos: `feat(api): quadros filtrados por dono`, `fix(deps): fixa Microsoft.Bcl.Cryptography`.
3. Abra o PR para a `main` e preencha o modelo. Os rótulos são aplicados sozinhos, a partir dos arquivos alterados e do nome da branch.
4. O CI roda os testes, o teste de mutação e o teste de fumaça do Compose. O PR só entra com tudo verde.

## Testes

```bash
dotnet test Kanban.slnx
```

Os testes precisam de um PostgreSQL: o Testcontainers sobe um sozinho se o seu processo alcança o Docker, ou você aponta um servidor com `KANBAN_TEST_POSTGRES`. Os detalhes (inclusive Windows com Docker no WSL) estão em [docs/estrategia-de-testes.md](../docs/estrategia-de-testes.md#banco-dos-testes-docker).

O CI também roda teste de mutação com nota mínima de 80%: código novo precisa nascer com testes que realmente o exercitem.

## Mudanças que pedem cuidado extra

- **Rota nova:** toda rota exige login por padrão. Só `registrar` e `entrar` são anônimas, e um teste impede novas exceções. Não use `[AllowAnonymous]` sem discutir antes.
- **Dados de usuários:** toda consulta deve filtrar pelo dono. O recurso de outro usuário responde **404**, nunca 403, para não revelar que ele existe. Cubra com um teste de dois usuários.
- **Contrato da API:** se uma rota ou um formato mudar, o teste de snapshot do OpenAPI falha de propósito. Regenere com `ATUALIZAR_SNAPSHOT=1`, rodando só os testes de contrato, e **revise o diff** do snapshot no PR.
- **Esquema do banco:** a migration vai num PR no `kanban-database`, que é mesclado primeiro. Depois, aqui, aponte o submódulo para o commit novo: `git -C database fetch && git -C database checkout <sha>`. **Não rode `git submodule update` depois disso**, porque ele volta o submódulo para o commit registrado e desfaz o seu checkout.
- **Dependências:** o build falha com vulnerabilidade alta ou crítica (NuGet Audit). O Dependabot abre PRs de atualização; veja a decisão D41.
- **Segredos:** nunca versione senhas, chaves ou tokens. O `.env` é ignorado pelo Git; use o `.env.example` como modelo.

## Estilo e documentação

- Siga o vocabulário do domínio, em português (`Quadro`, `Coluna`, `Cartao`). As regras de arquitetura estão nos testes e quebram o build se violadas.
- Mantenha a documentação em português. Uma decisão de engenharia nova entra em [docs/decisoes-de-engenharia.md](../docs/decisoes-de-engenharia.md), com o próximo número (D42, D43...). Mudanças de segurança atualizam [docs/seguranca.md](../docs/seguranca.md).

## Licença

Ao contribuir, você concorda que sua contribuição seja licenciada sob a [GPL-3.0](../LICENSE), a mesma licença do projeto.
