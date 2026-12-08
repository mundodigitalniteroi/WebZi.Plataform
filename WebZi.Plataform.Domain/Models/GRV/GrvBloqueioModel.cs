using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WebZi.Plataform.Domain.Models.GRV;

public class GrvBloqueioModel
{
    public int IdGrvBloqueio { get; set; }
    public int IdGrv { get; set; }
    public char IdStatusOperacaoAnterior { get; set;}
    public byte IdGrvBloqueioMotivo { get; set; }
    public int IdUsuarioCadastro { get; set; }
    public int IdUsuarioAlteracao { get; set; }
    public string Motivo { get; set; }
    public DateTime DataCadastro { get; set; }
    public DateTime? DataAlteracao { get; set; }

    public GrvBloqueioMotivosModel GrvBloqueioMotivosModel { get; }
}
