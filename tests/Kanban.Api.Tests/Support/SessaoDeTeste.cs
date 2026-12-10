namespace Kanban.Api.Tests.Support;

public record UsuarioDeTeste(int Id, string Email);

// Um cliente HTTP que já leva o token de um usuário que existe no banco.
public record SessaoDeTeste(HttpClient Cliente, UsuarioDeTeste Usuario);
