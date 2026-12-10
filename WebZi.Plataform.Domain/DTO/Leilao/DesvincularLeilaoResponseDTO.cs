using WebZi.Plataform.Domain.DTO.Sistema;

namespace WebZi.Plataform.Domain.DTO.Leilao
{
    public class DesvincularLeilaoResponseDTO
    {
        public MensagemDTO Mensagem { get; set; } = new();

        public string IdentificadorStatusOperacao { get; set; }

        public string StatusOperacao { get; set; }
    }
}
