using FluentResults;
using Ledger.Application.Dtos.Auth;

namespace Ledger.Application.Interfaces;

public interface IAutenticacaoService
{
    Task<Result> RegistrarAsync(CredenciaisDto dto);
    Task<Result<TokenDto>> LogarAsync(CredenciaisDto dto);
    Task<Result<TokenDto>> RenovarAsync(RenovarTokenDto dto);
}