using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebZi.Plataform.Domain.ViewModel.Leilao;

namespace WebZi.Plataform.Domain.DTO.GRV;

public class GrvLeilaoVinculadoDTO
{
    public int LeilaoId { get; set; }
    public string Name { get; set; }
    public string DataLeilao { get; set; }
    public string Lote { get; set; }
    public string StatusLote { get; set; }
}
