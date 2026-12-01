using FluentResults;

namespace Ledger.Application.Errors;

public class ValidacaoError : Error
{
    public ValidacaoError(string mensagem) : base(mensagem)
    {
    }
}
