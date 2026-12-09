using System.Text.Json.Serialization;

namespace WebZi.Plataform.Domain.ViewModel.GRV.Situacao;

public class AtualizarSituacaoParameters
{
    [JsonIgnore]
    public int IdentificadorProcesso { get; set; }
    [JsonIgnore]
    public int IdentificadorUsuario { get; set; }
    public string StatusId { get; set; }
    public byte MotivoId { get; set; }
    public string DescricaoDoMotivo { get; set; }
}
