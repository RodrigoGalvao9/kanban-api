using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Estrutura")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Overposting")]
public class ArquiteturaTests
{
    private const string NamespaceDomain = "Kanban.Api.Domain";
    private const string NamespaceDtos = "Kanban.Api.Application.Dtos";
    private const string NamespaceApplication = "Kanban.Api.Application";

    private static readonly Assembly Api = typeof(Program).Assembly;

    private static readonly string[] CamposDeControle = { "Id", "Posicao", "QuadroId", "ColunaId", "UsuarioId" };

    // O tipo e todos os tipos dentro dele: Task<List<Quadro>> envolve Task, List e Quadro
    private static IEnumerable<Type> TiposEnvolvidos(Type tipo)
    {
        yield return tipo;

        if (tipo.HasElementType)
            foreach (var interno in TiposEnvolvidos(tipo.GetElementType()!))
                yield return interno;

        if (tipo.IsGenericType)
            foreach (var argumento in tipo.GetGenericArguments())
                foreach (var interno in TiposEnvolvidos(argumento))
                    yield return interno;
    }

    // O enum Cor mora no Domain e é usado pelos DTOs de propósito; só as classes contam como entidade
    private static bool EhEntidade(Type tipo) => tipo.Namespace == NamespaceDomain && !tipo.IsEnum;

    private static MethodInfo[] MetodosPublicos(Type tipo) =>
        tipo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact(DisplayName = "Nenhuma ação de controller recebe entidade do Domain (só DTOs)")]
    public void Controllers_NaoRecebemEntidades()
    {
        var controllers = Api.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .ToList();
        Assert.NotEmpty(controllers);

        var violacoes = controllers
            .SelectMany(c => MetodosPublicos(c)
                .SelectMany(m => m.GetParameters()
                    .Where(p => TiposEnvolvidos(p.ParameterType).Any(EhEntidade))
                    .Select(p => $"{c.Name}.{m.Name}({p.Name})")))
            .ToList();

        Assert.Empty(violacoes);
    }

    [Fact(DisplayName = "Nenhum Service devolve entidade do Domain (só DTOs)")]
    public void Services_NaoDevolvemEntidades()
    {
        var services = Api.GetTypes()
            .Where(t => t.Namespace == NamespaceApplication && t.Name.EndsWith("Service"))
            .ToList();
        Assert.NotEmpty(services);

        var violacoes = services
            .SelectMany(s => MetodosPublicos(s)
                .Where(m => TiposEnvolvidos(m.ReturnType).Any(EhEntidade))
                .Select(m => $"{s.Name}.{m.Name}"))
            .ToList();

        Assert.Empty(violacoes);
    }

    [Fact(DisplayName = "Nenhum DTO de entrada declara campos de controle (Id, Posicao, QuadroId, ColunaId, UsuarioId)")]
    public void DtosDeEntrada_NaoTemCamposDeControle()
    {
        var entrada = Api.GetTypes()
            .Where(t => t.Namespace == NamespaceDtos
                        && (t.Name.StartsWith("Criar") || t.Name.StartsWith("Editar") || t.Name.StartsWith("Mover")))
            .ToList();
        Assert.NotEmpty(entrada);

        var violacoes = entrada
            .SelectMany(t => t.GetProperties()
                .Where(p => CamposDeControle.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        Assert.Empty(violacoes);
    }
}