using Kanban.Api.Domain;

namespace Kanban.Api.Application.Dtos;

public record CartaoDto(int Id, string Nome, Cor Cor);

public record ColunaComCartoesDto(int Id, string Nome, Cor Cor, List<CartaoDto> Cartoes);

public record QuadroCompletoDto(int Id, string Nome, Cor Cor, List<ColunaComCartoesDto> Colunas);