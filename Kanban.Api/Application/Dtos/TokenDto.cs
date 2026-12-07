namespace Kanban.Api.Application.Dtos;

public record TokenDto(string AccessToken, string TipoDoToken, DateTime ExpiraEm);
