using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebZi.Plataform.Domain.Models.GRV;

namespace WebZi.Plataform.Data.Mappings.GRV;

public class GrvBloqueioMap : IEntityTypeConfiguration<GrvBloqueioModel>
{
    public void Configure(EntityTypeBuilder<GrvBloqueioModel> builder)
    { 
        builder.ToTable("tb_dep_grv_bloqueio", "dbo")
            .HasKey(x => x.IdGrvBloqueio);


        builder.Property(x => x.IdGrvBloqueio)
            .HasColumnName("id_grv_bloqueio")
            .ValueGeneratedOnAdd()
            .IsRequired();
    
        builder.Property(x => x.IdGrv)
            .HasColumnName("id_grv")
            .IsRequired();

        builder.Property(x => x.IdStatusOperacaoAnterior)
            .HasColumnName("id_status_operacao_anterior")
            .IsRequired();

        builder.Property(x => x.IdGrvBloqueioMotivo)
            .HasColumnName("id_grv_bloqueio_motivo")
            .IsRequired();

        builder.Property(x => x.IdUsuarioCadastro)
            .HasColumnName("id_usuario_cadastro")
            .IsRequired();
        builder.Property(x => x.IdUsuarioAlteracao)
            .HasColumnName("id_usuario_alteracao");

        builder.Property(x => x.Motivo)
            .HasColumnName("motivo")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.DataCadastro)
            .HasColumnName("data_cadastro")
            .IsRequired();
        builder.Property(x => x.DataAlteracao)
            .HasColumnName("data_alteracao");
    }
}
