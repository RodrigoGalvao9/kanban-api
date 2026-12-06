namespace Kanban.Api.Domain;

public class Quadro
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public Cor Cor { get; set; }
    public int UsuarioId { get; set; }

    public Usuario Usuario { get; set; } = null!;
    public List<Coluna> Colunas { get; set; } = new();
}