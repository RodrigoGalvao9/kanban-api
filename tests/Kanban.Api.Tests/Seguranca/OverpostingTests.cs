using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Overposting")]
public class OverpostingTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // ---------- Quadro ----------

    [Fact(DisplayName = "Criar quadro: id enviado no corpo é ignorado e o sistema gera o seu")]
    public async Task CriarQuadro_IdNoCorpo_EhIgnorado()
    {
        var resposta = await Client.PostAsJsonAsync(
            "/api/v1/quadros", new { id = IdInexistente, nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(criado);
        Assert.NotEqual(IdInexistente, criado.Id);

        var buscaPeloIdInjetado = await Client.GetAsync($"/api/v1/quadros/{IdInexistente}");
        Assert.Equal(HttpStatusCode.NotFound, buscaPeloIdInjetado.StatusCode);
    }

    [Fact(DisplayName = "Criar quadro: usuarioId enviado no corpo é ignorado (o dono nunca vem do cliente)")]
    public async Task CriarQuadro_UsuarioIdNoCorpo_EhIgnorado()
    {
        var resposta = await Client.PostAsJsonAsync(
            "/api/v1/quadros", new { usuarioId = IdInexistente, nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar quadro: colunas aninhadas no corpo são ignoradas")]
    public async Task CriarQuadro_ColunasAninhadas_SaoIgnoradas()
    {
        var corpo = new
        {
            nome = "Trabalho",
            cor = 1,
            colunas = new[] { new { nome = "Infiltrada", cor = 1 } }
        };

        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", corpo);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(criado);
        var aberto = await Client.AbrirQuadroAsync(criado.Id);
        Assert.Empty(aberto.Colunas);
    }

    [Fact(DisplayName = "Editar quadro: id e colunas do corpo são ignorados; só o quadro da rota muda")]
    public async Task EditarQuadro_IdEColunasNoCorpo_SaoIgnorados()
    {
        var q1 = await Client.CriarQuadroAsync("Q1");
        var q2 = await Client.CriarQuadroAsync("Q2");

        var corpo = new
        {
            id = q2.Id,
            nome = "Renomeado",
            cor = 2,
            colunas = new[] { new { nome = "Infiltrada", cor = 1 } }
        };
        var resposta = await Client.PutAsJsonAsync($"/api/v1/quadros/{q1.Id}", corpo);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(editado);
        Assert.Equal(q1.Id, editado.Id);
        Assert.Equal("Renomeado", editado.Nome);

        var lista = await Client.GetFromJsonAsync<List<QuadroResposta>>("/api/v1/quadros");
        Assert.NotNull(lista);
        Assert.Contains(lista, q => q.Id == q2.Id && q.Nome == "Q2");
        Assert.Empty((await Client.AbrirQuadroAsync(q1.Id)).Colunas);
    }

    // ---------- Coluna ----------

    [Fact(DisplayName = "Criar coluna: quadroId, id e posicao do corpo são ignorados")]
    public async Task CriarColuna_CamposDeControleNoCorpo_SaoIgnorados()
    {
        var q1 = await Client.CriarQuadroAsync("Q1");
        var q2 = await Client.CriarQuadroAsync("Q2");
        var primeira = await Client.CriarColunaAsync(q1.Id, "Primeira");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{q1.Id}/colunas",
            new { id = IdInexistente, quadroId = q2.Id, posicao = 1, nome = "Injetada", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(criada);
        Assert.Equal(q1.Id, criada.QuadroId);
        Assert.NotEqual(IdInexistente, criada.Id);
        Assert.True(criada.Posicao > primeira.Posicao); // posicao = 1 a teria colocado em primeiro

        var aberto1 = await Client.AbrirQuadroAsync(q1.Id);
        Assert.Equal(new[] { "Primeira", "Injetada" }, aberto1.Colunas.Select(c => c.Nome));
        Assert.Empty((await Client.AbrirQuadroAsync(q2.Id)).Colunas);
    }

    [Fact(DisplayName = "Criar coluna: quadroId na query string não substitui o da rota")]
    public async Task CriarColuna_QuadroIdNaQueryString_NaoSubstituiADaRota()
    {
        var q1 = await Client.CriarQuadroAsync("Q1");
        var q2 = await Client.CriarQuadroAsync("Q2");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{q1.Id}/colunas?quadroId={q2.Id}", new { nome = "A", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(criada);
        Assert.Equal(q1.Id, criada.QuadroId);
        Assert.Empty((await Client.AbrirQuadroAsync(q2.Id)).Colunas);
    }

    [Fact(DisplayName = "Editar coluna: id, quadroId e posicao do corpo são ignorados")]
    public async Task EditarColuna_CamposDeControleNoCorpo_SaoIgnorados()
    {
        var q1 = await Client.CriarQuadroAsync("Q1");
        var q2 = await Client.CriarQuadroAsync("Q2");
        await Client.CriarColunaAsync(q1.Id, "A");
        var b = await Client.CriarColunaAsync(q1.Id, "B");
        var outra = await Client.CriarColunaAsync(q2.Id, "Outra");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{b.Id}",
            new { id = outra.Id, quadroId = q2.Id, posicao = 1, nome = "B2", cor = 2 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editada = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(editada);
        Assert.Equal(b.Id, editada.Id);
        Assert.Equal(q1.Id, editada.QuadroId);
        Assert.Equal(b.Posicao, editada.Posicao);

        // B2 continua depois de A (posicao = 1 a teria colocado em primeiro) e a coluna "Outra" não mudou
        Assert.Equal(new[] { "A", "B2" }, (await Client.AbrirQuadroAsync(q1.Id)).Colunas.Select(c => c.Nome));
        Assert.Equal(new[] { "Outra" }, (await Client.AbrirQuadroAsync(q2.Id)).Colunas.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Mover coluna: nome, cor, quadroId e posicao no corpo são ignorados")]
    public async Task MoverColuna_CamposAlheiosNoCorpo_SaoIgnorados()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var outro = await Client.CriarQuadroAsync("Outro");
        var a = await Client.CriarColunaAsync(quadro.Id, "A");
        await Client.CriarColunaAsync(quadro.Id, "B");
        var c = await Client.CriarColunaAsync(quadro.Id, "C");

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/colunas/{c.Id}/posicao",
            new
            {
                colunaAnteriorId = (int?)null,
                colunaPosteriorId = a.Id,
                nome = "Hackeada",
                cor = 4,
                quadroId = outro.Id,
                posicao = 999_999_999L
            });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movida = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(movida);
        Assert.Equal("C", movida.Nome);
        Assert.Equal(1, movida.Cor);
        Assert.Equal(quadro.Id, movida.QuadroId);

        // C foi para o início, como pedido pelas referências, e não para o fim por causa da posicao enviada
        Assert.Equal(new[] { "C", "A", "B" }, (await Client.AbrirQuadroAsync(quadro.Id)).Colunas.Select(x => x.Nome));
        Assert.Empty((await Client.AbrirQuadroAsync(outro.Id)).Colunas);
    }

    // ---------- Cartão ----------

    [Fact(DisplayName = "Criar cartão: colunaId, id e posicao do corpo são ignorados")]
    public async Task CriarCartao_CamposDeControleNoCorpo_SaoIgnorados()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var primeiro = await Client.CriarCartaoAsync(todo.Id, "Primeiro");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{todo.Id}/cartoes",
            new { id = IdInexistente, colunaId = doing.Id, posicao = 1, nome = "Injetado", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(criado);
        Assert.Equal(todo.Id, criado.ColunaId);
        Assert.NotEqual(IdInexistente, criado.Id);
        Assert.True(criado.Posicao > primeiro.Posicao); // posicao = 1 o teria colocado em primeiro

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(
            new[] { "Primeiro", "Injetado" },
            aberto.Colunas.Single(c => c.Nome == "Todo").Cartoes.Select(c => c.Nome));
        Assert.Empty(aberto.Colunas.Single(c => c.Nome == "Doing").Cartoes);
    }

    [Theory(DisplayName = "Editar cartão: colunaId no corpo é ignorado (editar não substitui o Mover)")]
    [InlineData(false)] // coluna do mesmo quadro
    [InlineData(true)]  // coluna de outro quadro (furaria a regra "mesmo quadro" do Mover)
    public async Task EditarCartao_ColunaIdNoCorpo_EhIgnorado(bool colunaDeOutroQuadro)
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var cartao = await Client.CriarCartaoAsync(todo.Id, "A");

        var outroQuadro = await Client.CriarQuadroAsync("Outro");
        var colunaDeFora = await Client.CriarColunaAsync(outroQuadro.Id, "Fora");
        var destino = colunaDeOutroQuadro ? colunaDeFora : doing;

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{cartao.Id}", new { colunaId = destino.Id, nome = "A2", cor = 2 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(editado);
        Assert.Equal(todo.Id, editado.ColunaId);
        Assert.Equal("A2", editado.Nome);

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(new[] { "A2" }, aberto.Colunas.Single(c => c.Nome == "Todo").Cartoes.Select(c => c.Nome));
        Assert.Empty(aberto.Colunas.Single(c => c.Nome == "Doing").Cartoes);
        Assert.Empty((await Client.AbrirQuadroAsync(outroQuadro.Id)).Colunas.Single().Cartoes);
    }

    [Fact(DisplayName = "Editar cartão: id e posicao do corpo são ignorados")]
    public async Task EditarCartao_IdEPosicaoNoCorpo_SaoIgnorados()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        await Client.CriarCartaoAsync(todo.Id, "A");
        var b = await Client.CriarCartaoAsync(todo.Id, "B");
        var outro = await Client.CriarCartaoAsync(doing.Id, "Outro");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{b.Id}", new { id = outro.Id, posicao = 1, nome = "B2", cor = 2 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(editado);
        Assert.Equal(b.Id, editado.Id);
        Assert.Equal(b.Posicao, editado.Posicao);

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(new[] { "A", "B2" }, aberto.Colunas.Single(c => c.Nome == "Todo").Cartoes.Select(c => c.Nome));
        Assert.Equal(new[] { "Outro" }, aberto.Colunas.Single(c => c.Nome == "Doing").Cartoes.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Mover cartão: nome, cor, descrição e posicao no corpo são ignorados")]
    public async Task MoverCartao_CamposAlheiosNoCorpo_SaoIgnorados()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A", cor: 1, descricao: "original");
        await Client.CriarCartaoAsync(doing.Id, "X");
        var y = await Client.CriarCartaoAsync(doing.Id, "Y");

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/cartoes/{a.Id}/posicao",
            new
            {
                colunaDestinoId = doing.Id,
                cartaoAnteriorId = y.Id,
                cartaoPosteriorId = (int?)null,
                nome = "Hackeado",
                cor = 4,
                descricao = "alterada",
                posicao = 1L
            });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movido = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(movido);
        Assert.Equal("A", movido.Nome);
        Assert.Equal(1, movido.Cor);
        Assert.Equal("original", movido.Descricao);
        Assert.Equal(doing.Id, movido.ColunaId);

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(
            new[] { "X", "Y", "A" },
            aberto.Colunas.Single(c => c.Nome == "Doing").Cartoes.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Mover cartão: colunaDestinoId na query string não substitui o do corpo")]
    public async Task MoverCartao_DestinoNaQueryString_NaoSubstituiODoCorpo()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A");

        var outroQuadro = await Client.CriarQuadroAsync("Outro");
        var colunaDeFora = await Client.CriarColunaAsync(outroQuadro.Id, "Fora");

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/cartoes/{a.Id}/posicao?colunaDestinoId={colunaDeFora.Id}",
            new { colunaDestinoId = doing.Id, cartaoAnteriorId = (int?)null, cartaoPosteriorId = (int?)null });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movido = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(movido);
        Assert.Equal(doing.Id, movido.ColunaId);
        Assert.Empty((await Client.AbrirQuadroAsync(outroQuadro.Id)).Colunas.Single().Cartoes);
    }
}