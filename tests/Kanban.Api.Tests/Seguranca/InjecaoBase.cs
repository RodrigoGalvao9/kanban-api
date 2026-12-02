using Kanban.Api.Tests.Particionamento;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Tests.Seguranca;

public abstract class InjecaoBase : ParticionamentoBase
{
    // ---------- Geração dos casos: recurso × operação × payload ----------

    protected static IEnumerable<object[]> ParaTodosOsAlvos(IEnumerable<string> payloads) =>
        from recurso in Recursos
        from operacao in Operacoes
        from payload in payloads
        select new object[] { recurso, operacao, payload };

    protected static IEnumerable<object[]> ParaCartao(IEnumerable<string> payloads) =>
        from operacao in Operacoes
        from payload in payloads
        select new object[] { operacao, payload };

    protected static IEnumerable<object[]> ParaCriar(IEnumerable<string> payloads) =>
        from recurso in Recursos
        from payload in payloads
        select new object[] { recurso, payload };

    // ---------- Leitura direta do banco (caixa-cinza) ----------

    protected Task<List<string>> NomesGravadosAsync(Cenario cenario, string recurso) => recurso switch
    {
        "quadro" => LerBancoAsync(db => db.Quadros.AsNoTracking()
            .Select(q => q.Nome).ToListAsync()),
        "coluna" => LerBancoAsync(db => db.Colunas.AsNoTracking()
            .Where(c => c.QuadroId == cenario.QuadroId)
            .Select(c => c.Nome).ToListAsync()),
        _ => LerBancoAsync(db => db.Cartoes.AsNoTracking()
            .Where(c => c.Coluna.QuadroId == cenario.QuadroId)
            .Select(c => c.Nome).ToListAsync())
    };

    protected Task<List<string?>> DescricoesGravadasAsync(Cenario cenario) =>
        LerBancoAsync(db => db.Cartoes.AsNoTracking()
            .Where(c => c.Coluna.QuadroId == cenario.QuadroId)
            .Select(c => c.Descricao).ToListAsync());

    // Quantas linhas existem em cada tabela: (quadros, colunas, cartões)
    protected Task<(int, int, int)> ContagensAsync() =>
        LerBancoAsync(async db => (
            await db.Quadros.CountAsync(),
            await db.Colunas.CountAsync(),
            await db.Cartoes.CountAsync()));

    // O cenário base tem 1 de cada. Criar acrescenta mais 1 do recurso criado; editar não acrescenta nada.
    protected static (int, int, int) ContagemEsperada(string recurso, string operacao)
    {
        var criou = operacao == "criar";
        return (
            1 + (criou && recurso == "quadro" ? 1 : 0),
            1 + (criou && recurso == "coluna" ? 1 : 0),
            1 + (criou && recurso == "cartao" ? 1 : 0));
    }
}