using FluentResults;
using Ledger.Application.Dtos.Auth;
using Ledger.Application.Errors;
using Ledger.Application.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Ledger.Infrastructure.Identity;

public class AutenticacaoService : IAutenticacaoService
{
    private readonly UserManager<Usuario> _userManager;
    private readonly SignInManager<Usuario> _signInManager;
    private readonly TokenService _tokenService;

    public AutenticacaoService(UserManager<Usuario> userManager, SignInManager<Usuario> signInManager, TokenService tokenService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
    }

    public async Task<Result> RegistrarAsync(CredenciaisDto dto)
    {
        var usuario = new Usuario { UserName = dto.Email, Email = dto.Email };

        var resultado = await _userManager.CreateAsync(usuario, dto.Senha);
        if (!resultado.Succeeded)
            return Result.Fail(new ValidacaoError(string.Join(" ", resultado.Errors.Select(e => e.Description))));

        return Result.Ok();
    }

    public async Task<Result<TokenDto>> LogarAsync(CredenciaisDto dto)
    {
        var usuario = await _userManager.FindByEmailAsync(dto.Email);
        if (usuario is null)
            return Result.Fail(new NaoAutorizadoError("E-mail ou senha inválidos"));

        var resultado = await _signInManager.CheckPasswordSignInAsync(usuario, dto.Senha, lockoutOnFailure: true);
        if (!resultado.Succeeded)
            return Result.Fail(new NaoAutorizadoError("E-mail ou senha inválidos"));

        var token = await _tokenService.GerarTokenJwtAsync(usuario);
        return Result.Ok(new TokenDto { Token = token });
    }
}
