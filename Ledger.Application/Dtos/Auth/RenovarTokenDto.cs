using System.ComponentModel.DataAnnotations;

namespace Ledger.Application.Dtos.Auth;

public class RenovarTokenDto
{
    [Required(ErrorMessage = "O token é obrigatório")]
    [StringLength(2000, ErrorMessage = "O token não pode ter mais de 2000 caracteres")]
    public string Token { get; set; }

    [Required(ErrorMessage = "O refresh token é obrigatório")]
    [StringLength(100, ErrorMessage = "O refresh token não pode ter mais de 100 caracteres")]
    public string RefreshToken { get; set; }
}
