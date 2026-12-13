# Acessibilidade

Este repositório é a **API** do Kanban. A interface que as pessoas usam vive em outro repositório, o [kanban-web](https://github.com/RodrigoGalvao9/kanban-web), que terá a sua própria página de acessibilidade. Aqui, a acessibilidade diz respeito a três coisas: a documentação, as mensagens que a API devolve e o jeito de contribuir.

## Prioridades

- **Documentação legível por qualquer pessoa e por leitores de tela:** títulos em ordem hierárquica, links com texto descritivo (nunca "clique aqui"), nada que dependa só de cor, e texto alternativo em qualquer imagem.
- **Mensagens de erro claras:** todo erro da API tem o mesmo formato, com um título e um detalhe em português, e o detalhe diz o que fazer, não só o que deu errado.
- **Contribuir sem barreiras:** os modelos de issue e de PR são formulários e listas nativos do GitHub, sem recursos visuais extras.

## Ambientes

A documentação é pensada para ser lida no GitHub e em editores de texto. A API é consumida por clientes HTTP; não há interface visual neste repositório.

## Barreiras conhecidas

- **Swagger UI (só em desenvolvimento):** é um componente de terceiros, e a acessibilidade dele é a do projeto Swagger UI. Alternativa: consultar o documento OpenAPI em `/openapi/v1.json`, ou a tabela de rotas do [README](../README.md).
- **Ainda não houve uma avaliação formal de acessibilidade** deste repositório. Este documento não afirma conformidade com nenhum padrão; ele descreve o que fazemos e o que foi relatado.

## Como relatar uma barreira

Abra uma issue com o formulário **Barreira de acessibilidade** (rótulo `accessibility`). Descreva a **experiência afetada** (o que você tentou fazer e o que o impediu), a tecnologia assistiva ou o ambiente que usa, e, se tiver, uma alternativa ou sugestão. Você não precisa saber a causa técnica.

Se preferir não falar em público, use os meios de contato do perfil do mantenedor, [@RodrigoGalvao9](https://github.com/RodrigoGalvao9).

**O que esperar:** o projeto é mantido por uma pessoa, em tempo voluntário, sem prazo garantido. Todo relato será lido, e o mantenedor responderá dizendo se vai corrigir, qual alternativa existe, ou por que não é possível.

## Para quem contribui

Mudanças na documentação ou nas mensagens da API não devem criar barreiras novas: mantenha a hierarquia de títulos, use links descritivos, descreva as imagens e escreva mensagens de erro que orientem a ação.

## Responsável e manutenção

Responsável: [@RodrigoGalvao9](https://github.com/RodrigoGalvao9). Esta página é revisada quando a documentação ou o formato das mensagens da API mudarem de forma relevante, e quando a interface (kanban-web) ganhar a sua própria avaliação.
