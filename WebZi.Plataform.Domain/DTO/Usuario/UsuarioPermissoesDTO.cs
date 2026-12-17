using WebZi.Plataform.Domain.DTO.Sistema;

namespace WebZi.Plataform.Domain.DTO.Usuario
{
    public class UsuarioPermissoesDTO
    {
        public MensagemDTO Mensagem { get; set; } = new();
        public string Login { get; set; }
        public bool PermissaoLiberacaoEspecial { get; set; }
        public bool PermiteAplicarDesconto { get; set; }
        public bool PermiteFaturamentoRetroativo { get; set; }
    }
}
