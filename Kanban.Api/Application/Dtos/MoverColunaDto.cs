namespace Kanban.Api.Application.Dtos;

public class MoverColunaDto
{
    public int? ColunaAnteriorId { get; set; }
    public int? ColunaPosteriorId { get; set; }
}