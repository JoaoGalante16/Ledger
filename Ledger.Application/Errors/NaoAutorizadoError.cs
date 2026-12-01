using FluentResults;

namespace Ledger.Application.Errors;

public class NaoAutorizadoError : Error
{
    public NaoAutorizadoError(string mensagem) : base(mensagem)
    {
    }
}
