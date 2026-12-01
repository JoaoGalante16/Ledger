using Ledger.Application.Dtos.Auth;
using Ledger.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Ledger.Api.Controllers;

[ApiController]
[Route("[controller]")]
public class AuthController : ApiControllerBase
{
    [HttpPost("registrar")]
    public async Task<IActionResult> Registrar([FromBody] CredenciaisDto dto, [FromServices] IAutenticacaoService autenticacaoService)
    {
        var resultado = await autenticacaoService.RegistrarAsync(dto);
        if (resultado.IsFailed) return ProblemaDe(resultado);
        return Ok();
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] CredenciaisDto dto, [FromServices] IAutenticacaoService autenticacaoService)
    {
        var resultado = await autenticacaoService.LogarAsync(dto);
        if (resultado.IsFailed) return ProblemaDe(resultado);
        return Ok(resultado.Value);
    }

    [HttpPost("renovar")]
    public async Task<IActionResult> Renovar([FromBody] RenovarTokenDto dto, [FromServices] IAutenticacaoService autenticacaoService)
    {
        var resultado = await autenticacaoService.RenovarAsync(dto);
        if (resultado.IsFailed) return ProblemaDe(resultado);
        return Ok(resultado.Value);
    }
}
