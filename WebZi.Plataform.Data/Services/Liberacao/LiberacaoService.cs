using AutoMapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Data;
using System.Globalization;
using System.Text;
using WebZi.Plataform.CrossCutting.Configuration;
using WebZi.Plataform.CrossCutting.Date;
using WebZi.Plataform.CrossCutting.Documents;
using WebZi.Plataform.CrossCutting.Number;
using WebZi.Plataform.CrossCutting.Secutity;
using WebZi.Plataform.CrossCutting.Strings;
using WebZi.Plataform.CrossCutting.Veiculo;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Data.Services.Cliente;
using WebZi.Plataform.Data.Services.Deposito;
using WebZi.Plataform.Data.Services.DetranHub;
using WebZi.Plataform.Data.Services.Faturamento;
using WebZi.Plataform.Data.Services.LiberacaoEspecial;
using WebZi.Plataform.Data.Services.Localizacao;
using WebZi.Plataform.Data.Services.Report;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Transalvador;
using WebZi.Plataform.Data.Services.WebServices;
using WebZi.Plataform.Domain.DTO.Faturamento.Simulacao;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.Liberacao;
using WebZi.Plataform.Domain.DTO.Report;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.DTO.Usuario;
using WebZi.Plataform.Domain.DTO.Veiculo;
using WebZi.Plataform.Domain.DTO.WebServices.DetranRio;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Atendimento;
using WebZi.Plataform.Domain.Models.Cliente;
using WebZi.Plataform.Domain.Models.Condutor;
using WebZi.Plataform.Domain.Models.Faturamento;
using WebZi.Plataform.Domain.Models.GRV;
using WebZi.Plataform.Domain.Models.Liberacao;
using WebZi.Plataform.Domain.Models.Localizacao;
using WebZi.Plataform.Domain.Models.Usuario;
using WebZi.Plataform.Domain.Models.WebServices.DetranAlagoas.ConsultaVeiculoApreensao.Response;
using WebZi.Plataform.Domain.Options;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Domain.ViewModel.Atendimento;
using WebZi.Plataform.Domain.ViewModel.GGV;
using WebZi.Plataform.Domain.ViewModel.Liberacao;
using WebZi.Plataform.Domain.ViewModel.Transalvador.Liberacao;
using WebZi.Plataform.Domain.Views.Faturamento;
using WebZi.Plataform.Domain.Views.Usuario;
using Z.EntityFramework.Plus;

namespace WebZi.Plataform.Data.Services.Liberacao
{
    public class LiberacaoService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IServiceProvider _provider;
        private readonly IOptions<WSNfseOptions> _options;
        private readonly IOptions<DetranHubOptions> _detranHubOptions;
        private const int ClienteTransalvadorId = 48;

        public LiberacaoService(AppDbContext context)
        {
            _context = context;
        }

        public LiberacaoService(AppDbContext context, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
        }

        public LiberacaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
        }

        public LiberacaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IServiceProvider provider)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _provider = provider;
        }

        public LiberacaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IServiceProvider provider, IOptions<WSNfseOptions> options)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _provider = provider;
            _options = options;
        }

        public LiberacaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IServiceProvider provider, IOptions<WSNfseOptions> options, IOptions<DetranHubOptions> detranHubOptions)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _provider = provider;
            _options = options;
            _detranHubOptions = detranHubOptions;
        }

        private async Task<DetranRioVeiculoDTO> ObterVeiculoPorPlacaOuChassiAsync(string placaInput, string chassiInput)
        {
            if (string.IsNullOrWhiteSpace(placaInput) && string.IsNullOrWhiteSpace(chassiInput))
            {
                return null;
            }

            DetranRioVeiculoDTO veiculoDTO = null;

            bool temPlacaValida = !string.IsNullOrWhiteSpace(placaInput) && placaInput.IsPlaca();
            bool temChassiValido = !string.IsNullOrWhiteSpace(chassiInput) && chassiInput.IsChassi();

            if (temPlacaValida || temChassiValido)
            {
                try
                {
                    var detranHubOptions = _detranHubOptions ?? _provider?.GetService<IOptions<DetranHubOptions>>();
                    var detranHubService = _provider?.GetService<DetranHubService>()
                                           ?? (detranHubOptions != null && _httpClientFactory != null && _mapper != null
                                               ? new DetranHubService(_httpClientFactory, _mapper, detranHubOptions)
                                               : (_httpClientFactory != null && _mapper != null
                                                   ? new DetranHubService(_httpClientFactory, _mapper)
                                                   : null));

                    if (detranHubService != null)
                    {
                        string placa = temPlacaValida ? placaInput : null;
                        string chassi = placa == null && temChassiValido ? chassiInput : null;

                        var detranHubResult = await detranHubService.SearchToPlateOrChassi(placa, chassi);

                        if (detranHubResult?.Veiculo != null && _mapper != null)
                        {
                            veiculoDTO = _mapper.Map<DetranRioVeiculoDTO>(detranHubResult.Veiculo);
                        }
                    }
                }
                catch
                {
                    // Falha no serviço externo não impede continuidade
                }
            }

            if (veiculoDTO == null && _context != null)
            {
                try
                {
                    string placaLimpa = placaInput?.NormalizePlaca();
                    string chassiLimpo = chassiInput?.NormalizeChassi();

                    var veiculoBd = await _context.DetranRioVeiculo
                        .Include(x => x.Cor)
                        .Include(x => x.MarcaModelo)
                        .AsNoTracking()
                        .OrderByDescending(x => x.DetranVeiculoId)
                        .FirstOrDefaultAsync(x =>
                            (!string.IsNullOrWhiteSpace(placaLimpa) && x.Placa == placaLimpa) ||
                            (string.IsNullOrWhiteSpace(placaLimpa) && !string.IsNullOrWhiteSpace(chassiLimpo) &&
                             x.Chassi == chassiLimpo));

                    if (veiculoBd != null)
                    {
                        veiculoDTO = new DetranRioVeiculoDTO
                        {
                            Placa = veiculoBd.Placa,
                            Chassi = veiculoBd.Chassi,
                            Renavam = veiculoBd.Renavam,
                            Uf = veiculoBd.Uf,
                            Cor = veiculoBd.Cor != null
                                ? new CorDTO
                                {
                                    IdentificadorCor = veiculoBd.Cor.CorId,
                                    Cor = veiculoBd.Cor.Cor,
                                    CorSecundaria = veiculoBd.Cor.CorSecundaria
                                }
                                : null,
                            MarcaModelo = veiculoBd.MarcaModelo != null
                                ? new MarcaModeloDTO
                                {
                                    IdentificadorMarcaModelo = veiculoBd.MarcaModelo.MarcaModeloId,
                                    MarcaModelo = veiculoBd.MarcaModelo.MarcaModelo
                                }
                                : null,
                            TipoVeiculo = !string.IsNullOrWhiteSpace(veiculoBd.DescricaoTipo)
                                ? new TipoVeiculoDTO { Descricao = veiculoBd.DescricaoTipo }
                                : null
                        };
                    }
                }
                catch
                {
                    // Falha na busca local não impede continuidade
                }
            }
            else if (veiculoDTO != null && _context != null)
            {
                if (veiculoDTO.Cor == null || veiculoDTO.MarcaModelo == null || veiculoDTO.TipoVeiculo == null)
                {
                    try
                    {
                        string placaLimpa = (veiculoDTO.Placa ?? placaInput)?.NormalizePlaca();
                        if (!string.IsNullOrWhiteSpace(placaLimpa))
                        {
                            var veiculoBd = await _context.DetranRioVeiculo
                                .Include(x => x.Cor)
                                .Include(x => x.MarcaModelo)
                                .AsNoTracking()
                                .OrderByDescending(x => x.DetranVeiculoId)
                                .FirstOrDefaultAsync(x => x.Placa == placaLimpa);

                            if (veiculoBd != null)
                            {
                                if (veiculoDTO.Cor == null && veiculoBd.Cor != null)
                                {
                                    veiculoDTO.Cor = new CorDTO
                                    {
                                        IdentificadorCor = veiculoBd.Cor.CorId,
                                        Cor = veiculoBd.Cor.Cor,
                                        CorSecundaria = veiculoBd.Cor.CorSecundaria
                                    };
                                }

                                if (veiculoDTO.MarcaModelo == null && veiculoBd.MarcaModelo != null)
                                {
                                    veiculoDTO.MarcaModelo = new MarcaModeloDTO
                                    {
                                        IdentificadorMarcaModelo = veiculoBd.MarcaModelo.MarcaModeloId,
                                        MarcaModelo = veiculoBd.MarcaModelo.MarcaModelo
                                    };
                                }

                                if (veiculoDTO.TipoVeiculo == null &&
                                    !string.IsNullOrWhiteSpace(veiculoBd.DescricaoTipo))
                                {
                                    veiculoDTO.TipoVeiculo = new TipoVeiculoDTO
                                    {
                                        Descricao = veiculoBd.DescricaoTipo
                                    };
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Falha no complemento local não impede continuidade
                    }
                }
            }

            return veiculoDTO;
        }

        public async Task<GuiaAutorizacaoRetiradaVeiculoDTO> CreateGuiaAutorizacaoRetiradaVeiculoAsync(int GrvId,
            int UsuarioId)
        {
            GuiaAutorizacaoRetiradaVeiculoDTO ResultView = new()
            {
                Mensagem = new GrvService(_context)
                    .ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .Include(x => x.TipoVeiculo)
                .Include(x => x.StatusOperacao)
                .Include(x => x.Cliente)
                .Include(x => x.Deposito)
                .Include(x => x.Cor)
                .Include(x => x.MarcaModelo)
                .Include(x => x.Reboque)
                .Include(x => x.Condutor)
                .Include(x => x.Arrematante)
                .Include(x => x.Atendimento)
                .ThenInclude(x => x.SaidaParaReparo)
                .Include(x => x.Liberacao)
                .Include(x => x.ListagemLacre)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId);

            if (Grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoGrv);

                return ResultView;
            }

            if (Grv.StatusOperacaoId is not "R" and not "T" and not "E" and not "U" and not "7")
            {
                ResultView.Mensagem = MensagemViewHelper
                    .SetBadRequest(
                        $"O Status atual deste Processo não permite a geração do Documento. Status atual: {Grv.StatusOperacao?.Descricao}");

                return ResultView;
            }
            else if (Grv.StatusOperacaoId == "E")
            {
                if (Grv.Liberacao?.DataCadastro != null && DateTime.Now.Date > Grv.Liberacao.DataCadastro.Date)
                {
                    ResultView.Mensagem.Alertas
                        .Add(
                            $"Este Processo foi entregue em {Grv.Liberacao.DataCadastro:dd/MM/yyyy}, as informações impressas no Documento estão desatualizadas");
                }
            }

            int? FaturamentoId = await new FaturamentoService(_context).GetUltimoFaturamentoIdAsync(GrvId);

            GuiaPagamentoReboqueEstadiaDTO GuiaPagamentoReboqueEstadia = null;
            if (FaturamentoId.HasValue && FaturamentoId.Value > 0)
            {
                try
                {
                    GuiaPagamentoReboqueEstadia =
                        await new GuiaPagamentoReboqueEstadiaService(_context, _mapper, _httpClientFactory, _provider,
                                _detranHubOptions)
                            .ConsultarGuiaPagamentoReboqueEstadiaAsync(FaturamentoId.Value, UsuarioId);
                }
                catch
                {
                    GuiaPagamentoReboqueEstadia = null;
                }
            }

            LiberacaoEspecialModel liberacaoEspecial = await _context.LiberacaoEspecial
                .AsNoTracking()
                .OrderByDescending(x => x.IdLiberacaoEspecial)
                .FirstOrDefaultAsync(x => x.IdGrv == GrvId);

            var prazo = GuiaPagamentoReboqueEstadia?.PrazoRetiradaVeiculo;

            var prazoFormatado = !string.IsNullOrEmpty(prazo) && prazo.Length >= 10
                ? prazo.Substring(0, 10)
                : prazo ?? string.Empty;

            ResultView.IdentificadorProcesso = Grv.GrvId;

            ResultView.NumeroProcesso = Grv.NumeroFormularioGrv;
            ResultView.NumeroAlvaraLiberacao = Grv.Rfid;

            ResultView.ClienteNome = GuiaPagamentoReboqueEstadia?.ClienteNome ?? Grv.Cliente?.Nome ?? string.Empty;

            ResultView.ClienteEndereco = GuiaPagamentoReboqueEstadia?.ClienteEndereco ?? string.Empty;

            ResultView.DadosCodigoAutorizacao = "Link para validação";

            string depositoNome = GuiaPagamentoReboqueEstadia?.DepositoNome ?? Grv.Deposito?.Nome ?? string.Empty;
            string numFormulario = GuiaPagamentoReboqueEstadia?.NumeroFormularioGrv ??
                                   Grv.NumeroFormularioGrv ?? string.Empty;

            ResultView.DadosProcessoGrv = "Dados do Processo Processo: " +
                                          numFormulario + " - " + "Depósito: " +
                                          depositoNome;

            ResultView.DadosTipoProcesso = "REGISTRO DE APREENSÃO";

            string reboquePlaca = GuiaPagamentoReboqueEstadia?.ReboquePlaca ?? Grv.Reboque?.Placa ?? string.Empty;
            ResultView.DadosReboque = !string.IsNullOrWhiteSpace(reboquePlaca)
                ? VeiculoHelper.FormatPlaca(reboquePlaca)
                : string.Empty;

            string dataHoraGuardaStr = GuiaPagamentoReboqueEstadia?.DataHoraGuarda ?? (Grv.DataHoraGuarda != null
                ? DateTimeHelper.FormatDateTime(Grv.DataHoraGuarda, DateTimeHelper.DateTimeFormat.DateTimeFormatted)
                : string.Empty);

            ResultView.DadosDataEntrada = dataHoraGuardaStr.Left(10) ?? string.Empty;

            ResultView.DadosHoraEntrada = dataHoraGuardaStr.Right(5) ?? string.Empty;

            int qtdEstadias = GuiaPagamentoReboqueEstadia?.QuantidadeEstadias ?? 0;
            ResultView.DadosPermanencia = qtdEstadias == 1
                ? "1 dia"
                : qtdEstadias.ToString() + " dias";

            ResultView.DadosAutorizadaRetiradaVeiculoEm =
                DateTimeHelper.FormatDateTime(DateTime.Now,
                    DateTimeHelper.DateTimeFormat
                        .DateTimeFormatted);

            ResultView.DadosDaRetiradaDoVeiculo = Grv.Liberacao?.DataCadastro != null
                ? DateTimeHelper.FormatDateTime(Grv.Liberacao.DataCadastro,
                    DateTimeHelper.DateTimeFormat.DateTimeFormatted)
                : null;


            string placaParaConsulta = !string.IsNullOrWhiteSpace(Grv.Placa)
                ? Grv.Placa
                : GuiaPagamentoReboqueEstadia?.Placa;

            string chassiParaConsulta = !string.IsNullOrWhiteSpace(Grv.Chassi)
                ? Grv.Chassi
                : GuiaPagamentoReboqueEstadia?.Chassi;

            DetranRioVeiculoDTO veiculoConsultado = null;
            if (GuiaPagamentoReboqueEstadia == null ||
                string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia.TipoVeiculo) ||
                string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia.MarcaModelo) ||
                string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia.Cor))
            {
                veiculoConsultado = await ObterVeiculoPorPlacaOuChassiAsync(placaParaConsulta, chassiParaConsulta);
            }

            string veiculoTipoDescricao = veiculoConsultado?.TipoVeiculo?.Descricao
                                          ?? GuiaPagamentoReboqueEstadia?.TipoVeiculo
                                          ?? Grv.TipoVeiculo?.Descricao
                                          ?? string.Empty;

            string veiculoMarcaModeloDescricao = veiculoConsultado?.MarcaModelo?.MarcaModelo
                                                 ?? GuiaPagamentoReboqueEstadia?.MarcaModelo
                                                 ?? Grv.MarcaModelo?.MarcaModelo
                                                 ?? string.Empty;

            string veiculoPlacaValor = veiculoConsultado?.Placa
                                       ?? GuiaPagamentoReboqueEstadia?.Placa
                                       ?? Grv.Placa
                                       ?? string.Empty;

            string veiculoRenavamValor = veiculoConsultado?.Renavam
                                         ?? GuiaPagamentoReboqueEstadia?.Renavam
                                         ?? Grv.Renavam
                                         ?? string.Empty;

            string veiculoChassiValor = veiculoConsultado?.Chassi
                                        ?? GuiaPagamentoReboqueEstadia?.Chassi
                                        ?? Grv.Chassi
                                        ?? string.Empty;

            string veiculoCorDescricao = veiculoConsultado?.Cor?.Cor
                                         ?? GuiaPagamentoReboqueEstadia?.Cor
                                         ?? Grv.Cor?.Cor
                                         ?? string.Empty;

            ResultView.VeiculoTipo = veiculoTipoDescricao;

            ResultView.VeiculoMarcaModelo = veiculoMarcaModeloDescricao;

            ResultView.VeiculoPlaca = !string.IsNullOrWhiteSpace(veiculoPlacaValor)
                ? VeiculoHelper.FormatPlaca(veiculoPlacaValor)
                : string.Empty;

            ResultView.VeiculoRenavam = veiculoRenavamValor;

            ResultView.VeiculoChassi = veiculoChassiValor;

            ResultView.VeiculoCor = veiculoCorDescricao;

            bool isObjeto = !string.IsNullOrWhiteSpace(Grv.DescricaoObjeto) || Grv.StatusOperacaoId == "O" ||
                            Grv.StatusOperacaoId == "H";
            ResultView.DescricaoObjeto = Grv.DescricaoObjeto;
            ResultView.FlagObjeto = isObjeto ? "S" : "N";

            DateTime? dataEntregaValor = Grv.Atendimento?.SaidaParaReparo?.DataRetorno ?? null;
            string? dataEntregaFormatada = dataEntregaValor.HasValue
                ? DateTimeHelper.FormatDateTime(dataEntregaValor.Value, DateTimeHelper.DateTimeFormat.DateTimeFormatted)
                : null;

            string? dataSaidaFormatada = Grv.Atendimento?.SaidaParaReparo != null
                ? DateTimeHelper.FormatDateTime(Grv.Atendimento.SaidaParaReparo.DataSaida,
                    DateTimeHelper.DateTimeFormat.DateTimeFormatted)
                : null;

            string? motivoSaidaValor = Grv.Atendimento?.SaidaParaReparo?.MotivoSaida;

            ResultView.MotivoSaida = motivoSaidaValor;
            ResultView.DataSaida = dataSaidaFormatada;
            ResultView.DataEntrega = dataEntregaFormatada;

            ResultView.ObservacoesSaidaParaReparo = motivoSaidaValor;
            ResultView.DataSaidaSaidaParaReparo = dataSaidaFormatada;
            ResultView.DataVoltaSaidaParaReparo = dataEntregaFormatada;

            string depositoEndereco = GuiaPagamentoReboqueEstadia?.DepositoEndereco ?? string.Empty;

            ResultView.TextoApresentacao =
                "Este documento deverá ser apresentado no Depósito localizado no endereço " +
                depositoEndereco + ", até a data: " +
                prazoFormatado +
                (isObjeto
                    ? ", para que a retirada do objeto seja autorizada."
                    : ", para que a retirada do veículo seja autorizada.") +
                " A não apresentação até a data informada acarretará na cobrança de estadias adicionais.";

            string FirstNonEmpty(params string[] values)
            {
                if (values != null)
                {
                    foreach (string val in values)
                    {
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            return val.Trim();
                        }
                    }
                }

                return string.Empty;
            }

            string respNomeCandidato = FirstNonEmpty(
                GuiaPagamentoReboqueEstadia?.AtendimentoResponsavelNome,
                Grv.Atendimento?.ResponsavelNome,
                Grv.Atendimento?.ProprietarioNome,
                Grv.Atendimento?.FormaLiberacaoNome,
                liberacaoEspecial?.PortadorNome,
                Grv.Arrematante?.Nome,
                Grv.Condutor?.Nome);

            string respNome = !string.IsNullOrWhiteSpace(respNomeCandidato) ? respNomeCandidato : "Não informado";

            string respDocCandidato = FirstNonEmpty(
                GuiaPagamentoReboqueEstadia?.AtendimentoResponsavelDocumento,
                Grv.Atendimento?.ResponsavelDocumento,
                Grv.Atendimento?.ProprietarioDocumento,
                Grv.Atendimento?.FormaLiberacaoCPF,
                Grv.Arrematante?.CpfCnpj,
                Grv.Condutor?.Documento,
                liberacaoEspecial?.NumeroDocumento);

            string respDoc;
            if (string.IsNullOrWhiteSpace(respDocCandidato))
            {
                respDoc = "Não informado";
            }
            else
            {
                string digitsOnly = respDocCandidato.GetNumbers() ?? string.Empty;
                if (digitsOnly.Length == 11)
                {
                    respDoc = DocumentHelper.FormatCPF(digitsOnly);
                }
                else if (digitsOnly.Length == 14)
                {
                    respDoc = DocumentHelper.FormatCNPJ(digitsOnly);
                }
                else
                {
                    respDoc = respDocCandidato;
                }
            }

            string veicPlacaFormatada = ResultView.VeiculoPlaca;
            string veicMarcaModeloStr = ResultView.VeiculoMarcaModelo;
            string veicCorStr = ResultView.VeiculoCor;

            string dataEntradaSafe = dataHoraGuardaStr.Left(10) ?? string.Empty;
            string horaEntradaSafe = dataHoraGuardaStr.Right(5) ?? string.Empty;

            if (isObjeto)
            {
                string descObjeto = !string.IsNullOrWhiteSpace(Grv.DescricaoObjeto)
                    ? Grv.DescricaoObjeto
                    : string.Empty;

                string termoObjeto = !string.IsNullOrWhiteSpace(descObjeto)
                    ? $"o objeto {descObjeto}"
                    : "o objeto";

                ResultView.TextoDeclaracaoRetirada1 =
                    $@"Eu {respNome}, portador do CPF {respDoc}, declaro que no dia {DateTime.Now.ToString("dd 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"))}, " +
                    $"recebi do depósito {depositoNome} {termoObjeto}, recolhido às {horaEntradaSafe} do dia {dataEntradaSafe}, " +
                    $"no endereco {depositoEndereco}";

                ResultView.TextoDeclaracaoRetirada2 =
                    $@"Declaro também que o objeto se encontrava nas mesmas condições, quando foi removido e ainda lacrado, " +
                    "conforme numeração abaixo descrita, sendo estes lacres conferidos na minha presença, nada havendo para reclamar agora ou no futuro.";
            }
            else
            {
                ResultView.TextoDeclaracaoRetirada1 =
                    $@"Eu {respNome}, portador do CPF {respDoc}, declaro que no dia {DateTime.Now.ToString("dd 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"))}, " +
                    $"recebi do depósito {depositoNome} o veículo de placa {veicPlacaFormatada}, Marca/Modelo {veicMarcaModeloStr}, Cor {veicCorStr}, recolhido às {horaEntradaSafe} do dia {dataEntradaSafe}, " +
                    $"no endereco {depositoEndereco}";

                ResultView.TextoDeclaracaoRetirada2 =
                    $@"Declaro também que o veículo se encontrava nas mesmas condições, quando foi removido e ainda lacrado, " +
                    "conforme numeração abaixo descrita, sendo estes lacres conferidos na minha presença, nada havendo para reclamar agora ou no futuro.";
            }

            ResultView.ProprietarioProcurador = respNome;

            ResultView.ProprietarioCpf = respDoc;

            string estSetor = GuiaPagamentoReboqueEstadia?.EstacionamentoSetor ?? Grv.EstacionamentoSetor;
            string estVaga = GuiaPagamentoReboqueEstadia?.EstacionamentoNumeroVaga ?? Grv.EstacionamentoNumeroVaga;
            string numChave = GuiaPagamentoReboqueEstadia?.NumeroChave ?? Grv.NumeroChave;

            ResultView.GrvEstacionamentoSetor = !string.IsNullOrWhiteSpace(estSetor)
                ? estSetor
                : "Não informado";

            ResultView.GrvEstacionamentoNumeroVaga = !string.IsNullOrWhiteSpace(estVaga)
                ? estVaga
                : "Não informado";

            ResultView.GrvNumeroChave = !string.IsNullOrWhiteSpace(numChave)
                ? numChave
                : "Não informado";

            int?[] candidatosUsuarioId = new int?[]
            {
                Grv.Liberacao?.UsuarioCadastroId,
                Grv.Atendimento?.UsuarioCadastroId,
                liberacaoEspecial?.IdUsuarioCadastro,
                UsuarioId
            };

            var idsCandidatosValidos = candidatosUsuarioId
                .Where(id => id.HasValue && id.Value > 0)
                .Select(id => id.Value)
                .Distinct()
                .ToList();

            if (idsCandidatosValidos.Count > 0)
            {
                var usuariosViewMap = await _context.ViewUsuario
                    .Where(x => idsCandidatosValidos.Contains(x.UsuarioId))
                    .Select(x => new
                    {
                        x.UsuarioId,
                        NomeCompleto = x.NomeCompleto != null ? x.NomeCompleto.Trim() : null,
                        x.Matricula
                    })
                    .AsNoTracking()
                    .ToDictionaryAsync(x => x.UsuarioId);

                var usuariosModelMap = await _context.Usuario
                    .Where(x => idsCandidatosValidos.Contains(x.UsuarioId))
                    .Select(x => new
                    {
                        x.UsuarioId,
                        x.Matricula,
                        x.Login,
                        NomePessoa = x.Pessoa != null ? x.Pessoa.Nome : null,
                        NomeMeioPessoa = x.Pessoa != null ? x.Pessoa.NomeMeio : null,
                        SobrenomePessoa = x.Pessoa != null ? x.Pessoa.Sobrenome : null
                    })
                    .AsNoTracking()
                    .ToDictionaryAsync(x => x.UsuarioId);

                foreach (int? idCand in candidatosUsuarioId)
                {
                    if (!idCand.HasValue || idCand.Value <= 0)
                    {
                        continue;
                    }

                    int id = idCand.Value;

                    if (usuariosViewMap.TryGetValue(id, out var uv) && !string.IsNullOrWhiteSpace(uv.NomeCompleto))
                    {
                        ResultView.UsuarioNome = uv.NomeCompleto;
                        ResultView.UsuarioMatricula = uv.Matricula ?? string.Empty;
                        break;
                    }

                    if (usuariosModelMap.TryGetValue(id, out var um))
                    {
                        string nomeMontado = string.Join(" ", new[]
                        {
                            um.NomePessoa,
                            um.NomeMeioPessoa,
                            um.SobrenomePessoa
                        }.Where(p => !string.IsNullOrWhiteSpace(p))).Trim();

                        if (!string.IsNullOrWhiteSpace(nomeMontado))
                        {
                            ResultView.UsuarioNome = nomeMontado;
                            ResultView.UsuarioMatricula = um.Matricula ?? string.Empty;
                            break;
                        }

                        if (!string.IsNullOrWhiteSpace(um.Login))
                        {
                            ResultView.UsuarioNome = um.Login;
                            ResultView.UsuarioMatricula = um.Matricula ?? string.Empty;
                            break;
                        }
                    }
                }
            }


            #region FORMA DE LIBERAÇÃO

            if (GuiaPagamentoReboqueEstadia != null)
            {
                ResultView.AtendimentoFormaLiberacaoNome = GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoNome;
                ResultView.AtendimentoFormaLiberacaoCNH = GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoCNH;

                if (GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacao == "C")
                {
                    ResultView.AtendimentoFormaLiberacao = "Condutor habilitado";
                    ResultView.AtendimentoFormaLiberacaoCpfPlaca =
                        !string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoCPF)
                            ? DocumentHelper.FormatCPF(GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoCPF)
                            : string.Empty;
                    ResultView.LabelAtendimentoFormaLiberacaoCpfPlaca = "CPF:";
                }
                else if (GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacao == "R")
                {
                    ResultView.AtendimentoFormaLiberacao = "Reboque";
                    ResultView.AtendimentoFormaLiberacaoCpfPlaca =
                        !string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoPlaca)
                            ? VeiculoHelper.FormatPlaca(GuiaPagamentoReboqueEstadia.AtendimentoFormaLiberacaoPlaca)
                            : string.Empty;
                    ResultView.LabelAtendimentoFormaLiberacaoCpfPlaca = "Placa:";
                }
                else
                {
                    ResultView.AtendimentoFormaLiberacao = "Não informado";
                    ResultView.AtendimentoFormaLiberacaoNome = "Não informado";
                    ResultView.AtendimentoFormaLiberacaoCNH = "Não informado";
                }
            }
            else if (Grv.Atendimento != null)
            {
                ResultView.AtendimentoFormaLiberacaoNome = Grv.Atendimento.FormaLiberacaoNome ?? "Não informado";
                ResultView.AtendimentoFormaLiberacaoCNH = Grv.Atendimento.FormaLiberacaoCNH ?? "Não informado";

                if (Grv.Atendimento.FormaLiberacao == "C")
                {
                    ResultView.AtendimentoFormaLiberacao = "Condutor habilitado";
                    ResultView.AtendimentoFormaLiberacaoCpfPlaca =
                        !string.IsNullOrWhiteSpace(Grv.Atendimento.FormaLiberacaoCPF)
                            ? DocumentHelper.FormatCPF(Grv.Atendimento.FormaLiberacaoCPF)
                            : string.Empty;
                    ResultView.LabelAtendimentoFormaLiberacaoCpfPlaca = "CPF:";
                }
                else if (Grv.Atendimento.FormaLiberacao == "R")
                {
                    ResultView.AtendimentoFormaLiberacao = "Reboque";
                    ResultView.AtendimentoFormaLiberacaoCpfPlaca =
                        !string.IsNullOrWhiteSpace(Grv.Atendimento.FormaLiberacaoPlaca)
                            ? VeiculoHelper.FormatPlaca(Grv.Atendimento.FormaLiberacaoPlaca)
                            : string.Empty;
                    ResultView.LabelAtendimentoFormaLiberacaoCpfPlaca = "Placa:";
                }
                else
                {
                    ResultView.AtendimentoFormaLiberacao = "Não informado";
                }
            }
            else
            {
                ResultView.AtendimentoFormaLiberacao = "Não informado";
                ResultView.AtendimentoFormaLiberacaoNome = "Não informado";
                ResultView.AtendimentoFormaLiberacaoCNH = "Não informado";
            }

            #endregion FORMA DE LIBERAÇÃO

            // LOGOMARCA
            if (!string.IsNullOrWhiteSpace(GuiaPagamentoReboqueEstadia?.Logo))
            {
                ResultView.Logo = GuiaPagamentoReboqueEstadia.Logo;
            }
            else if (Grv.ClienteId > 0)
            {
                ImageListDTO Listagem = await new ClienteService(_context, _mapper, _httpClientFactory)
                    .GetLogomarcaAsync(Grv.ClienteId);

                ResultView.Logo = Listagem?.Listagem?.FirstOrDefault()?.Imagem;
            }

            string key = AppSettingsHelper.GetValue("Segredo", "QRCode");

            var agora = DateTime.Now;
            string payload = $"{GrvId}|{agora:yyyyMMdd}|{agora:HH:mm:ss}";

            string encrypted = CryptographyHelper.EncryptString(key, payload);

            ResultView.QRCodeString = encrypted;
            ResultView.QRCode = QRCodeHelper.CreateImageAsByteArray(encrypted, "PNG");

            if (Grv.ListagemLacre?.Count > 0)
            {
                ResultView.ListagemLacre = new();

                ResultView.ListagemLacre.AddRange(Grv.ListagemLacre.Select(x => x.Lacre).ToList());
            }

            #region FATURAMENTO E SERVIÇOS

            if (GuiaPagamentoReboqueEstadia != null)
            {
                ResultView.FaturamentoNumeroIdentificacao = GuiaPagamentoReboqueEstadia.FaturamentoNumeroIdentificacao;
                ResultView.FaturamentoDataVencimento = GuiaPagamentoReboqueEstadia.FaturamentoDataVencimento;
                ResultView.StatusPagamento = GuiaPagamentoReboqueEstadia.StatusPagamento;
                ResultView.PrazoRetiradaVeiculo = GuiaPagamentoReboqueEstadia.PrazoRetiradaVeiculo;
                ResultView.QuantidadeEstadias = GuiaPagamentoReboqueEstadia.QuantidadeEstadias;
                ResultView.QuantidadeQuilometragem = GuiaPagamentoReboqueEstadia.QuantidadeQuilometragem;
                ResultView.PrecoEstadias = GuiaPagamentoReboqueEstadia.PrecoEstadias;
                ResultView.PrecoReboque = GuiaPagamentoReboqueEstadia.PrecoReboque;
                ResultView.PrecoQuilometragem = GuiaPagamentoReboqueEstadia.PrecoQuilometragem;
                ResultView.FaturamentoValorFaturado = GuiaPagamentoReboqueEstadia.FaturamentoValorFaturado;
                ResultView.ValorFaturadoEstadias = GuiaPagamentoReboqueEstadia.ValorFaturadoEstadias;
                ResultView.ValorFaturadoReboque = GuiaPagamentoReboqueEstadia.ValorFaturadoReboque;
                ResultView.ValorFaturadoQuilometragem = GuiaPagamentoReboqueEstadia.ValorFaturadoQuilometragem;
                ResultView.ValorDemaisServicos = GuiaPagamentoReboqueEstadia.ValorDemaisServicos;
                ResultView.TipoDescontoEstadias = GuiaPagamentoReboqueEstadia.TipoDescontoEstadias;
                ResultView.ValorDescontoEstadias = GuiaPagamentoReboqueEstadia.ValorDescontoEstadias;
                ResultView.TipoDescontoReboque = GuiaPagamentoReboqueEstadia.TipoDescontoReboque;
                ResultView.ValorDescontoReboque = GuiaPagamentoReboqueEstadia.ValorDescontoReboque;
                ResultView.TipoDescontoQuilometragem = GuiaPagamentoReboqueEstadia.TipoDescontoQuilometragem;
                ResultView.ValorDescontoQuilometragem = GuiaPagamentoReboqueEstadia.ValorDescontoQuilometragem;
                ResultView.ValorTotalDesconto = GuiaPagamentoReboqueEstadia.ValorTotalDesconto;
                ResultView.FaturamentoValorPagar = GuiaPagamentoReboqueEstadia.FaturamentoValorPagar;
                ResultView.ListagemServico = GuiaPagamentoReboqueEstadia.ListagemServico ??
                                             new List<SimulacaoFaturamentoComposicaoDTO>();
            }
            else
            {
                ResultView.ListagemServico = new List<SimulacaoFaturamentoComposicaoDTO>();
            }

            #endregion FATURAMENTO E SERVIÇOS

            ResultView.Mensagem = MensagemViewHelper.SetOk(ResultView.Mensagem, "Documento gerado com sucesso");

            return ResultView;
        }

        public MensagemDTO ValidarUsuario(LiberacaoEspecialValidarParameters parameters)
        {
            #region Parameters

            StringBuilder Perm = new();
            StringBuilder Usuario = new();
            parameters.Login = parameters.Login.ToUpper().Trim();
            parameters.Password = parameters.Password.ToUpper().Trim();
            const int IdPerfilAcesso = 24;
            const int IdSubModulo = 5;

            #endregion

            #region Consulta

            Usuario.AppendLine("SELECT id_usuario AS Value");
            Usuario.AppendLine("  FROM dbo.tb_dep_usuarios");
            Usuario.AppendLine(" WHERE 1 = 1");
            Usuario.Append("   AND login = @login");
            Usuario.Append("   AND senha1 = HASHBYTES('MD5', @senha)");

            SqlParameter[] sqlParameterUser = new SqlParameter[]
            {
                new SqlParameter("@login", SqlDbType.VarChar)
                {
                    Value = parameters.Login
                },

                new SqlParameter("@senha", SqlDbType.VarChar)
                {
                    Value = parameters.Password
                }
            };
            int IdUsuario = _context.Database.SqlQueryRaw<int>(Usuario.ToString(), sqlParameterUser)
                .FirstOrDefault();


            Perm.AppendLine("SELECT CAST(");
            Perm.AppendLine("IIF(");
            Perm.AppendLine("EXISTS(");
            Perm.AppendLine("SELECT 1");
            Perm.AppendLine("FROM dbo.tb_dep_usuarios u");
            Perm.AppendLine("JOIN dbo.tb_dep_sistema_perfil_acesso_usuarios spu");
            Perm.AppendLine("ON spu.id_usuario = u.id_usuario");
            Perm.AppendLine("JOIN dbo.tb_dep_sistema_perfil_acesso tdspa");
            Perm.AppendLine("ON tdspa.id_perfil_acesso = spu.id_perfil_acesso");
            Perm.AppendLine("JOIN dbo.tb_dep_sistema_perfil_acesso_sub_modulos tdspasm");
            Perm.AppendLine("ON tdspasm.id_perfil_acesso = tdspa.id_perfil_acesso");
            Perm.AppendLine("JOIN dbo.tb_dep_sistema_sub_modulos tdssm");
            Perm.AppendLine("ON tdssm.id_sub_modulo = tdspasm.id_sub_modulo");
            Perm.AppendLine("WHERE u.id_usuario = @IdUsuario");
            Perm.Append("    AND tdspa.id_perfil_acesso = @IdPerfilAcesso");
            Perm.Append("    AND tdssm.id_sub_modulo = @IdSubModulo");
            Perm.AppendLine("),");
            Perm.AppendLine("1, 0");
            Perm.AppendLine(") AS bit");
            Perm.AppendLine(") AS Value");

            SqlParameter[] sqlParameter = new SqlParameter[]
            {
                new SqlParameter("@IdUsuario", SqlDbType.Int)
                {
                    Value = IdUsuario
                },
                new SqlParameter("@IdPerfilAcesso", SqlDbType.Int)
                {
                    Value = IdPerfilAcesso
                },
                new SqlParameter("@IdSubModulo", SqlDbType.Int)
                {
                    Value = IdSubModulo
                }
            };

            bool Exists = _context.Database
                .SqlQueryRaw<bool>(Perm.ToString(), sqlParameter)
                .FirstOrDefault();

            #endregion Consulta

            #region Validação

            if (IdUsuario == 0)
                return MensagemViewHelper.SetNotFound("Usuario não Encontrado");
            if (!Exists)
                return MensagemViewHelper.SetBadRequest("Usuario não possui permissão");

            #endregion Validação


            return MensagemViewHelper.SetOk();
        }

        public async Task<ValidacaoGuiaAutorizacaoRetiradaVeiculoDTO> ValidarGuiaAutorizacaoRetiradaVeiculoAsync(
            string input, int UsuarioId)
        {
            ValidacaoGuiaAutorizacaoRetiradaVeiculoDTO ResultView = new();

            if (input.IsNullOrWhiteSpace())
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("QRCode não informado");

                return ResultView;
            }

            string key = AppSettingsHelper.GetValue("Segredo", "QRCode");

            string decrypted = string.Empty;

            try
            {
                decrypted = CryptographyHelper.DecryptString(key, input);
            }
            catch (Exception)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("QRCode inválido");

                return ResultView;
            }

            string[] splitted = decrypted.Split('|');

            if (splitted.Length != 3 || !NumberHelper.IsNumber(splitted[0]) ||
                !DateTimeHelper.IsDate(splitted[1] + splitted[2], "yyyyMMddHH:mm:ss"))
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Parâmetro inválido");

                return ResultView;
            }

            ResultView = new()
            {
                Mensagem = new GrvService(_context)
                    .ValidateInputGrv(splitted[0].ToInt(), UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .Include(x => x.TipoVeiculo)
                .Include(x => x.StatusOperacao)
                .Include(x => x.Cliente)
                .Include(x => x.Deposito)
                .ThenInclude(x => x.Endereco)
                .Include(x => x.MarcaModelo)
                .Include(x => x.Cor)
                .Include(x => x.ListagemLacre)
                .Include(x => x.Atendimento)
                .Include(x => x.Liberacao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == splitted[0].ToInt());

            if (Grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoGrv);

                return ResultView;
            }
            else if (Grv.StatusOperacaoId == "E")
            {
                if (Grv.Liberacao?.DataCadastro != null && DateTime.Now.Date > Grv.Liberacao.DataCadastro.Date)
                {
                    ResultView.Mensagem.Alertas.Add(
                        $"Este Processo foi entregue em {Grv.Liberacao.DataCadastro:dd/MM/yyyy}");
                }
            }

            string EnderecoDeposito = string.Empty;

            if (Grv.Deposito != null)
            {
                if (Grv.Deposito.Endereco != null)
                {
                    EnderecoDeposito = new EnderecoService(_context, _mapper)
                        .FormatarEndereco(Grv.Deposito.Endereco, Grv.Deposito.NumeroEndereco,
                            Grv.Deposito.ComplementoEndereco);
                }
                else
                {
                    BairroModel Bairro = null;

                    if (Grv.Deposito.BairroId != null)
                    {
                        Bairro = await _context.Bairro
                            .Include(x => x.Municipio)
                            .AsNoTracking()
                            .FirstOrDefaultAsync(x => x.BairroId == Grv.Deposito.BairroId);
                    }

                    if (Bairro != null)
                    {
                        EnderecoDeposito = new EnderecoService(_context, _mapper)
                            .FormatarEndereco(string.Empty,
                                Grv.Deposito.Logradouro,
                                Grv.Deposito.NumeroEndereco,
                                Grv.Deposito.ComplementoEndereco,
                                Bairro.NomePtbr,
                                Bairro.Municipio?.NomePtbr,
                                Bairro.Municipio?.UF);
                    }
                    else
                    {
                        EnderecoDeposito = new EnderecoService(_context, _mapper)
                            .FormatarEndereco(string.Empty,
                                Grv.Deposito.Logradouro,
                                Grv.Deposito.NumeroEndereco,
                                Grv.Deposito.ComplementoEndereco,
                                string.Empty,
                                string.Empty,
                                string.Empty);
                    }
                }
            }

            string respNome = Grv.Atendimento?.ResponsavelNome;
            string respDoc = Grv.Atendimento?.ResponsavelDocumento;
            string docFormatado = string.Empty;

            if (!string.IsNullOrWhiteSpace(respDoc))
            {
                docFormatado = respDoc.Length == 11
                    ? DocumentHelper.FormatCPF(respDoc)
                    : DocumentHelper.FormatCNPJ(respDoc);
            }

            string usuarioResponsavel = null;
            if (Grv.Atendimento?.UsuarioCadastroId != null && Grv.Atendimento.UsuarioCadastroId > 0)
            {
                usuarioResponsavel = await _context.Usuario
                    .Where(x => x.UsuarioId == Grv.Atendimento.UsuarioCadastroId)
                    .Select(x => x.Login)
                    .AsNoTracking()
                    .FirstOrDefaultAsync();
            }

            ResultView = new()
            {
                IdentificadorProcesso = splitted[0].ToInt(),

                Cliente = Grv.Cliente?.Nome,

                Deposito = Grv.Deposito?.Nome,

                EnderecoDeposito = EnderecoDeposito,

                NumeroProcesso = Grv.NumeroFormularioGrv,

                DataHoraGuarda = Grv.DataHoraGuarda ?? DateTime.MinValue,

                Placa = Grv.Placa,

                Chassi = Grv.Chassi,

                Renavam = Grv.Renavam,

                TipoVeiculo = Grv.TipoVeiculo?.Descricao,

                MarcaModelo = Grv.MarcaModelo?.MarcaModelo,

                Cor = Grv.Cor?.CorSecundaria ?? Grv.Cor?.Cor,

                Setor = Grv.EstacionamentoSetor,

                Vaga = Grv.EstacionamentoNumeroVaga,

                LocalizacaoChaveClaviculario = Grv.NumeroChave,

                DataHoraAutorizacaoRetirada = DateTime.Now,

                UsuarioResponsavelAtendimento = usuarioResponsavel,

                PessoaResponsavelLiberacao = respNome?.Trim(),

                DocumentoPessoaResponsavelLiberacao = docFormatado,

                ResponsavelNome = respNome,

                ResponsavelCPF = !string.IsNullOrWhiteSpace(respDoc) ? DocumentHelper.FormatCPF(respDoc) : null,

                ResponsavelCNH = Grv.Atendimento?.ResponsavelCnh,

                FormaLiberacaoCNH = Grv.Atendimento?.FormaLiberacaoCNH,

                FormaLiberacaoCPF = Grv.Atendimento?.FormaLiberacaoCPF,

                FormaLiberacaoPlaca = Grv.Atendimento?.FormaLiberacaoPlaca,

                Mensagem = MensagemViewHelper.SetOk()
            };

            if (Grv.Atendimento != null)
            {
                if (Grv.Atendimento.FormaLiberacao != null)
                {
                    if (Grv.Atendimento.FormaLiberacao.Equals("C"))
                    {
                        ResultView.FormaLiberacao = "Condutor Habilitado";
                    }
                    else
                    {
                        ResultView.FormaLiberacao = "Reboque";
                    }
                }
                else
                {
                    ResultView.FormaLiberacao = "Especial";
                }
            }

            if (Grv.ListagemLacre?.Count > 0)
            {
                ResultView.ListagemLacre = new();

                ResultView.ListagemLacre.AddRange(Grv.ListagemLacre
                    .Select(x => x.Lacre)
                    .OrderBy(x => x)
                    .ToList());
            }

            if (Grv.Atendimento != null)
            {
                ImageListDTO FotoResponsavel = await new AtendimentoService(_context, _mapper, _httpClientFactory)
                    .GetFotoResponsavelAsync(Grv.Atendimento.AtendimentoId, UsuarioId);

                if (FotoResponsavel?.Listagem?.Count > 0)
                {
                    ResultView.FotoResponsavel = FotoResponsavel.Listagem
                        .FirstOrDefault()?
                        .Imagem;
                }
            }

            return ResultView;
        }

        public async Task<MensagemDTO> EntregaSimplificadaAsync(EntregaParameters Parameters, CancellationToken ct)
        {
            MensagemDTO ResultView = new GrvService(_context)
                .ValidateInputGrv(Parameters.IdentificadorProcesso, Parameters.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            //
            // if (Parameters.IdentificadorTipoLiberacao <= 0)
            //     return MensagemViewHelper.SetBadRequest("Precisa ter um tipo de liberação");

            GrvModel Grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == Parameters.IdentificadorProcesso, cancellationToken: ct);

            if (Grv is null)
                return MensagemViewHelper.SetNotFound("Processo não encontrado");

            if (Parameters.IdentificadorTipoLiberacao == 3)
            {
                if (Grv.StatusOperacao.StatusOperacaoId != "3")
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"O Status atual deste Processo não permite o cadastro da Entrega de Leilão. " +
                        $"Descrição do Status atual: {Grv.StatusOperacao.Descricao.ToUpper()}");
                }
            }
            else
            {
                if (Grv.StatusOperacao.StatusOperacaoId != "T" && Grv.StatusOperacao.StatusOperacaoId != "U" &&
                    Grv.StatusOperacao.StatusOperacaoId != "R")
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"O Status atual deste Processo não permite o cadastro da Entrega. " +
                        $"Descrição do Status atual: {Grv.StatusOperacao.Descricao.ToUpper()}");
                }
            }

            if (Parameters.IdentificadorTipoLiberacao != 3)
            {
                List<FaturamentoModel> Faturamentos = await _context.Faturamento
                    .Include(x => x.Atendimento)
                    .Where(x => x.Atendimento.GrvId == Parameters.IdentificadorProcesso && x.Status != "C")
                    .AsNoTracking()
                    .ToListAsync(cancellationToken: ct);

                if (Faturamentos == null)
                {
                    return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamento);
                }

                if (Faturamentos.Exists(x => x.Status == "N"))
                {
                    return MensagemViewHelper.SetBadRequest($"Este Processo possui uma Fatura não paga");
                }

                DateTime DataHoraPorDeposito = new DepositoService(_context)
                    .GetDataHoraPorDeposito(Grv.DepositoId);

                FaturamentoModel UltimoFaturamento = Faturamentos
                    .OrderByDescending(x => x.DataCadastro)
                    .FirstOrDefault();

                if (UltimoFaturamento?.DataPrazoRetiradaVeiculo.HasValue == true &&
                    UltimoFaturamento.DataPrazoRetiradaVeiculo.Value.Date < DataHoraPorDeposito.Date)
                {
                    UltimoFaturamento.DataPrazoRetiradaVeiculo = DataHoraPorDeposito.Date;
                }
            }

            LiberacaoModel Liberacao = new()
            {
                TipoLiberacaoId = 1,

                UsuarioCadastroId = Parameters.IdentificadorUsuario
            };


            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    await _context.Liberacao.AddAsync(Liberacao, ct);

                    await _context.SaveChangesAsync(ct);

                    if (Parameters.IdentificadorTipoLiberacao == 2)
                    {
                        await _context.LiberacaoEspecial
                            .Where(x => x.IdGrv == Parameters.IdentificadorProcesso)
                            .UpdateAsync(x => new LiberacaoEspecialModel() { DataLiberacao = Liberacao.DataCadastro },
                                cancellationToken: ct);
                    }

                    if (Grv.StatusOperacaoId.Equals("R"))
                    {
                        if (Parameters.IdentificadorSaidaReparo == null)
                        {
                            await transaction.RollbackAsync(ct);
                            ResultView = MensagemViewHelper.SetBadRequest("Propriedade obrigatória");
                            return ResultView;
                        }

                        var saidaReparo = await _context.SaidaReparo
                            .AsTracking()
                            .FirstOrDefaultAsync(x => x.Id == Parameters.IdentificadorSaidaReparo.Value,
                                cancellationToken: ct);

                        if (saidaReparo != null)
                        {
                            DateTime dataAtual = DateTime.Now;
                            saidaReparo.DataRetorno = dataAtual;
                            saidaReparo.IdUsuario = Parameters.IdentificadorUsuario;

                            if (saidaReparo.DataPrevisaoRetorno < dataAtual)
                            {
                                saidaReparo.DataPrevisaoRetorno = dataAtual;
                            }
                        }
                    }

                    string statusDestino = Parameters.IdentificadorTipoLiberacao == 3 ? "7" : "E";

                    await _context.Grv
                        .Where(x => x.GrvId == Parameters.IdentificadorProcesso)
                        .UpdateAsync(x => new GrvModel()
                        {
                            LiberacaoId = Liberacao.LiberacaoId,
                            StatusOperacaoId = statusDestino,
                            UsuarioAlteracaoId = Parameters.IdentificadorUsuario,
                            DataAlteracao = DateTime.Now
                        }, cancellationToken: ct);

                    if (Parameters.ResponsavelFoto != null)
                    {
                        new BucketService(_context, _httpClientFactory)
                            .SendFile(BucketNomeTabelaOrigemEnum.EntregaFotoResponsavel, Liberacao.LiberacaoId,
                                Parameters.IdentificadorUsuario, Parameters.ResponsavelFoto);
                    }

                    await _context.SaveChangesAsync(ct);

                    await transaction.CommitAsync(ct);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync(ct);

                    return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                }
            }

            return MensagemViewHelper.SetCreateSuccess();
        }

        public async Task<GrvConsultaLiberacaoDTO> ConsultaGrvLiberadoAsync(string Placa, string Chassi,
            string NumeroProcesso)
        {
            GrvConsultaLiberacaoDTO ResultView = new();

            var erros = new List<string>();

            #region Validação

            if (!string.IsNullOrEmpty(NumeroProcesso) && NumeroProcesso.Length > 14)
                erros.Add("Numero Processo Inválida.");

            if (!string.IsNullOrEmpty(Placa) && !Placa.IsPlaca())
                erros.Add("Placa Inválida.");

            if (!string.IsNullOrEmpty(Chassi) && !Chassi.IsChassi())
                erros.Add("Chassi Inválida.");

            if (string.IsNullOrEmpty(Placa) && string.IsNullOrEmpty(Chassi) && string.IsNullOrEmpty(NumeroProcesso))
                erros.Add("É necessário informar os valores para realizar a consulta.");

            if (erros.Count > 0)
            {
                ResultView.Mensagem.HtmlStatusCode = HtmlStatusCodeEnum.BadRequest;
                ResultView.Mensagem.AvisosImpeditivos.AddRange(erros);
                return ResultView;
            }

            #endregion

            #region Consulta

            var query = _context.Grv
                .Include(x => x.Liberacao)
                .Where(x => new[] { "E", "7" }.Contains(x.StatusOperacaoId))
                .AsNoTracking();

            if (!string.IsNullOrEmpty(Placa))
                query = query.Where(x => x.Placa == Placa);
            if (!string.IsNullOrEmpty(Chassi))
                query = query.Where(x => x.Chassi == Chassi);
            if (!string.IsNullOrEmpty(NumeroProcesso))
                query = query.Where(x => x.NumeroFormularioGrv == NumeroProcesso);

            var grv = await query.FirstOrDefaultAsync();

            #endregion

            if (grv is null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
                return ResultView;
            }

            return new GrvConsultaLiberacaoDTO
            {
                Mensagem = MensagemViewHelper.SetFound(),
                Status = grv.StatusOperacaoId,
                DataLiberacao = DateTimeHelper.FormatDateTime(grv.Liberacao?.DataCadastro,
                    DateTimeHelper.DateTimeFormat.DateTimeFormatted)
            };
        }

        public async Task<MensagemDTO> EntregaAsync(EntregaParameters Parameters, CancellationToken ct)
        {
            GrvModel Grv = null;
            try
            {
                MensagemDTO ResultView = new GrvService(_context)
                    .ValidateInputGrv(Parameters.IdentificadorProcesso, Parameters.IdentificadorUsuario);

                List<string> Erros = new List<string>();
                if (Parameters.IdentificadorTipoLiberacao == 1)
                {
                    if (Parameters.FormaLiberacao is null)
                        Erros.Add("Forma de Liberação precisa ser preenchida");
                    if (!string.IsNullOrWhiteSpace(Parameters.FormaLiberacao.FormaLiberacaoPlaca) &&
                        !Parameters.FormaLiberacao.FormaLiberacaoPlaca.IsPlaca())
                        Erros.Add("Placa inválida");
                    if (string.Equals(Parameters.FlagObjeto, "N") &&
                        !string.IsNullOrWhiteSpace(Parameters.FormaLiberacao.FormaLiberacaoCnh) &&
                        !Parameters.FormaLiberacao.FormaLiberacaoCnh.IsCNH())
                        Erros.Add("CNH inválido");
                    if (!string.IsNullOrWhiteSpace(Parameters.FormaLiberacao.FormaLiberacaoCpf) &&
                        !Parameters.FormaLiberacao.FormaLiberacaoCpf.IsCPF())
                        Erros.Add("CPF inválido");
                }

                if (Parameters.IdentificadorTipoLiberacao == 2)
                {
                    if (Parameters.LiberacaoEspecial is null)
                        Erros.Add("Liberação Especial precisa ser preenchida");
                }

                if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                    Erros.Add("Grv incorreto");

                if (Erros.Count > 0)
                {
                    ResultView = MensagemViewHelper.SetBadRequest(Erros);
                    return ResultView;
                }


                TipoLiberacaoModel TipoLiberacao = await _context
                    .TipoLiberacao
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.TipoLiberacaoId == Parameters.IdentificadorTipoLiberacao,
                        cancellationToken: ct);


                if (Parameters.IdentificadorTipoLiberacao <= 0)
                    return MensagemViewHelper.SetBadRequest("Precisa ter um tipo de liberação");

                if (TipoLiberacao is null)
                    return MensagemViewHelper.SetBadRequest("Não existe esse tipo de liberação");

                var atendimento = await _context.Atendimento
                    .AsTracking()
                    .Where(x => x.GrvId == Parameters.IdentificadorProcesso)
                    .Select(x => new
                    {
                        SaidaParaReparo = x.SaidaParaReparo != null
                            ? new AtendimentoSaidaParaReparoModel
                            {
                                Id = x.SaidaParaReparo.Id,
                                DataPrevisaoRetorno = x.SaidaParaReparo.DataPrevisaoRetorno,
                                DataRetorno = x.SaidaParaReparo.DataRetorno
                            }
                            : null,
                        Grv = new GrvModel
                        {
                            GrvId = x.Grv.GrvId,
                            ClienteId = x.Grv.ClienteId,
                            DepositoId = x.Grv.DepositoId,
                            StatusOperacaoId = x.Grv.StatusOperacaoId,
                            IdEntradaTransalvador = x.Grv.IdEntradaTransalvador,
                            StatusOperacao = new StatusOperacaoModel
                            {
                                StatusOperacaoId = x.Grv.StatusOperacao.StatusOperacaoId,
                                Descricao = x.Grv.StatusOperacao.Descricao
                            },
                            Cliente = new ClienteModel
                            {
                                FlagUsaAlvaraDeLiberacao = x.Grv.Cliente.FlagUsaAlvaraDeLiberacao
                            }
                        },
                        Faturamentos = x.ListagemFaturamento
                            .Where(f => f.Status != "C")
                            .OrderByDescending(f => f.DataCadastro)
                            .Select(f => new FaturamentoModel
                            {
                                FaturamentoId = f.FaturamentoId,
                                Status = f.Status,
                                DataCadastro = f.DataCadastro,
                                DataPrazoRetiradaVeiculo = f.DataPrazoRetiradaVeiculo,
                                ValorFaturado = f.ValorFaturado,
                                ValorPagamento = f.ValorPagamento,
                                ListagemFaturamentoComposicao = f.ListagemFaturamentoComposicao.Select(c =>
                                    new FaturamentoComposicaoModel
                                    {
                                        ValorComposicao = c.ValorComposicao,
                                        ValorDesconto = c.ValorDesconto,
                                        QuantidadeComposicao = c.QuantidadeComposicao,
                                        TipoComposicao = c.TipoComposicao,
                                        FaturamentoServicoTipoVeiculo = new FaturamentoServicoTipoVeiculoModel
                                        {
                                            FaturamentoServicoAssociado = new FaturamentoServicoAssociadoModel
                                            {
                                                FaturamentoServicoTipoId = c.FaturamentoServicoTipoVeiculo
                                                    .FaturamentoServicoAssociado.FaturamentoServicoTipoId
                                            }
                                        }
                                    }).ToList()
                            }).ToList()
                    })
                    .FirstOrDefaultAsync(cancellationToken: ct);

                Grv = atendimento?.Grv;
                if (Grv is null)
                    return MensagemViewHelper.SetNotFound("Processo não encontrado");

                if (Grv.Cliente.FlagUsaAlvaraDeLiberacao == "S" &&
                    string.IsNullOrWhiteSpace(Parameters.NumeroAlvaraLiberacao))
                    return MensagemViewHelper.SetBadRequest(
                        $"É Necessario passar Número do Alvará de Liberação. ");

                var permitirEmissao = await _context.FaturamentoRegra
                    .AnyAsync(x =>
                        x.ClienteId == Grv.ClienteId && x.DepositoId == Grv.DepositoId &&
                        x.FaturamentoRegraTipoId == 11, cancellationToken: ct);

                if (Parameters.IdentificadorTipoLiberacao == 3)
                {
                    if (Grv.StatusOperacao.StatusOperacaoId != "3" && Grv.StatusOperacao.StatusOperacaoId != "6" &&
                        Grv.StatusOperacao.StatusOperacaoId != "2")
                    {
                        return MensagemViewHelper.SetBadRequest(
                            $"O Status atual deste Processo não permite o cadastro da Entrega de Leilão. " +
                            $"Descrição do Status atual: {Grv.StatusOperacao.Descricao.ToUpper()}");
                    }
                }
                else
                {
                    if (Grv.StatusOperacao.StatusOperacaoId != "T" && Grv.StatusOperacao.StatusOperacaoId != "U" &&
                        Grv.StatusOperacao.StatusOperacaoId != "R")
                    {
                        return MensagemViewHelper.SetBadRequest(
                            $"O Status atual deste Processo não permite o cadastro da Entrega. " +
                            $"Descrição do Status atual: {Grv.StatusOperacao.Descricao.ToUpper()}");
                    }
                }

                List<FaturamentoModel> Faturamentos = atendimento?.Faturamentos;

                FaturamentoModel UltimoFaturamento = Faturamentos?.FirstOrDefault();

                if (Parameters.IdentificadorTipoLiberacao != 3)
                {
                    if (Faturamentos == null || !Faturamentos.Any())
                    {
                        return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamento);
                    }

                    if (Faturamentos.Exists(x => x.Status == "N"))
                    {
                        return MensagemViewHelper.SetBadRequest("Este Processo possui uma Fatura não paga");
                    }

                    DateTime DataHoraPorDeposito = new DepositoService(_context)
                        .GetDataHoraPorDeposito(Grv.DepositoId);

                    if (UltimoFaturamento?.DataPrazoRetiradaVeiculo.HasValue == true &&
                        UltimoFaturamento.DataPrazoRetiradaVeiculo.Value.Date < DataHoraPorDeposito.Date)
                    {
                        UltimoFaturamento.DataPrazoRetiradaVeiculo = DataHoraPorDeposito.Date;
                    }
                }

                LiberacaoModel Liberacao = new()
                {
                    TipoLiberacaoId = Parameters.IdentificadorTipoLiberacao,

                    UsuarioCadastroId = Parameters.IdentificadorUsuario
                };


                List<CondutorEquipamentoOpcionalModel> equipamentosOpcionais = null;

                if (Parameters.ListagemEquipamentoOpcional != null &&
                    Parameters.ListagemEquipamentoOpcional.Count > 0)
                {
                    equipamentosOpcionais = new List<CondutorEquipamentoOpcionalModel>();

                    foreach (EquipamentoOpcionalParameters item in Parameters.ListagemEquipamentoOpcional)
                    {
                        CondutorEquipamentoOpcionalModel condutorEquipamentoOpcional = new()
                        {
                            GrvId = Grv.GrvId,
                            EquipamentoOpcionalId = item.IdentificadorEquipamentoOpcional,
                            FlagPossuiEquipamento = item.FlagPossuiEquipamento,
                            UsuarioCadastroId = Parameters.IdentificadorUsuario,
                            DataCadastro = DateTime.Now
                        };

                        if (item.FlagPossuiEquipamento == "S")
                        {
                            condutorEquipamentoOpcional.FlagEquipamentoAvariado = item.FlagEquipamentoAvariado;
                            condutorEquipamentoOpcional.CodigoAvaria = item.IdentificadorTipoAvaria;
                        }

                        equipamentosOpcionais.Add(condutorEquipamentoOpcional);
                    }
                }


                await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct);
                try
                {
                    await _context.Liberacao.AddAsync(Liberacao, ct);

                    if (equipamentosOpcionais != null && equipamentosOpcionais.Count > 0)
                        await _context.CondutorEquipamentoOpcional.AddRangeAsync(equipamentosOpcionais, ct);

                    await _context.SaveChangesAsync(ct);

                    await AtualizarPrazoRetiradaSaidaReparoAsync(atendimento.SaidaParaReparo, UltimoFaturamento,
                        Parameters.IdentificadorUsuario, ct);

                    await AtualizarAlvaraLiberacaoGrvAsync(Grv, Parameters, ct);

                    MensagemDTO erroTransalvador = await ProcessarLiberacaoTransalvadorAsync(Grv, UltimoFaturamento,
                        Liberacao, Parameters, ct);

                    if (erroTransalvador != null)
                    {
                        await transaction.RollbackAsync(ct);
                        return erroTransalvador;
                    }

                    await ProcessarTipoLiberacaoEntregaAsync(Parameters, Liberacao.DataCadastro, ct);

                    if (atendimento.Faturamentos != null && atendimento.Faturamentos.Any(x => x.ValorPagamento > 0))
                        await ProcessarEmissaoNfseAsync(Grv, Parameters.IdentificadorUsuario, permitirEmissao, ct);

                    await AtualizarStatusGrvEntregaAsync(Parameters, Grv, Liberacao.LiberacaoId, ct);

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }

                if (Parameters.ResponsavelFoto != null)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFileAsync(BucketNomeTabelaOrigemEnum.EntregaFotoResponsavel, Liberacao.LiberacaoId,
                            Parameters.IdentificadorUsuario, Parameters.ResponsavelFoto, ct: ct);
                }
                return MensagemViewHelper.SetCreateSuccess();
            }
            catch (Exception ex)
            {
                ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
                if (errorLogger != null)
                {
                    await errorLogger.LogExceptionAsync(
                        $"{nameof(LiberacaoService)}.{nameof(EntregaAsync)}",
                        Grv?.NumeroFormularioGrv ?? Parameters.IdentificadorProcesso.ToString(),
                        ex);
                }

                return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
            }
        }

        private async Task AtualizarPrazoRetiradaSaidaReparoAsync(AtendimentoSaidaParaReparoModel saidaParaReparo,
            FaturamentoModel ultimoFaturamento, int usuarioId, CancellationToken ct)
        {
            if (saidaParaReparo is null)
                return;

            AtendimentoSaidaParaReparoModel saidaReparo = await _context.SaidaReparo
                .AsTracking()
                .FirstOrDefaultAsync(x => x.Id == saidaParaReparo.Id, cancellationToken: ct);

            if (ultimoFaturamento?.DataPrazoRetiradaVeiculo.HasValue == true &&
                ultimoFaturamento.DataPrazoRetiradaVeiculo.Value < saidaReparo.DataPrevisaoRetorno)
            {
                ultimoFaturamento.DataPrazoRetiradaVeiculo = saidaReparo.DataPrevisaoRetorno;

                await _context.Faturamento
                    .Where(x => x.FaturamentoId == ultimoFaturamento.FaturamentoId)
                    .UpdateAsync(x => new FaturamentoModel
                    {
                        DataPrazoRetiradaVeiculo = saidaReparo.DataPrevisaoRetorno,
                        UsuarioAlteracaoId = usuarioId,
                        DataAlteracao = DateTime.Now
                    }, cancellationToken: ct);
            }
        }

        private async Task AtualizarAlvaraLiberacaoGrvAsync(GrvModel grv, EntregaParameters parameters,
            CancellationToken ct)
        {
            if (grv.Cliente.FlagUsaAlvaraDeLiberacao != "S")
                return;

            await _context.Grv
                .Where(x => x.GrvId == grv.GrvId)
                .UpdateAsync(x => new GrvModel
                {
                    Rfid = parameters.NumeroAlvaraLiberacao,
                    UsuarioAlteracaoId = parameters.IdentificadorUsuario,
                    DataAlteracao = DateTime.Now
                }, cancellationToken: ct);
        }

        private async Task<MensagemDTO> ProcessarLiberacaoTransalvadorAsync(GrvModel grv,
            FaturamentoModel ultimoFaturamento, LiberacaoModel liberacao, EntregaParameters parameters,
            CancellationToken ct)
        {
            if (grv.ClienteId != ClienteTransalvadorId || !grv.IdEntradaTransalvador.HasValue)
                return null;

            ICollection<FaturamentoComposicaoModel> composicoes = ultimoFaturamento?.ListagemFaturamentoComposicao;

            decimal valorDiaria = (decimal)composicoes?
                .Where(x => x.FaturamentoServicoTipoVeiculo?.FaturamentoServicoAssociado
                                ?.FaturamentoServicoTipoId == 1
                            || x.TipoComposicao == TipoCobrancaFaturamentoEnum.Diárias)
                .Sum(x => x.ValorComposicao);

            decimal? valorGuincho = grv.FlagComboio == "S" && grv.ReboqueId is null && grv.ReboquistaId is null
                ? (decimal)composicoes?
                    .Where(x => x.FaturamentoServicoTipoVeiculo?.FaturamentoServicoAssociado
                        ?.FaturamentoServicoTipoId == 2)
                    .Sum(x => x.ValorComposicao)
                : null;

            int numDias = (int)composicoes?
                .Where(x => x.FaturamentoServicoTipoVeiculo?.FaturamentoServicoAssociado
                                ?.FaturamentoServicoTipoId == 1
                            || x.TipoComposicao == TipoCobrancaFaturamentoEnum.Diárias)
                .Sum(x => x.QuantidadeComposicao);

            decimal valorDesconto = (decimal)composicoes?
                .Sum(x => x.ValorDesconto);

            decimal valorTotal = (decimal)ultimoFaturamento?.ValorFaturado;

            LiberacaoPatioParameters liberacaoTransalvador = new()
            {
                Id = grv.IdEntradaTransalvador.Value,
                DataLiberacao = liberacao.DataCadastro,
                ValorDiaria = valorDiaria,
                ValorGuincho = valorGuincho,
                NumDias = numDias,
                Desconto = valorDesconto,
                ValorTotal = valorTotal,
                TipoLiberacao = parameters.IdentificadorTipoLiberacao == 1 ? "NORMAL" : "ESPECIAL",
                TipoLiberacaoEspecial =
                    parameters.IdentificadorTipoLiberacao == 2 ? "SOLICITAÇÃO DO ORGÃO" : null,
            };

            TransalvadorService transalvadorService = _provider.GetRequiredService<TransalvadorService>();
            MensagemDTO result = await transalvadorService.LiberacaoVeiculoAsync(liberacaoTransalvador, ct);

            if (result.HtmlStatusCode is not (HtmlStatusCodeEnum.Created or HtmlStatusCodeEnum.Ok))
                return result;

            return null;
        }

        private async Task ProcessarTipoLiberacaoEntregaAsync(EntregaParameters parameters,
            DateTime dataCadastroLiberacao, CancellationToken ct)
        {
            if (parameters.IdentificadorTipoLiberacao == 1 && parameters.FormaLiberacao != null)
            {
                await AtualizarFormaLiberacaoAtendimentoAsync(parameters, ct);
            }
            else if (parameters.IdentificadorTipoLiberacao == 2)
            {
                bool existeLiberacaoEspecial = await _context.LiberacaoEspecial
                    .AnyAsync(x => x.IdGrv == parameters.IdentificadorProcesso, cancellationToken: ct);

                if (existeLiberacaoEspecial)
                {
                    await _context.LiberacaoEspecial
                        .Where(x => x.IdGrv == parameters.IdentificadorProcesso)
                        .UpdateAsync(x => new LiberacaoEspecialModel { DataLiberacao = dataCadastroLiberacao },
                            cancellationToken: ct);
                }
                else if (parameters.LiberacaoEspecial != null)
                {
                    await ProcessarLiberacaoEspecialAsync(parameters, dataCadastroLiberacao, ct);
                }
            }
        }

        private async Task AtualizarFormaLiberacaoAtendimentoAsync(EntregaParameters parameters, CancellationToken ct)
        {
            if (!parameters.IdentificadorAtendimento.HasValue || parameters.IdentificadorAtendimento.Value <= 0)
                return;

            await _context.Atendimento
                .Where(x => x.AtendimentoId == parameters.IdentificadorAtendimento.Value)
                .UpdateAsync(x => new AtendimentoModel()
                {
                    FormaLiberacao = parameters.FormaLiberacao.FormaLiberacao,
                    FormaLiberacaoNome = parameters.FormaLiberacao.FormaLiberacaoNome,
                    FormaLiberacaoCNH = parameters.FormaLiberacao.FormaLiberacaoCnh,
                    FormaLiberacaoCPF = parameters.FormaLiberacao.FormaLiberacaoCpf,
                    FormaLiberacaoPlaca = parameters.FormaLiberacao.FormaLiberacaoPlaca,
                    DataAlteracao = DateTime.Now
                }, cancellationToken: ct);
        }

        private async Task ProcessarLiberacaoEspecialAsync(EntregaParameters parameters, DateTime dataCadastroLiberacao,
            CancellationToken ct)
        {
            await _provider.GetService<LiberacaoEspecialService>()
                .CreateLiberacaoEspecialAsync(parameters.LiberacaoEspecial, dataCadastroLiberacao, ct);
        }

        private async Task ProcessarEmissaoNfseAsync(GrvModel grv, int usuarioId, bool permitirEmissao,
            CancellationToken ct)
        {
            if (_options.Value.Enable && permitirEmissao)
            {
                if (!string.Equals(grv.StatusOperacaoId, "2") && !string.Equals(grv.StatusOperacaoId, "3") &&
                    !string.Equals(grv.StatusOperacaoId, "R"))
                {
                    bool jaTemNotaEmitida = await _context.Nfe
                        .AsNoTracking()
                        .AnyAsync(x => x.GrvId == grv.GrvId && x.Status != "N", cancellationToken: ct);
                    if (jaTemNotaEmitida)
                        return;
                    await _provider
                        .GetService<WSNfseService>()
                        .CreateNfseAsync(grv.GrvId, usuarioId, ct);
                }
            }
        }

        private async Task AtualizarStatusGrvEntregaAsync(EntregaParameters parameters, GrvModel grv, int liberacaoId,
            CancellationToken ct)
        {
            string statusDestino = parameters.IdentificadorTipoLiberacao == 3 ? "7" : "E";

            await _context.Grv
                .Where(x => x.GrvId == parameters.IdentificadorProcesso)
                .UpdateAsync(x => new GrvModel()
                {
                    LiberacaoId = liberacaoId,
                    StatusOperacaoId = statusDestino,
                    UsuarioAlteracaoId = parameters.IdentificadorUsuario,
                    DataAlteracao = DateTime.Now
                }, cancellationToken: ct);
        }
    }
}