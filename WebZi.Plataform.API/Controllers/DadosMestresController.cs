using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Data.Services.Documento;
using WebZi.Plataform.Data.Services.Faturamento;
using WebZi.Plataform.Data.Services.GGV;
using WebZi.Plataform.Data.Services.Servico;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Veiculo;
using WebZi.Plataform.Data.Services.Vistorias;
using WebZi.Plataform.Domain.DTO.Atendimento;
using WebZi.Plataform.Domain.DTO.Banco;
using WebZi.Plataform.Domain.DTO.Documento;
using WebZi.Plataform.Domain.DTO.Faturamento;
using WebZi.Plataform.Domain.DTO.GRV;
using WebZi.Plataform.Domain.DTO.GRV.Pesquisa;
using WebZi.Plataform.Domain.DTO.Servico;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.DTO.Veiculo;
using WebZi.Plataform.Domain.DTO.Vistoria;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Data.Services.ClienteDeposito;
using WebZi.Plataform.Data.Services;
using WebZi.Plataform.Data.Services.AutoridadeDivisoes;
using WebZi.Plataform.Data.Services.Liberacao;
using WebZi.Plataform.Data.Services.LiberacaoEspecial;
using WebZi.Plataform.Domain.DTO.Liberacao;
using WebZi.Plataform.Data.Services.Usuario;

namespace WebZi.Plataform.API.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class DadosMestresController : ControllerBase
    {
        private readonly IServiceProvider _provider;

        public DadosMestresController(IServiceProvider provider)
        {
            _provider = provider;
        }

        [HttpGet("ListarAssinaturaCondutor")]
        // TODO: [Authorize]
        public async Task<ActionResult<TabelaGenericaListDTO>> ListarAssinaturaCondutor()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TabelaGenericaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TabelaGenericaService>()
                    .ListToViewModelAsync("GRV_ASSINATURA_CONDUTOR");

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoRestricao")]
        // TODO: [Authorize]
        public async Task<ActionResult<TabelaGenericaListDTO>> ListarTipoRestricao()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TabelaGenericaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TabelaGenericaService>()
                    .ListToViewModelAsync("DETRANRJ_TIPO_RESTRICAO");

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }


        [HttpGet("ListarTipoLiberacaoEspecial")]
        // TODO: [Authorize]
        public async Task<ActionResult<TipoLiberacaoEspecialListDTO>> ListarTipoLiberacaoEspecial(
            int identificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TipoLiberacaoEspecialListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<LiberacaoEspecialService>()
                    .ListTipoLiberacaoAsync(identificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }


        [HttpGet("ListarAutoridadeResponsavel")]
        // TODO: [Authorize]
        public async Task<ActionResult<AutoridadeResponsavelListDTO>> ListarAutoridadeResponsavel(
            int? identificadorDeposito, string? UF, string? nomeAutoridade, int skip, int take)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AutoridadeResponsavelListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListAutoridadesResponsaveisUfOuDepositoAsync(identificadorDeposito, UF, nomeAutoridade, skip,
                        take);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarCor")]
        // TODO: [Authorize]
        public async Task<ActionResult<CorListDTO>> ListarCor(string Cor)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            CorListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<SistemaService>()
                    .ListarCorAsync(Cor);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarEnquadramentoInfracao")]
        // TODO: [Authorize]
        public async Task<ActionResult<EnquadramentoInfracaoListDTO>> ListarEnquadramentoInfracao()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            EnquadramentoInfracaoListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListEnquadramentoInfracaoAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarEquipamentoOpcional")]
        // TODO: [Authorize]
        public async Task<ActionResult<EquipamentoOpcionalListDTO>> ListarEquipamentoOpcional(
            byte IdentificadorTipoVeiculo)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            EquipamentoOpcionalListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VeiculoService>()
                    .ListEquipamentoOpcionalAsync(IdentificadorTipoVeiculo);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarEquipamentoOpcionalETipoVeiculo")]
        // TODO: [Authorize]
        public async Task<ActionResult<EquipamentoOpcionalListDTO>> ListarEquipamentoOpcionalETipoVeiculo()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            EquipamentoOpcionalListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VeiculoService>()
                    .ListarEquipamentoOpcionalETipoVeiculo();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarEstadoGeralVeiculo")]
        // TODO: [Authorize]
        public async Task<ActionResult<TabelaGenericaListDTO>> ListarEstadoGeralVeiculo()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TabelaGenericaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TabelaGenericaService>()
                    .ListToViewModelAsync("VISTORIA_ESTADO_GERAL_VEICULO");

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarItensParaPesquisa")]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvPesquisaDadosMestresDTO>> ListarItensParaPesquisa(int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            GrvPesquisaDadosMestresDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListItemPesquisaAsync(IdentificadorUsuario);

                return StatusCode((int)HtmlStatusCodeEnum.Ok, ResultView);
            }
            catch (Exception ex)
            {
                MensagemDTO error = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)error.HtmlStatusCode, error);
            }
        }

        [HttpGet("ListarMarcaModelo")]
        // TODO: [Authorize]
        public async Task<ActionResult<MarcaModeloListDTO>> ListarMarcaModelo(string? MarcaModelo)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MarcaModeloListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VeiculoService>()
                    .ListMarcaModeloAsync(MarcaModelo);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarMotivoApreensao")]
        // TODO: [Authorize]
        public async Task<ActionResult<MotivoApreensaoListDTO>> ListarMotivoApreensao()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MotivoApreensaoListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListMotivoApreensaoAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarOrgaoEmissor")]
        // TODO: [Authorize]
        public async Task<ActionResult<OrgaoEmissorListDTO>> ListarOrgaoEmissor(string UF)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            OrgaoEmissorListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<DocumentoService>()
                    .ListOrgaoEmissorAsync(UF);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTodosOsOrgoesEmissores")]
        // TODO: [Authorize]
        public async Task<ActionResult<OrgaoEmissorListDTO>> ListarTodosOsOrgoesEmissores()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            OrgaoEmissorListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<DocumentoService>()
                    .ListarTodosOsOrgoesEmissoresAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarProduto")]
        // TODO: [Authorize]
        public async Task<ActionResult<FaturamentoProdutoListDTO>> ListarProduto()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            FaturamentoProdutoListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<FaturamentoService>()
                    .ListProdutosAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarQualificacaoResponsavel")]
        // TODO: [Authorize]
        public async Task<ActionResult<QualificacaoResponsavelListDTO>> ListarQualificacaoResponsavel()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            QualificacaoResponsavelListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .ListQualificacaoResponsavelAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarReboque")]
        // TODO: [Authorize]
        public async Task<ActionResult<ReboqueListDTO>> ListarReboque(int IdentificadorCliente,
            int IdentificadorDeposito)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ReboqueListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<ServicoService>()
                    .ListReboqueAsync(IdentificadorCliente, IdentificadorDeposito);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }


        [HttpGet("ListarSituacaoChassi")]
        // TODO: [Authorize]
        public async Task<ActionResult<VistoriaSituacaoChassiListDTO>> ListarSituacaoChassi()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            VistoriaSituacaoChassiListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VistoriaService>()
                    .ListSituacaoChassiAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarStatusOperacao")]
        // TODO: [Authorize]
        public async Task<ActionResult<StatusOperacaoListDTO>> ListarStatusOperacao(CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            StatusOperacaoListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListStatusOperacaoAsync(ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarBloqueioMotivos")]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvBloqueioMotivosListDTO>> ListarBloqueioMotivos(CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            GrvBloqueioMotivosListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListagemBloqueioMotivosAsync(ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarStatusVistoria")]
        // TODO: [Authorize]
        public async Task<ActionResult<VistoriaStatusListDTO>> ListarStatusVistoria()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            VistoriaStatusListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VistoriaService>()
                    .ListStatusVistoriaAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoAvaria")]
        // TODO: [Authorize]
        public async Task<ActionResult<TipoAvariaListDTO>> ListarTipoAvaria()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TipoAvariaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TipoAvariaService>()
                    .ListTipoAvariaAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoCadastroFotoGGV")]
        // TODO: [Authorize]
        public async Task<ActionResult<TabelaGenericaListDTO>> ListarTipoCadastroFotoGGV()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TabelaGenericaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TabelaGenericaService>()
                    .ListToViewModelAsync("GGV_TIPO_CADASTRO_FOTO");

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoDirecao")]
        // TODO: [Authorize]
        public async Task<ActionResult<TabelaGenericaListDTO>> ListarTipoDirecao()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TabelaGenericaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TabelaGenericaService>()
                    .ListToViewModelAsync("VISTORIA_TIPO_DIRECAO");

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoMeioCobranca")]
        // TODO: [Authorize]
        public async Task<ActionResult<TipoMeioCobrancaListDTO>> ListarTipoMeioCobranca(CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TipoMeioCobrancaListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<TipoMeioCobrancaService>()
                    .ListAsync(ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoVeiculo")]
        // TODO: [Authorize]
        public async Task<ActionResult<TipoVeiculoListDTO>> ListarTipoVeiculo()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TipoVeiculoListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<VeiculoService>()
                    .ListTipoVeiculoAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarTipoRegistro")]
        // TODO: [Authorize]
        public async Task<ActionResult<TipoRegistroListDTO>> ListarTipoRegistro()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            TipoRegistroListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListTipoRegistroAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarReboquePorIdentificador")]
        // TODO: [Authorize]
        public async Task<ActionResult<ReboqueListDTO>> SelecionarReboquePorIdentificador(int IdentificadorReboque)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ReboqueListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<ServicoService>()
                    .GetReboqueByIdAsync(IdentificadorReboque);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarReboquePorPlaca")]
        // TODO: [Authorize]
        public async Task<ActionResult<ReboqueListDTO>> SelecionarReboquePorPlaca(string Placa,
            int IdentificadorCliente, int IdentificadorDeposito)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ReboqueListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<ServicoService>()
                    .GetReboqueByPlacaAsync(Placa, IdentificadorCliente, IdentificadorDeposito);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarClientesDepositos")]
        public async Task<ActionResult<ClienteDepositoFlagParcelamentoDTO>> SelecionarClientesDepositos(
            int idetificadorClienteId, int idetificadorDepositoId)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ClienteDepositoFlagParcelamentoDTO ResultView = new();
            try
            {
                ResultView = await _provider
                    .GetService<ClienteDepositoService>()
                    .GetClienteDepositoFlagParcelamento(idetificadorClienteId, idetificadorDepositoId);

                if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    ResultView.Mensagem = ResultView.Mensagem;
                    return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
                }

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);
                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarAutoridadesDivisoes")]
        // TODO: [Authorize]
        public async Task<ActionResult<AutoridadesDivisoesListDTO>> ListarAutoridadesDivisoes()
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AutoridadesDivisoesListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<AutoridadeDivisoesService>()
                    .ListAutoridadeDivisoesAsync();

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }
    }
}