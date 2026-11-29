using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Kanban.Api.Controllers;

[ApiController]
[Route("api/v1")]
public class ColunasController : ControllerBase
{
    private readonly ColunaService _service;

    public ColunasController(ColunaService service)
    {
        _service = service;
    }

    [HttpPost("quadros/{quadroId:int}/colunas")]
    public async Task<IActionResult> Criar(int quadroId, CriarColunaDto dto)
    {
        var criada = await _service.CriarAsync(quadroId, dto);
        return StatusCode(StatusCodes.Status201Created, criada);
    }

    [HttpPut("colunas/{colunaId:int}")]
    public async Task<IActionResult> Editar(int colunaId, EditarColunaDto dto)
        => Ok(await _service.EditarAsync(colunaId, dto));

    [HttpDelete("colunas/{colunaId:int}")]
    public async Task<IActionResult> Apagar(int colunaId)
    {
        await _service.ApagarAsync(colunaId);
        return NoContent();
    }

    [HttpPatch("colunas/{colunaId:int}/posicao")]
    public async Task<IActionResult> Mover(int colunaId, MoverColunaDto dto)
    => Ok(await _service.MoverAsync(colunaId, dto));
}