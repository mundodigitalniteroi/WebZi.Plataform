using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NuGet.Protocol.Plugins;
using System.ComponentModel.DataAnnotations;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Services.Usuario;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.DRFA;
using WebZi.Plataform.Domain.DTO.Bucket;
using WebZi.Plataform.Domain.DTO.DRFA;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.GRV;
using WebZi.Plataform.Domain.DTO.GRV.Cadastro;
using WebZi.Plataform.Domain.DTO.GRV.Pesquisa;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Domain.ViewModel.GRV.Atualizar;
using WebZi.Plataform.Domain.ViewModel.GRV.Cadastro;
using WebZi.Plataform.Domain.ViewModel.GRV.Pesquisa;
using WebZi.Plataform.Domain.ViewModel.GRV.Situacao;

namespace WebZi.Plataform.API.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class GrvController : ControllerBase
    {
        private readonly IServiceProvider _provider;

        public GrvController(IServiceProvider provider)
        {
            _provider = provider;
        }

        [HttpPost("Cadastrar")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<ResultadoCadastroGrvDTO>> Cadastrar([FromBody] GrvParameters Grv,
            CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ResultadoCadastroGrvDTO ResultView = new();

            try
            {
                ResultView.Mensagem = await _provider
                    .GetService<GrvService>()
                    .CheckInformacoesPersistenciaAsync(Grv, ct);

                if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView.Mensagem);
                }

                if (ResultView.Mensagem.AvisosInformativos.Count > 0)
                {
                    return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView.Mensagem);
                }
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CreateGrvAsync(Grv, ct);

                if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView.Mensagem);
                }
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }

            return ResultView;
        }

        [HttpPut("Atualizar")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> Atualizar([FromBody] GrvAtualizarParameters Grv,
            CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .UpdateGrvAsync(Grv, ct);

                if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
                }
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }

            return ResultView;
        }

        [HttpPost("CadastrarAssinaturaAgente")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> CadastrarAssinaturaAgente([FromBody] BucketDTO Json)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CreateAssinaturaAgenteAsync(Json.IdentificadorTabelaOrigem, Json.IdentificadorUsuario,
                        Json.Imagem);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarAssinaturaCondutor")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> CadastrarAssinaturaCondutor([FromBody] BucketDTO Json)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CreateAssinaturaCondutorAsync(Json.IdentificadorTabelaOrigem, Json.IdentificadorUsuario,
                        Json.Imagem);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarDocumentoCondutor")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public ActionResult<MensagemDTO> CadastrarDocumentoCondutor(
            [FromBody] CondutorDocumentoParametersList ListagemDocumentoCondutor)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = _provider
                    .GetService<GrvService>()
                    .CreateDocumentosCondutor(ListagemDocumentoCondutor);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarFotos")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public ActionResult<MensagemDTO> CadastrarFotos([FromBody] FotoGrvParameters Fotos)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = _provider
                    .GetService<GrvService>()
                    .CreateFotos(Fotos);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarLacres")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> CadastrarLacres(int IdentificadorProcesso,
            int IdentificadorUsuario, [FromBody] List<string> ListagemLacre, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CreateLacresAsync(IdentificadorProcesso, IdentificadorUsuario, ListagemLacre, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirAssinaturaAgente")]
        // TODO: [Authorize]
        public async Task<ActionResult<MensagemDTO>> ExcluirAssinaturaAgente(int IdentificadorProcesso,
            int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteAssinaturaAgenteAsync(IdentificadorProcesso, IdentificadorUsuario);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirAssinaturaCondutor")]
        // TODO: [Authorize]
        public async Task<ActionResult<MensagemDTO>> ExcluirAssinaturaCondutor(int IdentificadorProcesso,
            int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteAssinaturaCondutorAsync(IdentificadorProcesso, IdentificadorUsuario);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        /// <summary>
        /// Exclui uma ou mais fotos vinculadas ao processo (GRV, GGV ou Atendimento).
        /// </summary>
        /// <remarks>
        /// Valores aceitos para o parâmetro <c>Tipo</c>:
        /// - <c>G</c>: Fotos do GRV (padrão)
        /// - <c>V</c>: Fotos do GGV
        /// - <c>A</c>: Foto do responsável no Atendimento
        /// </remarks>
        /// <param name="IdentificadorProcesso">Identificador do processo (GRV).</param>
        /// <param name="IdentificadorUsuario">Identificador do usuário solicitante.</param>
        /// <param name="ListagemIdentificadorTabelaOrigem">Lista de identificadores das fotos (RepositorioArquivoId) a serem excluídas.</param>
        /// <param name="Tipo">Tipo da foto a ser excluída: "G" (GRV), "V" (GGV) ou "A" (Atendimento). Padrão: "G".</param>
        [HttpDelete("ExcluirFotos")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> ExcluirFotos(int IdentificadorProcesso, int IdentificadorUsuario,
            [FromBody] List<int> ListagemIdentificadorTabelaOrigem, string Tipo = "G")
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteFotosAsync(IdentificadorProcesso, IdentificadorUsuario, ListagemIdentificadorTabelaOrigem, Tipo);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirInfracoes")]
        public async Task<ActionResult<MensagemDTO>> ExcluirInfracoes(int IdentificadorProcesso,
            int IdentifacadorInfracao)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteInfracaoAsync(IdentificadorProcesso, IdentifacadorInfracao);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirGrv")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> ExcluirGrv(int IdentificadorProcesso, string Login,
            [DataType(DataType.Password)] string Senha)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteGrvAsync(IdentificadorProcesso, Login, Senha);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirGrvPorProcesso")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> ExcluirGrvPorProcesso(string NumeroProcesso, string CodigoProduto,
            int IdentificadorCliente, int IdentificadorDeposito, string Login,
            [DataType(DataType.Password)] string Senha)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteGrvAsync(NumeroProcesso, CodigoProduto, IdentificadorCliente, IdentificadorDeposito, Login,
                        Senha);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpDelete("ExcluirLacres")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<MensagemDTO>> ExcluirLacres(int IdentificadorProcesso, int IdentificadorUsuario,
            [FromBody] List<int> ListagemIdentificadorLacre)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .DeleteLacresAsync(IdentificadorProcesso, IdentificadorUsuario, ListagemIdentificadorLacre);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarDocumentosCondutor")]
        // TODO: [Authorize]
        public async Task<ActionResult<ImageListDTO>> ListarDocumentosCondutor(int IdentificadorProcesso,
            int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ImageListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListDocumentosCondutorAsync(IdentificadorProcesso, IdentificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarFotos")]
        // TODO: [Authorize]
        public async Task<ActionResult<ImageListDTO>> ListarFotos(int IdentificadorProcesso, int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ImageListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListFotoAsync(IdentificadorProcesso, IdentificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("ListarLacres")]
        // TODO: [Authorize]
        public async Task<ActionResult<LacreViewModelList>> ListarLacres(int IdentificadorProcesso,
            int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            LacreViewModelList ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ListLacreAsync(IdentificadorProcesso, IdentificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("Pesquisar")]
        [IgnoreAntiforgeryToken]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvViewModelList>> Pesquisar([FromBody] GrvPesquisaParameters ParametrosPesquisa)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            GrvPesquisaResultListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .SearchAsync(ParametrosPesquisa);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarAssinaturaAgente")]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvViewModelList>> SelecionarAssinaturaAgente(int GrvId, int UsuarioId)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ImageListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .GetAssinaturaAgenteAsync(GrvId, UsuarioId);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarAssinaturaCondutor")]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvViewModelList>> SelecionarAssinaturaCondutor(int GrvId, int UsuarioId)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            ImageListDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .GetAssinaturaCondutorAsync(GrvId, UsuarioId);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPatch("AtualizarStatusProcesso")]
        public async Task<ActionResult<MensagemDTO>> AtualizarStatusProcesso(
            [FromBody] GrvAtualizarStatusParameters parameters, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            int userId = User.GetUserId().Value;
            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .UpdateStatusProcessoAsync(parameters, userId, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        } 

        [HttpGet("SelecionarPorIdentificador")]
        // TODO: [Authorize]
        public async Task<ActionResult<GrvDTO>> SelecionarPorIdentificador(int IdentificadorProcesso,
            int IdentificadorUsuario, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            GrvDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .GetByIdAsync(IdentificadorProcesso, IdentificadorUsuario, ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("ValidarInformacoesParaCadastro")]
        [IgnoreAntiforgeryToken]
        // TODO: [Authorize]
        public async Task<ActionResult<MensagemDTO>> ValidarInformacoesParaCadastro([FromBody] GrvParameters Grv,
            CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CheckInformacoesPersistenciaAsync(Grv, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("VerificarAlteracaoStatusProcesso")]
        // TODO: [Authorize]
        public async Task<ActionResult<MensagemDTO>> VerificarAlteracaoStatusProcesso(int IdentificadorProcesso,
            string IdentificadorStatusOperacao, int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .CheckAlteracaoStatusGrvAsync(IdentificadorProcesso, IdentificadorStatusOperacao,
                        IdentificadorUsuario);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPut("{identificadorProcesso}/AtualizarSituacao")]
        public async Task<ActionResult<MensagemDTO>> AtualizarSituacao([FromRoute] int identificadorProcesso,[FromBody] AtualizarSituacaoParameters parameters,
            CancellationToken ct = default)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            MensagemDTO ResultView;
            parameters.IdentificadorUsuario = User.GetUserId().Value;
            parameters.IdentificadorProcesso = identificadorProcesso;
            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .AtualizarSituacaoAsync(parameters, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPut("{IdentificadorProcesso}/ReverterSituacao")]
        public async Task<ActionResult<MensagemDTO>> ReverterSituacao([FromRoute]int IdentificadorProcesso, CancellationToken ct = default)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            MensagemDTO ResultView;
            var userId = User.GetUserId();
            try
            {
                ResultView = await _provider
                    .GetService<GrvService>()
                    .ReverterSituacaoAsync(IdentificadorProcesso, userId.Value, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }
    }
}