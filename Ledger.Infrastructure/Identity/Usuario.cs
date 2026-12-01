using Microsoft.AspNetCore.Identity;

namespace Ledger.Infrastructure.Identity;

public class Usuario : IdentityUser
{
    public string? RefreshTokenHash { get; set; }
    public DateTime? RefreshTokenExpiraEm { get; set; }
}
