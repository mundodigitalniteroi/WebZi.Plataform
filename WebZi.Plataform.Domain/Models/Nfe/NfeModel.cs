using WebZi.Plataform.Domain.Models.Usuario;

namespace WebZi.Plataform.Domain.Models.Nfe
{
    public class NfeModel
    {
        public int NfeId { get; set; }

        public int GrvId { get; set; }

        public int? FaturamentoServicoTipoVeiculoId { get; set; }

        public string IdentificadorNota { get; set; }

        public int? NfeComplementarId { get; set; }

        public int UsuarioCadastroId { get; set; }

        public string Cnpj { get; set; }

        public string Numero { get; set; }

        public string CodigoVerificacao { get; set; }

        public int? CodigoRetorno { get; set; }

        public string Url { get; set; }

        /// <summary>
        /// C: Cadastro;
        /// A: Aguardando Processamento (envio da solicitação com sucesso, para a Prefeitura);
        /// P: Processado (download da Nfe e atualização da Nfe no Sistema concluídos com sucesso);
        /// E: Erro (quando a Prefeitura indicou algum problema);
        /// R: Reprocessar (marcação manual para o envio de uma nova solicitação de Nfe para o mesmo GRV, esta opção gera um novo registro de Nfe);
        /// S: ReproceSsado (conclusão do reprocessamento);
        /// I: Inválido;
        /// N: CaNcelado;
        /// M: Cadastro Manual.
        /// Z: Temporario (Status temporario para registro da NFe)
        /// </summary>
        public string Status { get; set; } = "C";

        public string StatusNfe { get; set; }

        public DateTime? DataEmissao { get; set; }

        public DateTime DataCadastro { get; set; }

        public DateTime? DataAlteracao { get; set; }

        public string NumeroRps { get; set; }

        public string NumeroNotaFiscal { get; set; }

        public string CaminhoXmlNotaFiscal { get; set; }

        public string Referencia { get; set; }

        public string SerieRps { get; set; }
        
        public ICollection<NfeFaturamentoComposicaoModel> NfeFaturamentoComposicao { get; set; }

        //public virtual TbDepGrv Grv { get; set; }

        //public virtual ICollection<TbDepNfe> InverseNfeComplementar { get; set; } = new List<TbDepNfe>();

        //public virtual TbDepNfe NfeComplementar { get; set; }

        //public virtual TbDepNfeStatusDescricao StatusNavigation { get; set; }

        //public virtual ICollection<TbDepAlterdataDocumento> TbDepAlterdataDocumentos { get; set; } = new List<TbDepAlterdataDocumento>();

        //public virtual ICollection<TbDepNfeFaturamentoComposicao> TbDepNfeFaturamentoComposicaos { get; set; } = new List<TbDepNfeFaturamentoComposicao>();

        //public virtual ICollection<TbDepNfeImagen> TbDepNfeImagens { get; set; } = new List<TbDepNfeImagen>();

        //public virtual ICollection<TbDepNfeMensagen> TbDepNfeMensagens { get; set; } = new List<TbDepNfeMensagen>();

        //public virtual ICollection<TbDepNfeNotaFiscal> TbDepNfeNotaFiscals { get; set; } = new List<TbDepNfeNotaFiscal>();

        //public virtual ICollection<TbDepNfeRetornoSolicitacao> TbDepNfeRetornoSolicitacaos { get; set; } = new List<TbDepNfeRetornoSolicitacao>();
        public NfeStatusOperacaoModel StatusModel { get; set; }
        public virtual UsuarioModel UsuarioCadastro { get; set; }
    }
}