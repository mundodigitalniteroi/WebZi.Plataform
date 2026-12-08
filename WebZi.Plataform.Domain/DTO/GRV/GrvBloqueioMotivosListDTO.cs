using WebZi.Plataform.Domain.DTO.Sistema;

namespace WebZi.Plataform.Domain.DTO.GRV;

public class GrvBloqueioMotivosListDTO
{
    public MensagemDTO Mensagem { get; set; }
    public List<GrvBloqueioMotivosDTO> Listagem { get; set; }
}
