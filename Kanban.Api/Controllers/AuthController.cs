using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Kanban.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _service;

    public AuthController(AuthService service)
    {
        _service = service;
    }

    [AllowAnonymous]
    [EnableRateLimiting(LimitacaoDeTaxaExtensions.PoliticaRegistro)]
    [HttpPost("registrar")]
    public async Task<IActionResult> Registrar(RegistrarUsuarioDto dto)
    {
        var criado = await _service.RegistrarAsync(dto);
        return StatusCode(StatusCodes.Status201Created, criado);
    }

    [AllowAnonymous]
    [EnableRateLimiting(LimitacaoDeTaxaExtensions.PoliticaLogin)]
    [HttpPost("entrar")]
    public async Task<IActionResult> Entrar(EntrarDto dto)
        => Ok(await _service.EntrarAsync(dto));

    [Authorize]
    [HttpGet("eu")]
    public async Task<IActionResult> Eu()
    {
        var usuarioId = User.ObterUsuarioId() ?? throw new SessaoInvalidaException();
        return Ok(await _service.ObterUsuarioAsync(usuarioId));
    }
}
