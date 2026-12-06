namespace Kanban.Api.Domain;

public class Usuario
{
    public int Id { get; set; }

    // Guardado normalizado (minúsculas, sem espaços nas pontas) pela aplicação; o banco só garante a unicidade.
    public string Email { get; set; } = string.Empty;

    public string SenhaHash { get; set; } = string.Empty;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Quadro> Quadros { get; set; } = new();
}
