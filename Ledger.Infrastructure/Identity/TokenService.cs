using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using JwtRegisteredClaimNames = Microsoft.IdentityModel.JsonWebTokens.JwtRegisteredClaimNames;

namespace Ledger.Infrastructure.Identity;

public class TokenService
{
    private readonly UserManager<Usuario> _userManager;
    private readonly JwtConfiguracao  _jwtConfiguracao;

    public TokenService(UserManager<Usuario>  userManager, IOptions<JwtConfiguracao> jwtConfiguracao)
    {
        _userManager = userManager;
        _jwtConfiguracao = jwtConfiguracao.Value;
    }

    public async Task<string> GerarTokenJwtAsync(Usuario usuario)
    {
        var claims = new List<Claim>()
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id),
            new Claim(ClaimTypes.Email, usuario.Email!),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var roles = await _userManager.GetRolesAsync(usuario);
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtConfiguracao.Chave));
        var credencias = new SigningCredentials(chave, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtConfiguracao.Emissor,
            audience: _jwtConfiguracao.Destinatario,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtConfiguracao.ExpiracaoEmMinutos),
            signingCredentials: credencias
        );
        
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string?> LerIdDoTokenVencidoAsync(string token)
    {
        var parametros = _jwtConfiguracao.CriarParametrosDeValidacao();
        parametros.ValidateLifetime = false;

        var resultado = await new JsonWebTokenHandler().ValidateTokenAsync(token, parametros);
        if (!resultado.IsValid) return null;

        return resultado.ClaimsIdentity.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    public string GerarRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }

    public string GerarHash(string refreshToken)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
    }
}