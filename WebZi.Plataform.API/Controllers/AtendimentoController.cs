using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Domain.DTO.Atendimento;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.ViewModel.Atendimento;
using WebZi.Plataform.Domain.Services.GRV;

namespace WebZi.Plataform.API.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class AtendimentoController : ControllerBase
    {
        private readonly IServiceProvider _provider;

        public AtendimentoController(IServiceProvider provider)
        {
            _provider = provider;
        }

        [HttpPost("Cadastrar")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<AtendimentoCadastroDTO>> Cadastrar([FromBody] AtendimentoParameters Atendimento,
            CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AtendimentoCadastroDTO ResultView = new();

            try
            {
                ResultView.Mensagem = await _provider
                    .GetService<AtendimentoService>()
                    .CheckInformacoesParaCadastroAsync(Atendimento, ct);

                if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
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
                    .GetService<AtendimentoService>()
                    .CreateAtendimentoAsync(Atendimento, ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarAtendimentoLeilao")]
        // TODO: [Authorize]
        [IgnoreAntiforgeryToken]
        public async Task<ActionResult<AtendimentoCadastroDTO>> CadastrarAtendimentoLeilao([FromBody] AtendimentoLeilaoParameters Atendimento, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AtendimentoCadastroDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .CreateAtendimentoLeilaoAsync(Atendimento, ct);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }


        [HttpPut("Atualizar")]
        public async Task<ActionResult<MensagemDTO>> Atualizar(AtualizarAtendimentoParameters parameters,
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
                    .GetService<AtendimentoService>()
                    .CheckInformacoesParaAtualizarAsync(parameters, ct);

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

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .UpdateAtendimentoAsync(parameters, ct);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }

            return ResultView;
        }

        [HttpDelete("Excluir")]
        public async Task<ActionResult<MensagemDTO>> ExcluirAtendimento(
            [MaxLength(14, ErrorMessage = "Não pode ser menor ou maior que 14 caracteres")]
            string NumeroProcesso,
            int UsuarioId,
            int ClienteId
        )
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView = new();


            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .DeleteAtendimentoAsync(NumeroProcesso, UsuarioId, ClienteId);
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


        [HttpGet("SelecionarFotoResponsavel")]
        // TODO: [Authorize]
        public async Task<ActionResult<ImageListDTO>> SelecionarFotoResponsavel(int IdentificadorAtendimento,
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
                    .GetService<AtendimentoService>()
                    .GetFotoResponsavelAsync(IdentificadorAtendimento, IdentificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPatch("AtualizarStatusLS")]
        public async Task<ActionResult<MensagemDTO>> AtualizarStatusLS(AtualizarStatusLEParameters parameters,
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
                    .UpdateStatusParaLiberacaoEspecialAsync(parameters.IdentificadorProcesso, parameters.IdentificadorUsuario, ct);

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

        [HttpGet("SelecionarPorIdentificador")]
        // TODO: [Authorize]
        public async Task<ActionResult<AtendimentoDTO>> SelecionarPorIdentificador(int IdentificadorAtendimento,
            int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AtendimentoDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .GetByIdAsync(IdentificadorAtendimento, IdentificadorUsuario);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpGet("SelecionarPorProcesso")]
        // TODO: [Authorize]
        public async Task<ActionResult<AtendimentoDTO>> SelecionarPorProcesso(string NumeroProcesso,
            string CodigoProduto, int IdentificadorCliente, int IdentificadorDeposito, int IdentificadorUsuario)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            AtendimentoDTO ResultView = new();

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .GetByProcessoAsync(NumeroProcesso, CodigoProduto, IdentificadorCliente, IdentificadorDeposito,
                        IdentificadorUsuario);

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
        public async Task<ActionResult<MensagemDTO>> ValidarInformacoesParaCadastro(
            [FromBody] AtendimentoParameters Atendimento, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView;

            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .CheckInformacoesParaCadastroAsync(Atendimento, ct);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);

                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPost("CadastrarSaidaParaReparo")]
        public async Task<ActionResult<SaidaParaReparoDTO>> CadastrarSaidaParaReparo(
            SaidaParaReparoParameters parameters, CancellationToken ct)
        {
            SaidaParaReparoDTO ResultView = new();
            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .CreateSaidaReparoAsync(parameters, ct);
                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem = MensagemViewHelper.SetInternalServerError(ex);
                return StatusCode((int)ResultView.Mensagem.HtmlStatusCode, ResultView);
            }
        }

        [HttpPut("AtualizarPrevisaoRetorno")]
        public async Task<ActionResult<MensagemDTO>> AtualizarSaidaParaReparo(
            SaidaParaReparoUpdateParameters parameters, CancellationToken ct)
        {
            MensagemDTO ResultView = new();
            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .UpdateSaidaReparo(parameters, ct);
                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(ex);
                return StatusCode((int)ResultView.HtmlStatusCode, ResultView);
            }
        }

        [HttpPut("RetornoSaidaParaReparo")]
        public async Task<ActionResult<MensagemDTO>> RetornoSaidaParaReparo(
             RetornoSaidaParaReparoParameters parameters, CancellationToken ct)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            MensagemDTO ResultView = new();
            try
            {
                ResultView = await _provider
                    .GetService<AtendimentoService>()
                    .RetornoSaidaParaReparoAsync(parameters, ct);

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