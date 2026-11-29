namespace Kanban.Api.Domain;

public class Cartao
{
    public int Id { get; set; }
    public int ColunaId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public Cor Cor { get; set; }
    public long Posicao { get; set; }
    public string? Descricao { get; set; }

    public Coluna Coluna { get; set; } = null!;
}