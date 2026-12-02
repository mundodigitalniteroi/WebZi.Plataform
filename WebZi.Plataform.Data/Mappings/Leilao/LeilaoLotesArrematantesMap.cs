using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebZi.Plataform.Domain.Models.Leilao;

namespace WebZi.Plataform.Data.Mappings.Leilao
{
    public class LeilaoLotesArrematantesMap : IEntityTypeConfiguration<LeilaoLotesArrematantesModel>
    {
        public void Configure(EntityTypeBuilder<LeilaoLotesArrematantesModel> builder)
        {
            builder
                .ToTable("tb_leilao_lotes_arrematantes", "dbo")
                .HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnName("id")
                .ValueGeneratedOnAdd();

            builder.Property(x => x.GrvId)
                .HasColumnName("id_grv");

            builder.Property(x => x.NumeroProcesso)
                .HasColumnName("numero_processo");

            builder.Property(x => x.NumeroBoleto)
                .HasColumnName("numero_boleto");

            builder.Property(x => x.NotaArrematacao)
                .HasColumnName("nota_arrematacao");

            builder.Property(x => x.Cartela)
                .HasColumnName("cartela");

            builder.Property(x => x.Status)
                .HasColumnName("status");

            builder.Property(x => x.Lote)
                .HasColumnName("lote");

            builder.Property(x => x.Leilao)
                .HasColumnName("leilao");

            builder.Property(x => x.Placa)
                .HasColumnName("placa");

            builder.Property(x => x.Chassi)
                .HasColumnName("chassi");

            builder.Property(x => x.NomeArrematante)
                .HasColumnName("nome_arrematante");

            builder.Property(x => x.Cpf)
                .HasColumnName("cpf");

            builder.Property(x => x.Cnpj)
                .HasColumnName("cnpj");

            builder.Property(x => x.Fone1)
                .HasColumnName("fone_1");

            builder.Property(x => x.Fone2)
                .HasColumnName("fone_2");

            builder.Property(x => x.Email)
                .HasColumnName("email");

            builder.Property(x => x.Logradouro)
                .HasColumnName("logradouro");

            builder.Property(x => x.Numero)
                .HasColumnName("numero");

            builder.Property(x => x.Complemento)
                .HasColumnName("complemento");

            builder.Property(x => x.Bairro)
                .HasColumnName("bairro");

            builder.Property(x => x.Cidade)
                .HasColumnName("cidade");

            builder.Property(x => x.Estado)
                .HasColumnName("estado");

            builder.Property(x => x.Cep)
                .HasColumnName("cep");

            builder.Property(x => x.LinhaDigitavel)
                .HasColumnName("linha_digitavel");

            builder.Property(x => x.DataEmissaoBoleto)
                .HasColumnName("data_emissao_boleto");

            builder.Property(x => x.DataVencimentoBoleto)
                .HasColumnName("data_vencimento_boleto");

            builder.Property(x => x.DataPagamentoBoleto)
                .HasColumnName("data_pagamento_boleto");

            builder.Property(x => x.Avaliacao)
                .HasColumnName("avaliacao");

            builder.Property(x => x.Arrematacao)
                .HasColumnName("arrematacao");

            builder.Property(x => x.Descontos)
                .HasColumnName("descontos");

            builder.Property(x => x.TaxaAdministrativa)
                .HasColumnName("taxa_administrativa");

            builder.Property(x => x.OutrasTaxas)
                .HasColumnName("outras_taxas");

            builder.Property(x => x.TarifaBancaria)
                .HasColumnName("tarifa_bancaria");

            builder.Property(x => x.ValorTotal)
                .HasColumnName("valor_total");

            builder.Property(x => x.Iss)
                .HasColumnName("iss");

            builder.Property(x => x.Comissao)
                .HasColumnName("comissao");

            builder.Property(x => x.StatusCadastroClienteSap)
                .HasColumnName("status_cadastro_cliente_sap");

            builder.Property(x => x.StatusCadastroFb70Sap)
                .HasColumnName("status_cadastro_fb70_sap");

            builder.Property(x => x.IdDocumentoClienteSap)
                .HasColumnName("id_documento_cliente_sap");

            builder.Property(x => x.IdDocumentoFb70Sap)
                .HasColumnName("id_documento_fb70_sap");

            builder.Property(x => x.DataHoraCadastro)
                .HasColumnName("data_hora_cadastro");

            builder.Property(x => x.FlagConfirmado)
                .HasColumnName("flg_confirmado");

            builder.Property(x => x.DataNotaFiscal)
                .HasColumnName("data_nota_fiscal");

            builder.Property(x => x.ValorPago)
                .HasColumnName("valor_pago");

            builder.Property(x => x.LoteId)
                .HasColumnName("id_lote");

            builder.Property(x => x.MensagemErroFb70)
                .HasColumnName("msg_erro_fb_70");

            builder.Property(x => x.CodigoSapBanco)
                .HasColumnName("codigo_sap_banco");

            builder.HasOne(x => x.LoteModel)
                .WithMany()
                .HasForeignKey(x => x.LoteId);
        }
    }
}