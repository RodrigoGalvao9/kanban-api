#pragma warning disable xUnit1026

using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Cartoes;

// TABELA DE DECISÃO DO MOVER CARTÃO (colapsada; "-" = tanto faz)
//
// Condição                         | R1 | R2 | R3 | R4 | R5 | R6 | R7
// Cartão existe?                   | N  | S  | S  | S  | S  | S  | S
// Coluna de destino existe?        | -  | N  | S  | S  | S  | S  | S
// Destino é do mesmo quadro?       | -  | -  | N  | S  | S  | S  | S
// Nome livre no destino?           | -  | -  | -  | N  | S  | S  | S
// Anterior é válido?               | -  | -  | -  | -  | N  | S  | S
// Posterior é o vizinho certo?     | -  | -  | -  | -  | -  | N  | S
// Resultado                        | 404| 404| 400| 409| 400| 400| 200
//
// As regras P1 a P8 testam falhas simultâneas, para fixar a ordem de precedência.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "TabelaDeDecisao")]
public class MoverCartaoDecisaoTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // Monta o cenário que corresponde à combinação de condições e envia o Mover.
    //
    // Cenário base: quadro "Trabalho" com as colunas Todo e Doing.
    //   Todo:  A (o cartão movido) e B (serve de "anterior inválido", porque não está no destino)
    //   Doing: X, Y, Z (o destino normal; X e Y são vizinhos, Y e Z também)
    private async Task<(int QuadroId, int CartaoReal, HttpResponseMessage Resposta)> ExecutarAsync(
        bool cartaoExiste, bool destinoExiste, bool mesmoQuadro,
        bool nomeLivre, bool anteriorOk, bool posteriorOk)
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A");
        var b = await Client.CriarCartaoAsync(todo.Id, "B");
        var x = await Client.CriarCartaoAsync(doing.Id, "X");
        var y = await Client.CriarCartaoAsync(doing.Id, "Y");
        var z = await Client.CriarCartaoAsync(doing.Id, "Z");

        // Coluna de destino
        int destinoId;
        var destinoEhDoing = false;
        if (!destinoExiste)
        {
            destinoId = IdInexistente;
        }
        else if (!mesmoQuadro)
        {
            var outro = await Client.CriarQuadroAsync("Outro");
            destinoId = (await Client.CriarColunaAsync(outro.Id, "Fora")).Id;
        }
        else
        {
            destinoId = doing.Id;
            destinoEhDoing = true;
        }

        // Conflito de nome: já existe um cartão "A" no destino
        if (!nomeLivre && destinoExiste)
            await Client.CriarCartaoAsync(destinoId, "A");

        // Referências de posição
        int? anteriorId;
        int? posteriorId;
        if (destinoEhDoing)
        {
            anteriorId = anteriorOk ? x.Id : b.Id;      // B não está em Doing: anterior inválido
            posteriorId = posteriorOk ? y.Id : z.Id;    // depois de X vem Y, então Z é incoerente
        }
        else
        {
            anteriorId = anteriorOk ? null : b.Id;
            posteriorId = posteriorOk ? null : z.Id;
        }

        var cartaoId = cartaoExiste ? a.Id : IdInexistente;

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/cartoes/{cartaoId}/posicao",
            new { colunaDestinoId = destinoId, cartaoAnteriorId = anteriorId, cartaoPosteriorId = posteriorId });

        return (quadro.Id, a.Id, resposta);
    }

    [Theory(DisplayName = "Tabela de decisão: cada regra leva ao resultado esperado e só o sucesso move o cartão")]
    // Colunas: regra, cartão existe, destino existe, mesmo quadro, nome livre, anterior ok, posterior ok, status
    // ---- Regras da tabela (uma falha por vez) ----
    [InlineData("R1 cartão não existe", false, true, true, true, true, true, 404)]
    [InlineData("R2 destino não existe", true, false, true, true, true, true, 404)]
    [InlineData("R3 destino de outro quadro", true, true, false, true, true, true, 400)]
    [InlineData("R4 nome repetido no destino", true, true, true, false, true, true, 409)]
    [InlineData("R5 anterior inválido", true, true, true, true, false, true, 400)]
    [InlineData("R6 posterior incoerente", true, true, true, true, true, false, 400)]
    [InlineData("R7 tudo certo", true, true, true, true, true, true, 200)]
    // ---- Precedência: duas ou mais condições falhando juntas ----
    [InlineData("P1 cartão e destino inexistentes", false, false, true, true, true, true, 404)]
    [InlineData("P2 cartão inexistente e destino de outro quadro", false, true, false, true, true, true, 404)]
    [InlineData("P3 destino de outro quadro e nome repetido", true, true, false, false, true, true, 400)]
    [InlineData("P4 nome repetido e anterior inválido", true, true, true, false, false, true, 409)]
    [InlineData("P5 nome repetido e posterior incoerente", true, true, true, false, true, false, 409)]
    [InlineData("P6 anterior inválido e posterior incoerente", true, true, true, true, false, false, 400)]
    [InlineData("P7 destino inexistente e todo o resto falhando", true, false, false, false, false, false, 404)]
    [InlineData("P8 tudo falhando", false, false, false, false, false, false, 404)]
    public async Task Regra_LevaAoResultadoEsperado(
        string regra, bool cartaoExiste, bool destinoExiste, bool mesmoQuadro,
        bool nomeLivre, bool anteriorOk, bool posteriorOk, int statusEsperado)
    {
        var (quadroId, cartaoReal, resposta) = await ExecutarAsync(
            cartaoExiste, destinoExiste, mesmoQuadro, nomeLivre, anteriorOk, posteriorOk);

        Assert.Equal(statusEsperado, (int)resposta.StatusCode);

        // Só o sucesso muda o cartão de coluna; qualquer recusa deixa tudo como estava
        var aberto = await Client.AbrirQuadroAsync(quadroId);
        var idsTodo = aberto.Colunas.Single(c => c.Nome == "Todo").Cartoes.Select(c => c.Id).ToArray();
        var idsDoing = aberto.Colunas.Single(c => c.Nome == "Doing").Cartoes.Select(c => c.Id).ToArray();

        if (statusEsperado == 200)
        {
            Assert.DoesNotContain(cartaoReal, idsTodo);
            Assert.Contains(cartaoReal, idsDoing);
        }
        else
        {
            Assert.Contains(cartaoReal, idsTodo);
            Assert.DoesNotContain(cartaoReal, idsDoing);
        }

        // Todo erro segue o formato padrão e traz uma mensagem
        if (statusEsperado >= 400)
        {
            var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
            Assert.NotNull(erro);
            Assert.Equal(statusEsperado, erro.Status);
            Assert.False(string.IsNullOrWhiteSpace(erro.Detail));
        }
    }

    [Fact(DisplayName = "Precedência: com cartão e destino inexistentes, a mensagem fala do cartão")]
    public async Task Precedencia_CartaoVemAntesDoDestino()
    {
        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/cartoes/{IdInexistente}/posicao",
            new { colunaDestinoId = IdInexistente, cartaoAnteriorId = (int?)null, cartaoPosteriorId = (int?)null });

        Assert.Equal(404, (int)resposta.StatusCode);
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.Contains("Cartão", erro.Detail);
    }
}