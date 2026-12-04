using System.ComponentModel.DataAnnotations;
using WebZi.Plataform.Domain.ViewModel.Atendimento;
using WebZi.Plataform.Domain.ViewModel.GGV;

namespace WebZi.Plataform.Domain.ViewModel.Liberacao
{
    public class EntregaParameters
    {
        [Required(ErrorMessage = "Propriedade obrigatória")]
        public int IdentificadorProcesso { get; set; }

        public int? IdentificadorAtendimento { get; set; }

        [Required(ErrorMessage = "Propriedade obrigatória")]
        public int IdentificadorUsuario { get; set; }

        // [Required(ErrorMessage = "Propriedade obrigatória")]
        public byte IdentificadorTipoLiberacao { get; set; }

        public string NumeroAlvaraLiberacao { get; set; }
        public FormaLiberacaoParameters? FormaLiberacao { get; set; }
        public LiberacaoEspecialParameters? LiberacaoEspecial { get; set; }
        public List<EquipamentoOpcionalParameters>? ListagemEquipamentoOpcional { get; set; } = null;
        public string FlagObjeto { get; set; } = "N";
        public int? IdentificadorSaidaReparo { get; set; }
        public byte[] ResponsavelFoto { get; set; }
    }
}