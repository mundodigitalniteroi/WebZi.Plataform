using WebZi.Plataform.Domain.DTO.Sistema;

namespace WebZi.Plataform.Domain.DTO.Banco;

public class AtualizarStatusBancarioDATDTO
{
    public MensagemDTO Mensagem { get; set; } = new();

    /// <summary>
    /// P = PAGO, A = ABERTO
    /// </summary>
    public string Status { get; set; } = "A";

    public string SituacaoDat { get; set; }

    public string NomePagante { get; set; }

    public DateTime? DataPagamento { get; set; }
}
