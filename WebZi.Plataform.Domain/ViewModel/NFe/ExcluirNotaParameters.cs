using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace WebZi.Plataform.Domain.ViewModel.NFe;

public class ExcluirNotaParameters
{
    [JsonIgnore]
    [Required(ErrorMessage = "Propriedade necessaria")]
    public int NfeId { get; set; }
    [Required(ErrorMessage = "Propriedade necessaria")]
    public int IdentificadorProcesso { get; set; }
}
