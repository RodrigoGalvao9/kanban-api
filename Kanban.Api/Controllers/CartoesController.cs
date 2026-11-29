using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Kanban.Api.Controllers;

[ApiController]
[Route("api/v1")]
public class CartoesController : ControllerBase
{
    private readonly CartaoService _service;

    public CartoesController(CartaoService service)
    {
        _service = service;
    }

    [HttpPost("colunas/{colunaId:int}/cartoes")]
    public async Task<IActionResult> Criar(int colunaId, CriarCartaoDto dto)
    {
        var criado = await _service.CriarAsync(colunaId, dto);
        return StatusCode(StatusCodes.Status201Created, criado);
    }

    [HttpPut("cartoes/{cartaoId:int}")]
    public async Task<IActionResult> Editar(int cartaoId, EditarCartaoDto dto)
        => Ok(await _service.EditarAsync(cartaoId, dto));

    [HttpDelete("cartoes/{cartaoId:int}")]
    public async Task<IActionResult> Apagar(int cartaoId)
    {
        await _service.ApagarAsync(cartaoId);
        return NoContent();
    }

    [HttpPatch("cartoes/{cartaoId:int}/posicao")]
    public async Task<IActionResult> Mover(int cartaoId, MoverCartaoDto dto)
        => Ok(await _service.MoverAsync(cartaoId, dto));
}