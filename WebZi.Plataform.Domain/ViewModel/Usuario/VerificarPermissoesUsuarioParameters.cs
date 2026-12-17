using System.ComponentModel.DataAnnotations;

namespace WebZi.Plataform.Domain.ViewModel.Usuario
{
    public class VerificarPermissoesUsuarioParameters
    {
        [Required(ErrorMessage = "É necessário informar o Login")]
        public string Login { get; set; }

        [Required(ErrorMessage = "É necessário informar a Senha")]
        public string Password { get; set; }
    }
}
