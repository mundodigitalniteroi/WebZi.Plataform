namespace WebZi.Plataform.Domain.Enums
{
    public static class MensagemPadraoEnum
    {
        public const string NaoEncontradoAtendimento = "Atendimento inexistente";

        public static readonly string NaoEncontradoCliente = "Cliente inexistente";
        public static readonly string NaoEncontradoClienteAssociado = "Este Cliente associado não existe";
        public static readonly string NaoEncontradoDepositoAssociado = "Este Depósito associado não existe";

        public static readonly string NaoEncontradoAssociacaoClienteDeposito =
            "Este Cliente e Depósito não são associados";

        public static readonly string NaoEncontradoDeposito = "Depósito inexistente";

        public static readonly string NaoEncontradoFaturamento = "Faturamento inexistente";

        public static readonly string NaoEncontradoFaturamentoProduto = "Código do Produto inexistente";

        public static readonly string NaoEncontradoGrv = "Processo inexistente";
        public static readonly string NaoEncontradoNfe = "Nota Fiscal inexistente";

        public static readonly string NaoEncontradoStatusOperacao = "Status da Operação inexistente";

        public static readonly string NaoEncontradoUsuario = "Usuário inexistente";

        public static readonly string IdentificadorAtendimentoInvalido = "Identificador do Atendimento inválido";

        public static readonly string IdentificadorAutoridadeResponsavelInvalido =
            "Identificador da Autoridade Responsável inválido";

        public static readonly string IdentificadorClienteInvalido = "Identificador do Cliente inválido";

        public static readonly string IdentificadorCorInvalido = "Identificador da Cor inválido";

        public static readonly string IdentificadorDepositoInvalido = "Identificador do Depósito inválido";

        public static readonly string IdentificadorFaturamentoInvalido = "Identificador do Faturamento inválido";

        public static readonly string IdentificadorTipoMeioCobrancaInvalido =
            "Identificador da Forma de Pagamento inválido";

        public static readonly string IdentificadorGrvInvalido = "Identificador do Processo inválido";

        public static readonly string IdentificadorMarcaModeloInvalido = "Identificador da Marca/Modelo inválido";

        public static readonly string IdentificadorMotivoApreensaoInvalido =
            "Identificador do Motivo da Apreensão inválido";

        public static readonly string IdentificadorReboqueInvalido = "Identificador do Reboque inválido";
        public static readonly string ReboqueJaEstaCadastrado = "Este reboque já foi cadastrado";
        public static readonly string ReboquistaJaEstaCadastrado = "Este reboquista já foi cadastrado";

        public static readonly string IdentificadorReboquistaInvalido = "Identificador do Reboquista inválido";

        public static readonly string IdentificadorTipoVeiculoInvalido = "Identificador do Tipo de Veículo inválido";

        public static readonly string IdentificadorUsuarioInvalido = "Identificador do Usuário inválido";

        public static readonly string InformeCodigoProduto = "Informe o Código do Produto";

        public static readonly string InformeNumeroProcesso = "Informe o Número do Processo";

        public static readonly string NumeroProcessoInvalido = "Número do Processo inválido";

        public static readonly string UsuarioSemPermissaoAcessoClienteDeposito =
            "Usuário sem permissão de acesso ao Cliente e Depósito";

        public static readonly string UsuarioSemPermissaoAcessoCliente = "Usuário sem permissão de acesso ao Cliente";
        public static readonly string UsuarioSemPermissaoAcessoDeposito = "Usuário sem permissão de acesso ao Depósito";

        public static readonly string UsuarioSemPermissaoAcessoGrv = "Usuário sem permissão de acesso ao Processo";

        public const string ErroInternoPadrao =
            "Não foi possível concluir a solicitação no momento. Por favor, tente novamente em alguns instantes.";

        public const string ServicoIndisponivelPadrao =
            "Este serviço está temporariamente indisponível no momento. Por favor, tente novamente em alguns instantes.";

        public const string ErroOperacaoPadrao =
            "Não foi possível processar a operação solicitada. Verifique os dados informados ou tente novamente em instantes.";
        public const string ErroNaAplicacaoExterna =
            "Não foi possível concluir a operação na aplicação externa. Verifique os dados informados ou tente novamente em instantes.";
    }
}