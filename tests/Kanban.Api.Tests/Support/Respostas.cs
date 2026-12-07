namespace Kanban.Api.Tests.Support;

public record QuadroResposta(int Id, string Nome, int Cor);

public record CartaoResposta(int Id, string Nome, int Cor);

public record ColunaResposta(int Id, string Nome, int Cor, List<CartaoResposta> Cartoes);

public record QuadroCompletoResposta(int Id, string Nome, int Cor, List<ColunaResposta> Colunas);

public record ErroResposta(int Status, string? Title, string? Detail);

public record UsuarioResposta(int Id, string Email);

public record TokenResposta(string AccessToken, string TipoDoToken, DateTime ExpiraEm);

public record ColunaDetalheResposta(int Id, int QuadroId, string Nome, int Cor, long Posicao);

public record CartaoDetalheResposta(int Id, int ColunaId, string Nome, int Cor, long Posicao, string? Descricao);