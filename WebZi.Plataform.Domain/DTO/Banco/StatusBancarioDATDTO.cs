namespace WebZi.Plataform.Domain.DTO.Banco;

public class StatusBancarioDATDTO
{
    /// <summary>
    /// P = PAGO, A = ABERTO
    /// </summary>
    public string Status { get; set; } = "A";

    public string SituacaoDat { get; set; }

    public string NomePagante { get; set; }

    public string DataVencimento { get; set; }

    public string DataPagamento { get; set; }

    public decimal? Valor { get; set; }
}
