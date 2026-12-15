using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WebZi.Plataform.Domain.DTO.WebServices.Nfe;

public class NfeServicosFaturamentoDTO
{
    public int identificadorServico { get; set; }
    public string? Servico { get; set; }
    public decimal? Valor { get; set; }
}
