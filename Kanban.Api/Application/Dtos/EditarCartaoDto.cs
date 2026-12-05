using System.ComponentModel.DataAnnotations;
using Kanban.Api.Domain;

namespace Kanban.Api.Application.Dtos;

public class EditarCartaoDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(250)]
    [SemCaractereNulo]
    public string Nome { get; set; } = string.Empty;

    [EnumDataType(typeof(Cor))]
    public Cor Cor { get; set; }

    [StringLength(2500)]
    [SemCaractereNulo]
    public string? Descricao { get; set; }
}