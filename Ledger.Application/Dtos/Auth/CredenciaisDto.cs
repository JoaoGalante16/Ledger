using System.ComponentModel.DataAnnotations;

namespace Ledger.Application.Dtos.Auth;

public class CredenciaisDto
{
    [Required(ErrorMessage = "O e-mail é obrigatório")]
    [EmailAddress(ErrorMessage = "O e-mail informado é inválido")]
    public string Email { get; set; }

    [Required(ErrorMessage = "A senha é obrigatória")]
    public string Senha { get; set; }
}