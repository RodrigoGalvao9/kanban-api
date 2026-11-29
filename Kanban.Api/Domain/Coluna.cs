namespace Kanban.Api.Domain;

public class Coluna
{
    public int Id { get; set; }
    public int QuadroId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public Cor Cor { get; set; }
    public long Posicao { get; set; }

    public Quadro Quadro { get; set; } = null!;
    public List<Cartao> Cartoes { get; set; } = new();
}