using System.ComponentModel.DataAnnotations;

namespace WebZi.Plataform.Domain.ViewModel.GRV.Atualizar
{
    public class GrvAtualizarStatusParameters
    {
        public List<int> IdentificadoresProcesso { get; set; }

        public List<string> NumerosProcesso { get; set; }

        public int? IdentificadorCliente { get; set; }

        [Required(ErrorMessage = "Informe o Identificador do Status de Operação")]
        public string IdentificadorStatusOperacao { get; set; }
    }
}
