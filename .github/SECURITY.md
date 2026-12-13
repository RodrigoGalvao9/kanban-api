# Política de Segurança

## Versões com suporte

O projeto não publica versões numeradas. Só a branch `main` recebe correções de segurança.

## Como relatar uma vulnerabilidade

**Não abra uma issue pública.** Use o relato privado do GitHub:

1. Abra a aba **Security** deste repositório.
2. Clique em **Report a vulnerability**, ou acesse https://github.com/RodrigoGalvao9/kanban-api/security/advisories/new.

Se você não conseguir usar esse canal, fale com o mantenedor, [@RodrigoGalvao9](https://github.com/RodrigoGalvao9), pelos meios de contato do perfil dele no GitHub, **sem detalhar a falha em público**.

### O que incluir

- O que acontece e por que é um problema de segurança.
- Os passos para reproduzir (rota, corpo da requisição, usuário usado).
- O impacto que você imagina (por exemplo, "o usuário A lê os dados do usuário B").
- A versão (o commit da `main`) e o ambiente.
- Se tiver, uma sugestão de correção.

Não inclua senhas, tokens ou dados pessoais reais.

## O que esperar

O projeto é mantido por uma pessoa, em tempo voluntário, então **não há prazo garantido**. Todo relato será lido, e o mantenedor vai confirmar o recebimento, dizer se considera uma vulnerabilidade e, se for, corrigir e avisar. Peço que você aguarde a correção antes de divulgar publicamente, e a pessoa que reportar será citada na correção, se quiser.

## Escopo

**Dentro do escopo:** o código da API, a autenticação e a autorização, a configuração padrão (Docker Compose, variáveis de ambiente) e as migrations do banco.

**Fora do escopo:**
- Vulnerabilidades em dependências já sinalizadas pelo Dependabot ou pelo NuGet Audit (elas são tratadas por esses canais).
- Ataques de negação de serviço por volume de requisições. A limitação de taxa ainda não existe e está nas [limitações conhecidas](../docs/seguranca.md#limitações-e-lacunas-conhecidas).
- Engenharia social e problemas na infraestrutura de quem hospeda a API.

Os comportamentos já conhecidos e aceitos estão em [docs/seguranca.md](../docs/seguranca.md).
