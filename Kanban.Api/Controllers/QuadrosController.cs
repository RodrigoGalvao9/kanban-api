using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Kanban.Api.Controllers;

[ApiController]
[Route("api/v1/quadros")]
public class QuadrosController : ControllerBase
{
    private readonly QuadroService _service;

    public QuadrosController(QuadroService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Listar()
        => Ok(await _service.ListarAsync());

    [HttpGet("{quadroId:int}")]
    public async Task<IActionResult> Abrir(int quadroId)
        => Ok(await _service.AbrirAsync(quadroId));

    [HttpPost]
    public async Task<IActionResult> Criar(CriarQuadroDto dto)
    {
        var criado = await _service.CriarAsync(dto);
        return Created($"/api/v1/quadros/{criado.Id}", criado);
    }

    [HttpPut("{quadroId:int}")]
    public async Task<IActionResult> Editar(int quadroId, EditarQuadroDto dto)
        => Ok(await _service.EditarAsync(quadroId, dto));

    [HttpDelete("{quadroId:int}")]
    public async Task<IActionResult> Apagar(int quadroId)
    {
        await _service.ApagarAsync(quadroId);
        return NoContent();
    }
}