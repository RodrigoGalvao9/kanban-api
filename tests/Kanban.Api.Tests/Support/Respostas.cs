namespace Kanban.Api.Tests.Support;

public record QuadroResposta(int Id, string Nome, int Cor);

public record CartaoResposta(int Id, string Nome, int Cor);

public record ColunaResposta(int Id, string Nome, int Cor, List<CartaoResposta> Cartoes);

public record QuadroCompletoResposta(int Id, string Nome, int Cor, List<ColunaResposta> Colunas);

// Formato padrão de erro da API (ProblemDetails)
public record ErroResposta(int Status, string? Title, string? Detail);