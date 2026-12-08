
namespace WebZi.Plataform.Domain.Models.GRV;

public class GrvBloqueioMotivosModel
{
    public byte IdGrvBloqueioMotivo  { get; set; }
    public int IdUsuarioCadastro { get; set; }
    public int IdUsuarioAlteracao { get; set; }
    public string Descricao { get; set; }
    public char Tipo { get; set; }
    public char FlagAtivo { get; set; }
    public DateTime DataCadastro { get; set; }
    public DateTime? DataAlteracao { get; set; }
}
