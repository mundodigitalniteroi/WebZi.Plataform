using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebZi.Plataform.Domain.Models.Banco;

namespace WebZi.Plataform.Data.Mappings.Banco
{
    public class FaturamentoDatMap : IEntityTypeConfiguration<FaturamentoDatModel>
    {
        public void Configure(EntityTypeBuilder<FaturamentoDatModel> builder)
        {
            builder
                .ToTable("tb_dep_faturamento_dat", "dbo")
                .HasKey(e => e.FaturamentoDatId);

            builder.Property(e => e.FaturamentoDatId)
                .HasColumnName("id_faturamento_dat")
                .ValueGeneratedOnAdd();

            builder.Property(e => e.FaturamentoId)
                .IsRequired()
                .HasColumnName("id_faturamento");

            builder.Property(e => e.UsuarioCadastroId)
                .IsRequired()
                .HasColumnName("id_usuario_cadastro");

            builder.Property(e => e.SegundaVia)
                .IsRequired()
                .HasColumnName("segunda_via");

            // P = PAGO, A = ABERTO, C = CANCELADO
            builder.Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(1)
                .IsUnicode(false)
                .IsFixedLength()
                .HasDefaultValue("A")
                .HasColumnName("status");

            #region Dados do Documento DAT
            builder.Property(e => e.TituloDocumento).HasMaxLength(200).HasColumnName("titulo_documento");
            builder.Property(e => e.NumeroDocumentoDat).HasMaxLength(50).HasColumnName("numero_documento_dat");
            builder.Property(e => e.NumeroProcesso).HasMaxLength(50).HasColumnName("numero_processo");
            builder.Property(e => e.DataDocumento).HasColumnType("smalldatetime").HasColumnName("data_documento");
            builder.Property(e => e.DataVencimento).HasColumnType("smalldatetime").HasColumnName("data_vencimento");
            builder.Property(e => e.DataPagamento).HasColumnType("smalldatetime").HasColumnName("data_pagamento");
            builder.Property(e => e.Referencia).HasMaxLength(50).HasColumnName("referencia");
            builder.Property(e => e.TipoSaldo).HasMaxLength(50).HasColumnName("tipo_saldo");
            builder.Property(e => e.PdfUrl).HasMaxLength(1000).HasColumnName("pdf_url");
            #endregion Dados do Documento DAT

            #region Dados do Cedente
            builder.Property(e => e.CedenteRazaoSocial).HasMaxLength(200).HasColumnName("cedente_razao_social");
            builder.Property(e => e.CedenteSigla).HasMaxLength(50).HasColumnName("cedente_sigla");
            builder.Property(e => e.CedenteCnpj).HasMaxLength(20).HasColumnName("cedente_cnpj");
            #endregion Dados do Cedente

            #region Dados do Sacado / Contribuinte
            builder.Property(e => e.SacadoNome).HasMaxLength(200).HasColumnName("sacado_nome");
            builder.Property(e => e.SacadoCpfCnpj).HasMaxLength(20).HasColumnName("sacado_cpf_cnpj");
            builder.Property(e => e.SacadoEndereco).HasMaxLength(300).HasColumnName("sacado_endereco");
            builder.Property(e => e.SacadoCep).HasMaxLength(10).HasColumnName("sacado_cep");
            builder.Property(e => e.SacadoCidade).HasMaxLength(100).HasColumnName("sacado_cidade");
            builder.Property(e => e.SacadoUf).HasMaxLength(2).IsFixedLength().HasColumnName("sacado_uf");
            #endregion Dados do Sacado / Contribuinte

            #region Dados do Serviço
            builder.Property(e => e.ServicoCodigo).HasColumnName("servico_codigo");
            builder.Property(e => e.ServicoDescricao).HasMaxLength(500).HasColumnName("servico_descricao");
            builder.Property(e => e.ServicoRotuloCompleto).HasMaxLength(500).HasColumnName("servico_rotulo_completo");
            #endregion Dados do Serviço

            #region Discriminação do ISS
            builder.Property(e => e.PossuiIss).HasColumnName("possui_iss");
            builder.Property(e => e.IssAliquotaPercentual).HasColumnType("decimal(9,4)").HasColumnName("iss_aliquota_percentual");
            builder.Property(e => e.IssPercentualBaseServico).HasColumnType("decimal(9,4)").HasColumnName("iss_percentual_base_servico");
            builder.Property(e => e.IssValorBaseServicoDesconto).HasColumnType("decimal(18,2)").HasColumnName("iss_valor_base_servico_desconto");
            builder.Property(e => e.IssValorRetido).HasColumnType("decimal(18,2)").HasColumnName("iss_valor_retido");
            builder.Property(e => e.IssTextoReferencia).HasMaxLength(500).HasColumnName("iss_texto_referencia");
            #endregion Discriminação do ISS

            #region Valores do Documento
            builder.Property(e => e.ValorDocumento).HasColumnType("decimal(18,2)").HasColumnName("valor_documento");
            builder.Property(e => e.DescontoAbatimento).HasColumnType("decimal(18,2)").HasColumnName("desconto_abatimento");
            builder.Property(e => e.OutrasDeducoes).HasColumnType("decimal(18,2)").HasColumnName("outras_deducoes");
            builder.Property(e => e.JurosMultas).HasColumnType("decimal(18,2)").HasColumnName("juros_multas");
            builder.Property(e => e.OutrosAcrescimos).HasColumnType("decimal(18,2)").HasColumnName("outros_acrescimos");
            builder.Property(e => e.ValorCobrado).HasColumnType("decimal(18,2)").HasColumnName("valor_cobrado");
            #endregion Valores do Documento

            #region Dados para Pagamento e Arrecadação
            builder.Property(e => e.LinhaDigitavel).HasMaxLength(100).HasColumnName("linha_digitavel");
            builder.Property(e => e.CodigoBarras).HasMaxLength(100).HasColumnName("codigo_barras");
            builder.Property(e => e.PixCopiaECola).HasColumnName("pix_copia_e_cola");
            builder.Property(e => e.TxId).HasMaxLength(100).HasColumnName("tx_id");
            builder.Property(e => e.QrCodeBase64).HasColumnName("qr_code_base64");
            builder.Property(e => e.QrCode).HasColumnName("qr_code");
            #endregion Dados para Pagamento e Arrecadação

            #region Instruções
            builder.Property(e => e.Instrucoes).HasColumnName("instrucoes");
            #endregion Instruções

            builder.HasOne(d => d.Faturamento)
                .WithMany(p => p.ListagemDat)
                .HasForeignKey(d => d.FaturamentoId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        }
    }
}
