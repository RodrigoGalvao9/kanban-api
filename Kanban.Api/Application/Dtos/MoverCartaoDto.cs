using System.ComponentModel.DataAnnotations;

namespace Kanban.Api.Application.Dtos;

public class MoverCartaoDto
{
    [Range(1, int.MaxValue)]
    public int ColunaDestinoId { get; set; }

    public int? CartaoAnteriorId { get; set; }
    public int? CartaoPosteriorId { get; set; }
}