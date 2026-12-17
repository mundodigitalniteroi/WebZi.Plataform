using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebZi.Plataform.Domain.Models.Nfe;

namespace WebZi.Plataform.Data.Mappings.Nfe;

public class NfeStatusOperacaoMap : IEntityTypeConfiguration<NfeStatusOperacaoModel>
{
    public void Configure(EntityTypeBuilder<NfeStatusOperacaoModel> builder)
    {
        builder.ToTable("tb_dep_nfe_status_descricao", "dbo")
            .HasKey(x => x.Status);

        builder.Property(x => x.Status)
                .HasColumnName("status")    
                .HasMaxLength(1)
                .IsRequired()
                .IsFixedLength();

        builder.Property(e => e.Descricao)
            .HasColumnName("descricao")
            .IsUnicode(false)
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(e => e.Explicacao)
            .HasColumnName("explicacao")
            .IsUnicode(false)
            .HasMaxLength(150)
            .IsRequired();
    }
}
