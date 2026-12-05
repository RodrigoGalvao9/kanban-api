using System.ComponentModel.DataAnnotations;
using Kanban.Api.Domain;

namespace Kanban.Api.Application.Dtos;

public class EditarColunaDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(250)]
    [SemCaractereNulo]
    public string Nome { get; set; } = string.Empty;

    [EnumDataType(typeof(Cor))]
    public Cor Cor { get; set; }
}