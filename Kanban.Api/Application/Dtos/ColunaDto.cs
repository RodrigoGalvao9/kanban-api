using Kanban.Api.Domain;

namespace Kanban.Api.Application.Dtos;

public record ColunaDto(int Id, int QuadroId, string Nome, Cor Cor, long Posicao);