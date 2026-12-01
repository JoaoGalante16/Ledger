namespace Ledger.Infrastructure.Identity;

public class JwtConfiguracao
{
    public string Emissor { get; set; }
    public string Destinatario { get; set; }
    public int ExpiracaoEmMinutos { get; set; }
    public string Chave { get; set; }
}