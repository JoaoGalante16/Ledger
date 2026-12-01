using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Ledger.Infrastructure.Identity;

public class JwtConfiguracao
{
    public string Emissor { get; set; }
    public string Destinatario { get; set; }
    public int ExpiracaoEmMinutos { get; set; }
    public int RefreshExpiracaoEmMinutos { get; set; }
    public string Chave { get; set; }

    public TokenValidationParameters CriarParametrosDeValidacao()
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Emissor,
            ValidateAudience = true,
            ValidAudience = Destinatario,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
        };
    }
}