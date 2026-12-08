using System.ComponentModel.DataAnnotations;

namespace Ledger.Application.Dtos.Auth;

public class CredenciaisDto
{
    [Required(ErrorMessage = "O e-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "O e-mail informado é inválido")]
    [StringLength(256, ErrorMessage = "O e-mail não pode ter mais de 256 caracteres")]
    public string Email { get; set; }

    [Required(ErrorMessage = "A senha é obrigatória")]
    [StringLength(100, ErrorMessage = "A senha não pode ter mais de 100 caracteres")]
    public string Senha { get; set; }
}