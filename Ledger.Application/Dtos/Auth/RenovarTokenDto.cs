using System.ComponentModel.DataAnnotations;

namespace Ledger.Application.Dtos.Auth;

public class RenovarTokenDto
{
    [Required(ErrorMessage = "O token é obrigatório")]
    public string Token { get; set; }

    [Required(ErrorMessage = "O refresh token é obrigatório")]
    public string RefreshToken { get; set; }
}
