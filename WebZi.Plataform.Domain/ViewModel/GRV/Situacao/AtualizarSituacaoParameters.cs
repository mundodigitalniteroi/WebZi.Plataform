namespace WebZi.Plataform.Domain.ViewModel.GRV.Situacao;

public class AtualizarSituacaoParameters
{
    public int IdentificadorProcesso { get; set; }
    public int IdentificadorUsuario { get; set; }
    public string StatusId { get; set; }
    public byte MotivoId { get; set; }
    public string DescricaoDoMotivo { get; set; }
}
