using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// A posse de um cartão vem da coluna e do quadro. O usuário "Ana" é o do Client; a "Bia" é outro.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "AutorizacaoPorDono")]
public class IsolamentoDeCartoesTests : ApiTestBase
{
    private static string Mover(int cartaoId) => $"/api/v1/cartoes/{cartaoId}/posicao";

    private static object CorpoDeMover(int colunaDestinoId, int? anteriorId = null, int? posteriorId = null) =>
        new { colunaDestinoId, cartaoAnteriorId = anteriorId, cartaoPosteriorId = posteriorId };

    private async Task<(int ColunaId, int CartaoId)> CartaoDaAnaAsync()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var cartao = await Client.CriarCartaoAsync(coluna.Id, "Tarefa", cor: 1, descricao: "Descrição original");
        return (coluna.Id, cartao.Id);
    }

    [Fact(DisplayName = "Criar cartão na coluna de outro usuário: 404, e nada é criado")]
    public async Task CriarCartao_NaColunaDeOutroUsuario_Retorna404()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var colunaDaAna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var bia = CriarOutroUsuario().Cliente;

        var resposta = await bia.PostAsJsonAsync(
            $"/api/v1/colunas/{colunaDaAna.Id}/cartoes", new { nome = "Invasor", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(0, await LerBancoAsync(db => db.Cartoes.CountAsync()));
    }

    [Fact(DisplayName = "Editar, mover e apagar o cartão de outro usuário: 404, e o cartão fica intacto")]
    public async Task CartaoDeOutroUsuario_Retorna404_ENaoMuda()
    {
        var (colunaId, cartaoId) = await CartaoDaAnaAsync();
        var bia = CriarOutroUsuario().Cliente;

        var editar = await bia.PutAsJsonAsync($"/api/v1/cartoes/{cartaoId}", new { nome = "Invadido", cor = 3, descricao = "x" });
        var mover = await bia.PatchJsonAsync(Mover(cartaoId), CorpoDeMover(colunaId));
        var apagar = await bia.DeleteAsync($"/api/v1/cartoes/{cartaoId}");

        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mover.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, apagar.StatusCode);

        var intacto = await LerBancoAsync(db => db.Cartoes.AsNoTracking().SingleAsync());
        Assert.Equal("Tarefa", intacto.Nome);
        Assert.Equal(1, (int)intacto.Cor);
        Assert.Equal("Descrição original", intacto.Descricao);
        Assert.Equal(colunaId, intacto.ColunaId);
    }

    [Fact(DisplayName = "O cartão de outro usuário e um cartão inexistente têm exatamente a mesma resposta")]
    public async Task CartaoAlheio_EIgualACartaoInexistente()
    {
        var (colunaId, cartaoId) = await CartaoDaAnaAsync();
        var bia = CriarOutroUsuario().Cliente;
        var inexistenteId = cartaoId + 1000;

        var respostas = new (string Nome, HttpResponseMessage Alheio, HttpResponseMessage Inexistente)[]
        {
            ("editar",
                await bia.PutAsJsonAsync($"/api/v1/cartoes/{cartaoId}", new { nome = "X", cor = 1 }),
                await bia.PutAsJsonAsync($"/api/v1/cartoes/{inexistenteId}", new { nome = "X", cor = 1 })),
            ("mover",
                await bia.PatchJsonAsync(Mover(cartaoId), CorpoDeMover(colunaId)),
                await bia.PatchJsonAsync(Mover(inexistenteId), CorpoDeMover(colunaId))),
            ("apagar",
                await bia.DeleteAsync($"/api/v1/cartoes/{cartaoId}"),
                await bia.DeleteAsync($"/api/v1/cartoes/{inexistenteId}")),
        };

        foreach (var (nome, alheio, inexistente) in respostas)
        {
            Assert.True(inexistente.StatusCode == alheio.StatusCode, $"{nome}: status diferente");
            Assert.True(
                await inexistente.Content.ReadAsStringAsync() == await alheio.Content.ReadAsStringAsync(),
                $"{nome}: corpo diferente");
        }
    }

    [Fact(DisplayName = "Mover o próprio cartão para a coluna de outro usuário: 404, igual a uma coluna inexistente")]
    public async Task MoverCartao_ParaColunaDeOutroUsuario_EIgualAInexistente()
    {
        var (colunaDaAna, _) = await CartaoDaAnaAsync();

        var bia = CriarOutroUsuario().Cliente;
        var quadroDaBia = await bia.CriarQuadroAsync("Estudos");
        var colunaDaBia = await bia.CriarColunaAsync(quadroDaBia.Id, "Lendo");
        var cartaoDaBia = await bia.CriarCartaoAsync(colunaDaBia.Id, "Livro");

        var paraAlheia = await bia.PatchJsonAsync(Mover(cartaoDaBia.Id), CorpoDeMover(colunaDaAna));
        var paraInexistente = await bia.PatchJsonAsync(Mover(cartaoDaBia.Id), CorpoDeMover(colunaDaAna + 1000));

        Assert.Equal(HttpStatusCode.NotFound, paraAlheia.StatusCode);
        Assert.Equal(paraInexistente.StatusCode, paraAlheia.StatusCode);
        Assert.Equal(await paraInexistente.Content.ReadAsStringAsync(), await paraAlheia.Content.ReadAsStringAsync());

        var doLivro = await LerBancoAsync(db => db.Cartoes.AsNoTracking().SingleAsync(c => c.Id == cartaoDaBia.Id));
        Assert.Equal(colunaDaBia.Id, doLivro.ColunaId);
    }

    [Fact(DisplayName = "Mover usando como referência o cartão de outro usuário: 400, igual a um cartão inexistente")]
    public async Task MoverCartao_ComReferenciaDeOutroUsuario_EIgualAInexistente()
    {
        var (_, cartaoDaAna) = await CartaoDaAnaAsync();

        var bia = CriarOutroUsuario().Cliente;
        var quadroDaBia = await bia.CriarQuadroAsync("Estudos");
        var colunaDaBia = await bia.CriarColunaAsync(quadroDaBia.Id, "Lendo");
        await bia.CriarCartaoAsync(colunaDaBia.Id, "Primeiro");
        var segundo = await bia.CriarCartaoAsync(colunaDaBia.Id, "Segundo");

        var comAlheio = await bia.PatchJsonAsync(Mover(segundo.Id), CorpoDeMover(colunaDaBia.Id, anteriorId: cartaoDaAna));
        var comInexistente = await bia.PatchJsonAsync(
            Mover(segundo.Id), CorpoDeMover(colunaDaBia.Id, anteriorId: cartaoDaAna + 1000));

        Assert.Equal(HttpStatusCode.BadRequest, comAlheio.StatusCode);
        Assert.Equal(comInexistente.StatusCode, comAlheio.StatusCode);
        Assert.Equal(await comInexistente.Content.ReadAsStringAsync(), await comAlheio.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Cartões de colunas de usuários diferentes podem ter o mesmo nome")]
    public async Task CartoesDeUsuariosDiferentes_PodemTerOMesmoNome()
    {
        var (colunaDaAna, _) = await CartaoDaAnaAsync();
        var bia = CriarOutroUsuario().Cliente;
        var quadroDaBia = await bia.CriarQuadroAsync("Trabalho");
        var colunaDaBia = await bia.CriarColunaAsync(quadroDaBia.Id, "A fazer");

        var daAna = await Client.PostAsJsonAsync($"/api/v1/colunas/{colunaDaAna}/cartoes", new { nome = "Outra", cor = 1 });
        var daBia = await bia.PostAsJsonAsync($"/api/v1/colunas/{colunaDaBia.Id}/cartoes", new { nome = "Outra", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, daAna.StatusCode);
        Assert.Equal(HttpStatusCode.Created, daBia.StatusCode);
    }
}
