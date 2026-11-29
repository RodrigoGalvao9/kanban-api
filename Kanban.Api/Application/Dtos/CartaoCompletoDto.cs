using Kanban.Api.Domain;

namespace Kanban.Api.Application.Dtos;

public record CartaoCompletoDto(int Id, int ColunaId, string Nome, Cor Cor, long Posicao, string? Descricao);