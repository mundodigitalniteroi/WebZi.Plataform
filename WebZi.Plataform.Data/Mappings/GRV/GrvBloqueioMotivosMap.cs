
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebZi.Plataform.Domain.Models.GRV;

namespace WebZi.Plataform.Data.Mappings.GRV;

public class GrvBloqueioMotivosMap : IEntityTypeConfiguration<GrvBloqueioMotivosModel>
{
    public void Configure(EntityTypeBuilder<GrvBloqueioMotivosModel> builder)
    {

        builder.ToTable("tb_dep_grv_bloqueio_motivos", "dbo")
            .HasKey(x => x.IdGrvBloqueioMotivo);

        builder.Property(x => x.IdGrvBloqueioMotivo)
            .HasColumnName("id_grv_bloqueio_motivo")
            .ValueGeneratedOnAdd()
            .IsRequired();

        builder.Property(x => x.IdUsuarioCadastro)
            .HasColumnName("id_usuario_cadastro")
            .IsRequired();
        builder.Property(x => x.IdUsuarioAlteracao)
            .HasColumnName("id_usuario_alteracao");

        builder.Property(x => x.Descricao)
            .HasColumnName("descricao")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.Tipo)
            .HasColumnName("tipo")
            .HasMaxLength(1)
            .IsRequired();

        builder.Property(x => x.FlagAtivo)
            .HasColumnName("flag_ativo")
            .HasMaxLength(1)
            .IsRequired();

        builder.Property(x => x.DataCadastro)
            .HasColumnName("data_cadastro")
            .IsRequired();
        builder.Property(x => x.DataAlteracao)
            .HasColumnName("data_alteracao");
    }
}
