using FluentResults;
using Ledger.Application.Dtos.Auth;
using Ledger.Application.Errors;
using Ledger.Application.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Ledger.Infrastructure.Identity;

public class AutenticacaoService : IAutenticacaoService
{
    private readonly UserManager<Usuario> _userManager;
    private readonly SignInManager<Usuario> _signInManager;
    private readonly TokenService _tokenService;
    private readonly JwtConfiguracao _jwtConfiguracao;

    public AutenticacaoService(UserManager<Usuario> userManager, SignInManager<Usuario> signInManager,
        TokenService tokenService, IOptions<JwtConfiguracao> jwtConfiguracao)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _jwtConfiguracao = jwtConfiguracao.Value;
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

        return await GerarTokensAsync(usuario);
    }

    public async Task<Result<TokenDto>> RenovarAsync(RenovarTokenDto dto)
    {
        var idUsuario = await _tokenService.LerIdDoTokenVencidoAsync(dto.Token);
        if (idUsuario is null)
            return Result.Fail(new NaoAutorizadoError("Não foi possível renovar o acesso, faça login novamente"));

        var usuario = await _userManager.FindByIdAsync(idUsuario);
        if (usuario is null || usuario.RefreshTokenHash != _tokenService.GerarHash(dto.RefreshToken) || usuario.RefreshTokenExpiraEm < DateTime.UtcNow)
            return Result.Fail(new NaoAutorizadoError("Não foi possível renovar o acesso, faça login novamente"));

        return await GerarTokensAsync(usuario);
    }

    private async Task<Result<TokenDto>> GerarTokensAsync(Usuario usuario)
    {
        var refreshToken = _tokenService.GerarRefreshToken();
        usuario.RefreshTokenHash = _tokenService.GerarHash(refreshToken);
        usuario.RefreshTokenExpiraEm = DateTime.UtcNow.AddMinutes(_jwtConfiguracao.RefreshExpiracaoEmMinutos);

        var resultado = await _userManager.UpdateAsync(usuario);
        if (!resultado.Succeeded)
            return Result.Fail(new ConflitoError("Não foi possível concluir a autenticação, tente novamente"));

        var token = await _tokenService.GerarTokenJwtAsync(usuario);
        return Result.Ok(new TokenDto { Token = token, RefreshToken = refreshToken });
    }
}
