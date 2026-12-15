using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Estado = System.Collections.Generic.Dictionary<string, (int ColunaId, long Posicao)>;

namespace Kanban.Api.Tests.Cartoes;

[Trait("Camada", "Service")]
[Trait("Tecnica", "CaixaBranca")]
public class MoverCartaoServiceTests : IDisposable
{
    private readonly BancoDeTeste _banco = new();

    public void Dispose() => _banco.Dispose();

    // ---------- Ajudantes ----------

    private async Task<Quadro> SemearAsync(params long[][] posicoesPorColuna)
    {
        using var db = _banco.CriarContexto();
        return await Semente.QuadroComCartoesAsync(db, posicoesPorColuna);
    }

    private static int Id(Quadro quadro, string nomeDoCartao) =>
        quadro.Colunas.SelectMany(c => c.Cartoes).Single(c => c.Nome == nomeDoCartao).Id;

    private async Task<CartaoCompletoDto> MoverAsync(
        int cartaoId, int colunaDestinoId, int? anteriorId, int? posteriorId)
    {
        using var db = _banco.CriarContexto();
        var service = await ServicosDeTeste.CartaoServiceComoDonoDoCartaoAsync(db, cartaoId);
        return await service.MoverAsync(cartaoId, new MoverCartaoDto
        {
            ColunaDestinoId = colunaDestinoId,
            CartaoAnteriorId = anteriorId,
            CartaoPosteriorId = posteriorId
        });
    }

    // Estado de todos os cartões do quadro: nome -> (coluna, posição).
    // Só serve quando os nomes dos cartões são únicos no quadro.
    private async Task<Estado> LerAsync(int quadroId)
    {
        using var db = _banco.CriarContexto();
        var lista = await db.Cartoes.AsNoTracking()
            .Where(c => c.Coluna.QuadroId == quadroId)
            .Select(c => new { c.Nome, c.ColunaId, c.Posicao })
            .ToListAsync();
        return lista.ToDictionary(x => x.Nome, x => (x.ColunaId, x.Posicao));
    }

    private async Task<(int ColunaId, long Posicao)> LerCartaoAsync(int cartaoId)
    {
        using var db = _banco.CriarContexto();
        var cartao = await db.Cartoes.AsNoTracking().SingleAsync(c => c.Id == cartaoId);
        return (cartao.ColunaId, cartao.Posicao);
    }

    private static string[] Ordem(Estado estado, int colunaId) =>
        estado.Where(p => p.Value.ColunaId == colunaId)
              .OrderBy(p => p.Value.Posicao)
              .Select(p => p.Key)
              .ToArray();

    // ---------- Mesma coluna: fim, início, meio ----------

    [Fact(DisplayName = "Mesma coluna, fim: com anterior e sem posterior, posição = última + passo")]
    public async Task Mover_ParaOFimDaMesmaColuna()
    {
        var q = await SemearAsync([1000, 2000, 3000]);
        var col1 = q.Colunas[0].Id;

        var r = await MoverAsync(Id(q, "A"), col1, anteriorId: Id(q, "C"), posteriorId: null);

        Assert.Equal(4000, r.Posicao);
        Assert.Equal(col1, r.ColunaId);
        Assert.Equal(new[] { "B", "C", "A" }, Ordem(await LerAsync(q.Id), col1));
    }

    [Fact(DisplayName = "Mesma coluna, início: sem anterior, posição = metade da posição do primeiro")]
    public async Task Mover_ParaOInicioDaMesmaColuna()
    {
        var q = await SemearAsync([1000, 2000, 3000]);
        var col1 = q.Colunas[0].Id;

        var r = await MoverAsync(Id(q, "C"), col1, anteriorId: null, posteriorId: Id(q, "A"));

        Assert.Equal(500, r.Posicao);
        Assert.Equal(new[] { "C", "A", "B" }, Ordem(await LerAsync(q.Id), col1));
    }

    [Fact(DisplayName = "Mesma coluna, meio: posição = média das vizinhas e os outros não mudam")]
    public async Task Mover_ParaOMeioDaMesmaColuna()
    {
        var q = await SemearAsync([1000, 2000, 3000, 4000]);
        var col1 = q.Colunas[0].Id;

        var r = await MoverAsync(Id(q, "D"), col1, anteriorId: Id(q, "A"), posteriorId: Id(q, "B"));

        Assert.Equal(1500, r.Posicao);
        var estado = await LerAsync(q.Id);
        Assert.Equal(1000, estado["A"].Posicao);
        Assert.Equal(2000, estado["B"].Posicao);
        Assert.Equal(3000, estado["C"].Posicao);
        Assert.Equal(1500, estado["D"].Posicao);
    }

    [Fact(DisplayName = "Mesma coluna: mover para onde já está não muda a ordem")]
    public async Task Mover_ParaOndeJaEsta_NaoMudaAOrdem()
    {
        var q = await SemearAsync([1000, 2000, 3000]);
        var col1 = q.Colunas[0].Id;

        var r = await MoverAsync(Id(q, "A"), col1, anteriorId: null, posteriorId: Id(q, "B"));

        Assert.Equal(1000, r.Posicao);
        Assert.Equal(new[] { "A", "B", "C" }, Ordem(await LerAsync(q.Id), col1));
    }

    // ---------- Outra coluna: fim, meio, início, coluna vazia ----------

    [Fact(DisplayName = "Outra coluna, fim: o cartão troca de coluna e vai para o fim do destino")]
    public async Task Mover_ParaOFimDeOutraColuna()
    {
        var q = await SemearAsync([1000, 2000], [1000, 2000]); // Col1: A,B  Col2: C,D
        var (col1, col2) = (q.Colunas[0].Id, q.Colunas[1].Id);

        var r = await MoverAsync(Id(q, "A"), col2, anteriorId: Id(q, "D"), posteriorId: null);

        Assert.Equal(col2, r.ColunaId);
        Assert.Equal(3000, r.Posicao);
        var estado = await LerAsync(q.Id);
        Assert.Equal(new[] { "B" }, Ordem(estado, col1));
        Assert.Equal(new[] { "C", "D", "A" }, Ordem(estado, col2));
    }

    [Fact(DisplayName = "Outra coluna, meio: posição = média das vizinhas do destino")]
    public async Task Mover_ParaOMeioDeOutraColuna()
    {
        var q = await SemearAsync([1000, 2000], [1000, 2000]); // Col1: A,B  Col2: C,D
        var col2 = q.Colunas[1].Id;

        var r = await MoverAsync(Id(q, "A"), col2, anteriorId: Id(q, "C"), posteriorId: Id(q, "D"));

        Assert.Equal(col2, r.ColunaId);
        Assert.Equal(1500, r.Posicao);
        Assert.Equal(new[] { "C", "A", "D" }, Ordem(await LerAsync(q.Id), col2));
    }

    [Fact(DisplayName = "Outra coluna, início: posição = metade da posição do primeiro do destino")]
    public async Task Mover_ParaOInicioDeOutraColuna()
    {
        var q = await SemearAsync([1000, 2000], [1000, 2000]); // Col1: A,B  Col2: C,D
        var col2 = q.Colunas[1].Id;

        var r = await MoverAsync(Id(q, "A"), col2, anteriorId: null, posteriorId: Id(q, "C"));

        Assert.Equal(500, r.Posicao);
        Assert.Equal(new[] { "A", "C", "D" }, Ordem(await LerAsync(q.Id), col2));
    }

    [Fact(DisplayName = "Coluna de destino vazia: sem referências, o cartão fica na primeira posição")]
    public async Task Mover_ParaColunaVazia()
    {
        var q = await SemearAsync([1000, 2000], new long[0]); // Col1: A,B  Col2: vazia
        var (col1, col2) = (q.Colunas[0].Id, q.Colunas[1].Id);

        var r = await MoverAsync(Id(q, "A"), col2, anteriorId: null, posteriorId: null);

        Assert.Equal(col2, r.ColunaId);
        Assert.Equal(Posicoes.Passo, r.Posicao);
        var estado = await LerAsync(q.Id);
        Assert.Equal(new[] { "B" }, Ordem(estado, col1));
        Assert.Equal(new[] { "A" }, Ordem(estado, col2));
    }

    [Fact(DisplayName = "Sair de uma coluna não altera a posição dos cartões que ficam")]
    public async Task Mover_SairDaColuna_NaoAlteraOsQueFicam()
    {
        var q = await SemearAsync([1000, 2000, 3000], [1000]); // Col1: A,B,C  Col2: D
        var (col1, col2) = (q.Colunas[0].Id, q.Colunas[1].Id);

        await MoverAsync(Id(q, "B"), col2, anteriorId: Id(q, "D"), posteriorId: null);

        var estado = await LerAsync(q.Id);
        Assert.Equal(new[] { "A", "C" }, Ordem(estado, col1));
        Assert.Equal(1000, estado["A"].Posicao);
        Assert.Equal(3000, estado["C"].Posicao);
    }

    // ---------- A condição "tem espaço?" (diferença >= 2) e a reindexação ----------

    [Fact(DisplayName = "Diferença exata de 2 entre vizinhos ainda cabe: usa o meio, sem reindexar")]
    public async Task Mover_VizinhosComDiferencaDe2_NaoReindexa()
    {
        var q = await SemearAsync([1000], [1000, 1002]); // Col1: A  Col2: B,C
        var col2 = q.Colunas[1].Id;

        var r = await MoverAsync(Id(q, "A"), col2, anteriorId: Id(q, "B"), posteriorId: Id(q, "C"));

        Assert.Equal(1001, r.Posicao);
        var estado = await LerAsync(q.Id);
        Assert.Equal(1000, estado["B"].Posicao);
        Assert.Equal(1002, estado["C"].Posicao);
    }

    [Fact(DisplayName = "Diferença de 1 entre vizinhos não cabe: reindexa o destino em 1, 2, 3 passos")]
    public async Task Mover_VizinhosSemEspaco_ReindexaODestino()
    {
        var q = await SemearAsync([1000], [1000, 1001]); // Col1: A  Col2: B,C
        var col2 = q.Colunas[1].Id;

        await MoverAsync(Id(q, "A"), col2, anteriorId: Id(q, "B"), posteriorId: Id(q, "C"));

        var estado = await LerAsync(q.Id);
        Assert.Equal(new[] { "B", "A", "C" }, Ordem(estado, col2));
        Assert.Equal(1 * Posicoes.Passo, estado["B"].Posicao);
        Assert.Equal(2 * Posicoes.Passo, estado["A"].Posicao);
        Assert.Equal(3 * Posicoes.Passo, estado["C"].Posicao);
    }

    [Fact(DisplayName = "Reindexa também quando o primeiro do destino está na posição 1 e o cartão vai para o início")]
    public async Task Mover_ParaOInicioSemEspaco_Reindexa()
    {
        var q = await SemearAsync([1000], [1, 5000]); // Col1: A  Col2: B,C
        var col2 = q.Colunas[1].Id;

        await MoverAsync(Id(q, "A"), col2, anteriorId: null, posteriorId: Id(q, "B"));

        var estado = await LerAsync(q.Id);
        Assert.Equal(new[] { "A", "B", "C" }, Ordem(estado, col2));
        Assert.Equal(1 * Posicoes.Passo, estado["A"].Posicao);
        Assert.Equal(2 * Posicoes.Passo, estado["B"].Posicao);
        Assert.Equal(3 * Posicoes.Passo, estado["C"].Posicao);
    }

    [Fact(DisplayName = "A reindexação do destino não mexe nos cartões da coluna de origem")]
    public async Task Mover_Reindexacao_NaoAfetaAColunaDeOrigem()
    {
        var q = await SemearAsync([10, 11], [1000, 1001]); // Col1: A,B  Col2: C,D
        var col2 = q.Colunas[1].Id;

        await MoverAsync(Id(q, "A"), col2, anteriorId: Id(q, "C"), posteriorId: Id(q, "D"));

        var estado = await LerAsync(q.Id);
        Assert.Equal(11, estado["B"].Posicao); // B ficou na origem, intacto
    }

    // ---------- Erros ----------

    [Fact(DisplayName = "Erro: cartão inexistente lança NaoEncontrado")]
    public async Task Mover_CartaoInexistente_LancaNaoEncontrado()
    {
        var q = await SemearAsync([1000]);

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => MoverAsync(999_999, q.Colunas[0].Id, null, null));
    }

    [Fact(DisplayName = "Erro: coluna de destino inexistente lança NaoEncontrado")]
    public async Task Mover_DestinoInexistente_LancaNaoEncontrado()
    {
        var q = await SemearAsync([1000]);

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => MoverAsync(Id(q, "A"), 999_999, null, null));
    }

    [Fact(DisplayName = "Erro: destino em outro quadro lança RequisicaoInvalida e o cartão não sai do lugar")]
    public async Task Mover_DestinoDeOutroQuadro_LancaENaoAltera()
    {
        var q1 = await SemearAsync([1000]);
        var q2 = await SemearAsync(new long[0]);
        var a = Id(q1, "A");

        // Dois quadros do MESMO usuário (o Semente dá um dono a cada quadro)
        using (var db = _banco.CriarContexto())
            await Semente.TransferirQuadroAsync(db, q2.Id, q1.UsuarioId);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(a, q2.Colunas[0].Id, null, null));

        var (colunaId, posicao) = await LerCartaoAsync(a);
        Assert.Equal(q1.Colunas[0].Id, colunaId);
        Assert.Equal(1000, posicao);
    }

    [Fact(DisplayName = "Erro: destino em um quadro de OUTRO usuário lança NaoEncontrado e o cartão não sai do lugar")]
    public async Task Mover_DestinoDeOutroUsuario_LancaNaoEncontradoENaoAltera()
    {
        var q1 = await SemearAsync([1000]);
        var q2 = await SemearAsync(new long[0]); // outro quadro, de outro dono
        var a = Id(q1, "A");

        await Assert.ThrowsAsync<NaoEncontradoException>(
            () => MoverAsync(a, q2.Colunas[0].Id, null, null));

        var (colunaId, posicao) = await LerCartaoAsync(a);
        Assert.Equal(q1.Colunas[0].Id, colunaId);
        Assert.Equal(1000, posicao);
    }

    [Fact(DisplayName = "Erro: nome já existe na coluna de destino lança Conflito e o cartão não sai do lugar")]
    public async Task Mover_NomeDuplicadoNoDestino_LancaConflitoENaoAltera()
    {
        var q = await SemearAsync([1000], new long[0]); // Col1: A  Col2: vazia
        var (col1, col2) = (q.Colunas[0].Id, q.Colunas[1].Id);
        var a = Id(q, "A");

        using (var db = _banco.CriarContexto())
            await Semente.AdicionarCartaoAsync(db, col2, "A", 1000); // outro "A" na Col2

        await Assert.ThrowsAsync<ConflitoException>(() => MoverAsync(a, col2, null, null));

        var (colunaId, posicao) = await LerCartaoAsync(a);
        Assert.Equal(col1, colunaId);
        Assert.Equal(1000, posicao);
    }

    [Fact(DisplayName = "Erro: anterior inexistente lança RequisicaoInvalida")]
    public async Task Mover_AnteriorInexistente_LancaRequisicaoInvalida()
    {
        var q = await SemearAsync([1000, 2000]);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(Id(q, "A"), q.Colunas[0].Id, anteriorId: 999_999, posteriorId: null));
    }

    [Fact(DisplayName = "Erro: anterior igual ao próprio cartão lança RequisicaoInvalida")]
    public async Task Mover_AnteriorEhOProprioCartao_LancaRequisicaoInvalida()
    {
        var q = await SemearAsync([1000, 2000]);
        var a = Id(q, "A");

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(a, q.Colunas[0].Id, anteriorId: a, posteriorId: null));
    }

    [Fact(DisplayName = "Erro: anterior que está em outra coluna (não na de destino) lança RequisicaoInvalida")]
    public async Task Mover_AnteriorEmOutraColuna_LancaRequisicaoInvalida()
    {
        var q = await SemearAsync([1000, 2000], [1000]); // Col1: A,B  Col2: C

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(Id(q, "A"), q.Colunas[0].Id, anteriorId: Id(q, "C"), posteriorId: null));
    }

    [Fact(DisplayName = "Erro: sem posterior, mas existe cartão depois do anterior; lança e não altera nada")]
    public async Task Mover_PosteriorAusenteMasExisteCartaoDepois_LancaENaoAltera()
    {
        var q = await SemearAsync([1000, 2000, 3000]);
        var col1 = q.Colunas[0].Id;

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(Id(q, "C"), col1, anteriorId: Id(q, "A"), posteriorId: null));

        var estado = await LerAsync(q.Id);
        Assert.Equal(1000, estado["A"].Posicao);
        Assert.Equal(2000, estado["B"].Posicao);
        Assert.Equal(3000, estado["C"].Posicao);
    }

    [Fact(DisplayName = "Erro: posterior informado, mas o anterior é o último cartão, lança RequisicaoInvalida")]
    public async Task Mover_PosteriorInformadoMasDeveriaSerOFim_LancaRequisicaoInvalida()
    {
        var q = await SemearAsync([1000, 2000, 3000]);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(Id(q, "A"), q.Colunas[0].Id, anteriorId: Id(q, "C"), posteriorId: Id(q, "B")));
    }

    [Fact(DisplayName = "Erro: sem nenhuma referência, mas o destino tem outros cartões, lança RequisicaoInvalida")]
    public async Task Mover_SemReferenciasComOutrosCartoes_LancaRequisicaoInvalida()
    {
        var q = await SemearAsync([1000, 2000]);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(Id(q, "A"), q.Colunas[0].Id, null, null));
    }
}