using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using WebZi.Plataform.CrossCutting.Date;
using WebZi.Plataform.CrossCutting.Number;
using WebZi.Plataform.CrossCutting.Strings;
using WebZi.Plataform.CrossCutting.Veiculo;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Data.Services.Banco.PIX;
using WebZi.Plataform.Data.Services.ClienteDeposito;
using WebZi.Plataform.Data.Services.Deposito;
using WebZi.Plataform.Data.Services.DetranHub;
using WebZi.Plataform.Data.Services.Localizacao;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Transalvador;
using WebZi.Plataform.Data.Services.WebServices;
using WebZi.Plataform.Domain.DTO.Atendimento;
using WebZi.Plataform.Domain.DTO.Banco;
using WebZi.Plataform.Domain.DTO.Banco.PIX;
using WebZi.Plataform.Domain.DTO.Faturamento;
using WebZi.Plataform.Domain.DTO.Faturamento.Cadastro;
using WebZi.Plataform.Domain.DTO.Faturamento.Servico;
using WebZi.Plataform.Domain.DTO.Faturamento.Simulacao;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.GRV;
using WebZi.Plataform.Domain.DTO.Liberacao;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.DTO.Veiculo;
using WebZi.Plataform.Domain.DTO.WebServices.DetranRio;
using WebZi.Plataform.Domain.DTO.WebServices.Nfe;
using WebZi.Plataform.Domain.DTO.WebServices.Nfse;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Atendimento;
using WebZi.Plataform.Domain.Models.Banco;
using WebZi.Plataform.Domain.Models.Banco.PIX.Dinamico.Persistencia;
using WebZi.Plataform.Domain.Models.Bucket;
using WebZi.Plataform.Domain.Models.Faturamento;
using WebZi.Plataform.Domain.Models.GRV;
using WebZi.Plataform.Domain.Models.Liberacao;
using WebZi.Plataform.Domain.Models.Nfe;
using WebZi.Plataform.Domain.Models.Sistema;
using WebZi.Plataform.Domain.Options;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Domain.ViewModel.Faturamento;
using WebZi.Plataform.Domain.ViewModel.Pagamento;
using WebZi.Plataform.Domain.ViewModel.Transalvador.DAT.Consultar;
using WebZi.Plataform.Domain.Views.Faturamento;
using WebZi.Plataform.Domain.Views.Localizacao;
using Z.EntityFramework.Plus;

namespace WebZi.Plataform.Data.Services.Faturamento
{
    public class FaturamentoService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IOptions<DetranHubOptions> _detranHubOptions;
        private readonly IServiceProvider _provider;

        public FaturamentoService(AppDbContext context)
        {
            _context = context;
        }

        public FaturamentoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IServiceProvider provider, IOptions<DetranHubOptions> detranHubOptions = null)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _provider = provider;
            _detranHubOptions = detranHubOptions;
        }

        private static FaturamentoComposicaoModel AplicarDesconto(FaturamentoComposicaoModel FaturamentoComposicao,
            List<CalculoFaturamentoDescontoModel> ListFaturamentoDesconto)
        {
            if (ListFaturamentoDesconto != null)
            {
                CalculoFaturamentoDescontoModel FaturamentoDesconto = ListFaturamentoDesconto
                    .Find(w => w.FaturamentoServicoTipoVeiculoId ==
                               FaturamentoComposicao.FaturamentoServicoTipoVeiculoId);

                if (FaturamentoDesconto != null)
                {
                    FaturamentoComposicao.UsuarioDescontoId = FaturamentoDesconto.UsuarioDescontoId;

                    FaturamentoComposicao.TipoDesconto = FaturamentoDesconto.TipoDesconto;

                    FaturamentoComposicao.ValorDesconto = FaturamentoDesconto.ValorDesconto;

                    FaturamentoComposicao.QuantidadeDesconto = FaturamentoDesconto.QuantidadeDesconto;

                    FaturamentoComposicao.ObservacaoDesconto = FaturamentoDesconto.ObservacaoDesconto;

                    if (FaturamentoComposicao.TipoDesconto == TipoDescontoFaturamentoEnum.Valor)
                    {
                        decimal valorCalculado = Math.Round(FaturamentoComposicao.ValorComposicao - FaturamentoDesconto.ValorDesconto, 2);
                        FaturamentoComposicao.ValorFaturado = valorCalculado < 0 ? 0 : valorCalculado;
                    }
                    else
                    {
                        FaturamentoComposicao.ValorFaturado = Math.Round(
                            NumberHelper.GetPercentage(FaturamentoComposicao.ValorComposicao,
                                FaturamentoDesconto.QuantidadeDesconto), 2);
                    }
                }
            }

            return FaturamentoComposicao;
        }

        private static FaturamentoComposicaoModel AplicarQuantidadeAlterada(
            FaturamentoComposicaoModel FaturamentoComposicao,
            CalculoFaturamentoQuantidadeAlteradaModel FaturamentoQuantidadeAlterada, int quantidadeCalculada)
        {
            if (!FaturamentoQuantidadeAlterada.QuantidadeAjuste.HasValue)
            {
                return FaturamentoComposicao;
            }

            int quantidadeAjusteInformado = FaturamentoQuantidadeAlterada.QuantidadeAjuste.Value;
            int quantidadeAjuste = quantidadeAjusteInformado == 0
                ? -quantidadeCalculada
                : quantidadeAjusteInformado;

            if (quantidadeAjuste < 0)
            {
                int quantidadeARemover = Math.Abs(quantidadeAjuste);
                if (quantidadeARemover > quantidadeCalculada)
                {
                    throw new ArgumentException(
                        $"A quantidade a remover ({quantidadeARemover}) não pode ser maior que a quantidade calculada ({quantidadeCalculada})");
                }
            }

            int quantidadeFinal = quantidadeCalculada + quantidadeAjuste;
            if (quantidadeFinal < 0)
            {
                throw new ArgumentException(
                    $"A quantidade final ({quantidadeFinal}) não pode ser menor que 0");
            }

            FaturamentoQuantidadeAlterada.QuantidadeAlterada = quantidadeAjuste;

            FaturamentoComposicao.UsuarioAlteracaoQuantidadeId =
                FaturamentoQuantidadeAlterada.UsuarioAlteracaoQuantidadeId;

            FaturamentoComposicao.QuantidadeAlterada = FaturamentoQuantidadeAlterada.QuantidadeAlterada;

            FaturamentoComposicao.ObservacaoQuantidadeAlterada =
                FaturamentoQuantidadeAlterada.ObservacaoQuantidadeAlterada;

            return FaturamentoComposicao;
        }

        private static DateTime CalcularDataVencimento(CalculoFaturamentoParametroModel ParametrosCalculoFaturamento,
            CalculoDiariasModel CalculoDiarias, DateTime? dataFinal = null, bool adicionalDiaVencimento = false)
        {
            if (!dataFinal.HasValue)
            {
                dataFinal = ParametrosCalculoFaturamento.DataHoraPorDeposito;
            }

            DateTime dataVencimento = dataFinal.Value;

            dataVencimento = adicionalDiaVencimento ? dataVencimento.SetTime(23, 59, 59) : DateTime.Today;

            // Se for pra cobrar por dias corridos, não é preciso verificar dias não úteis
            if (CalculoDiarias.FlagCobrarDiariasDiasCorridos)
            {
                return dataVencimento;
            }

            // Se for identificado que o dia é Sábado, Domingo ou Feriado, irá somar dias até que o dia seja um dia útil
            while (true)
            {
                if (dataVencimento.DayOfWeek == DayOfWeek.Saturday) //1. Se for Sábado
                {
                    dataVencimento = dataVencimento.AddDays(2);
                }
                else if (dataVencimento.DayOfWeek == DayOfWeek.Sunday) //2. Se for Domingo
                {
                    dataVencimento = dataVencimento.AddDays(1);
                }
                else if (CalculoDiarias.Feriados != null &&
                         CalculoDiarias.Feriados.Any(x => x.Date == dataVencimento.Date)) //3. Se for Feriado
                {
                    dataVencimento = dataVencimento.AddDays(1);
                }
                else
                {
                    break; // É um dia útil
                }
            }

            return dataVencimento;
        }

        private static async Task<List<CalculoTributacaoModel>> CalcularTributacaoAsync(AppDbContext _context,
            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento, decimal valorCalculado,
            string notaFiscalCnpj, string notaFiscalMunicipio, string notaFiscalUF, CancellationToken ct = default)
        {
            if (valorCalculado <= 0 && string.IsNullOrWhiteSpace(notaFiscalCnpj) ||
                string.IsNullOrWhiteSpace(notaFiscalMunicipio) || string.IsNullOrWhiteSpace(notaFiscalUF))
            {
                return null;
            }

            List<ViewFaturamentoServicoAssociadoVeiculoModel> ServicosTributados = await _context
                .ViewFaturamentoServicoAssociadoVeiculo
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId
                            && x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId
                            && x.TipoVeiculoId == ParametrosCalculoFaturamento.TipoVeiculoId
                            && x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId
                            && x.FlagTributacao == "S"
                            && x.DataVigenciaFinal == null)
                .AsNoTracking()
                .ToListAsync(ct);

            if (ServicosTributados == null || ServicosTributados.Count == 0)
            {
                return null;
            }

            ViewEnderecoCompletoModel Endereco = await _context.EnderecoCompleto
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.CEPId == ParametrosCalculoFaturamento.ClienteDeposito.Deposito.CEPId, ct);

            if (Endereco == null)
            {
                return null;
            }

            if (StringHelper.Normalize(notaFiscalMunicipio) != StringHelper.Normalize(Endereco.Municipio) ||
                notaFiscalUF != Endereco.UF)
            {
                return null;
            }

            #region Selecionar Regras do Faturamento

            FaturamentoRegraModel FaturamentoRegra = await _context.FaturamentoRegra
                .Include(x => x.FaturamentoRegraTipo)
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId
                            && x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId
                            && x.FaturamentoRegraTipo.Codigo == FaturamentoRegraTipoEnum.DescontoISS)
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);

            if (FaturamentoRegra != null && Convert.ToDecimal(FaturamentoRegra.Valor) > valorCalculado)
            {
                return null;
            }

            #endregion Selecionar Regras do Faturamento

            List<CalculoTributacaoModel> Tributacoes = new();

            CalculoTributacaoModel Tributacao;

            foreach (ViewFaturamentoServicoAssociadoVeiculoModel item in ServicosTributados)
            {
                if (item.FaturamentoRegraTipoCodigo == FaturamentoRegraTipoEnum.DescontoISS)
                {
                    continue;
                }

                Tributacao = new CalculoTributacaoModel
                {
                    FaturamentoServicoTipoVeiculoId = item.FaturamentoServicoTipoVeiculoId,

                    FaturamentoServicoAssociadoId = item.FaturamentoServicoAssociadoId,

                    TipoComposicao = item.TipoCobranca,

                    TipoLancamento = TipoLancamentoFaturamentoEnum.Débito,

                    QuantidadeComposicao = 1,

                    ValorTipoComposicao = item.PrecoPadrao
                };

                if (Tributacao.TipoComposicao == "P")
                {
                    Tributacao.ValorComposicao = valorCalculado * (item.PrecoPadrao / 100);

                    Tributacao.ValorFaturado = Tributacao.ValorComposicao;
                }
                else if (Tributacao.TipoComposicao == "V")
                {
                    Tributacao.ValorComposicao = item.PrecoPadrao;

                    Tributacao.ValorFaturado = Tributacao.ValorComposicao;
                }

                Tributacao.ValorComposicao *= -1;

                Tributacao.ValorFaturado *= -1;

                Tributacoes.Add(Tributacao);
            }

            return Tributacoes;
        }

        private static List<CalculoTributacaoModel> CalcularTributacao(AppDbContext _context,
            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento, decimal valorCalculado,
            string notaFiscalCnpj, string notaFiscalMunicipio, string notaFiscalUF)
        {
            if (valorCalculado <= 0 && string.IsNullOrWhiteSpace(notaFiscalCnpj) ||
                string.IsNullOrWhiteSpace(notaFiscalMunicipio) || string.IsNullOrWhiteSpace(notaFiscalUF))
            {
                return null;
            }

            List<ViewFaturamentoServicoAssociadoVeiculoModel> ServicosTributados = _context
                .ViewFaturamentoServicoAssociadoVeiculo
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId
                            && x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId
                            && x.TipoVeiculoId == ParametrosCalculoFaturamento.TipoVeiculoId
                            && x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId
                            && x.FlagTributacao == "S"
                            && x.DataVigenciaFinal == null)
                .AsNoTracking()
                .ToList();

            if (ServicosTributados == null)
            {
                return null;
            }

            ViewEnderecoCompletoModel Endereco = _context.EnderecoCompleto
                .AsNoTracking()
                .FirstOrDefault(x => x.CEPId == ParametrosCalculoFaturamento.ClienteDeposito.Deposito.CEPId);

            if (Endereco == null)
            {
                return null;
            }

            if (StringHelper.Normalize(notaFiscalMunicipio) != StringHelper.Normalize(Endereco.Municipio) ||
                notaFiscalUF != Endereco.UF)
            {
                return null;
            }

            #region Selecionar Regras do Faturamento

            FaturamentoRegraModel FaturamentoRegra = _context.FaturamentoRegra
                .Include(x => x.FaturamentoRegraTipo)
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId
                            && x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId
                            && x.FaturamentoRegraTipo.Codigo == FaturamentoRegraTipoEnum.DescontoISS)
                .AsNoTracking()
                .FirstOrDefault();

            if (FaturamentoRegra != null && Convert.ToDecimal(FaturamentoRegra.Valor) > valorCalculado)
            {
                return null;
            }

            #endregion Selecionar Regras do Faturamento

            List<CalculoTributacaoModel> Tributacoes = new();

            CalculoTributacaoModel Tributacao;

            foreach (ViewFaturamentoServicoAssociadoVeiculoModel item in ServicosTributados)
            {
                if (item.FaturamentoRegraTipoCodigo == FaturamentoRegraTipoEnum.DescontoISS)
                {
                    continue;
                }

                Tributacao = new CalculoTributacaoModel
                {
                    FaturamentoServicoTipoVeiculoId = item.FaturamentoServicoTipoVeiculoId,

                    FaturamentoServicoAssociadoId = item.FaturamentoServicoAssociadoId,

                    TipoComposicao = item.TipoCobranca,

                    TipoLancamento = TipoLancamentoFaturamentoEnum.Débito,

                    QuantidadeComposicao = 1,

                    ValorTipoComposicao = item.PrecoPadrao
                };

                if (Tributacao.TipoComposicao == "P")
                {
                    Tributacao.ValorComposicao = valorCalculado * (item.PrecoPadrao / 100);

                    Tributacao.ValorFaturado = Tributacao.ValorComposicao;
                }
                else if (Tributacao.TipoComposicao == "V")
                {
                    Tributacao.ValorComposicao = item.PrecoPadrao;

                    Tributacao.ValorFaturado = Tributacao.ValorComposicao;
                }

                Tributacao.ValorComposicao *= -1;

                Tributacao.ValorFaturado *= -1;

                Tributacoes.Add(Tributacao);
            }

            return Tributacoes;
        }

        private static string ObterNomeServicoGrv(ViewFaturamentoServicoGrvModel servico)
        {
            if (!string.IsNullOrWhiteSpace(servico.ServicoDescricao))
            {
                return servico.ServicoDescricao.Trim();
            }

            if (!string.IsNullOrWhiteSpace(servico.Descricao))
            {
                return servico.Descricao.Trim();
            }

            return $"Serviço Tipo ID {servico.FaturamentoServicoTipoId}";
        }

        private static bool CheckServicoDeveSerCalculado(
            ViewFaturamentoServicoGrvModel FaturamentoServicoGrv,
            FaturamentoModel UltimoFaturamento,
            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento)
        {
            return CheckServicoDeveSerCalculado(FaturamentoServicoGrv, UltimoFaturamento, ParametrosCalculoFaturamento,
                out _);
        }

        private static bool CheckServicoDeveSerCalculado(
            ViewFaturamentoServicoGrvModel FaturamentoServicoGrv,
            FaturamentoModel UltimoFaturamento,
            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento,
            out string motivoNaoCalculo)
        {
            motivoNaoCalculo = "";

            if (ParametrosCalculoFaturamento.FaturamentoProdutoId != "DEP" &&
                ParametrosCalculoFaturamento.FaturamentoProdutoId != "DRF" &&
                FaturamentoServicoGrv.FaturamentoServicoGrvId == 0)
            {
                motivoNaoCalculo =
                    $"Serviço avulso não é suportado para o produto '{ParametrosCalculoFaturamento.FaturamentoProdutoId}' (suportado apenas para 'DEP' e 'DRF')";
                return false;
            }
            else if (FaturamentoServicoGrv.FlagPermiteAlteracaoValor == "S" &&
                     FaturamentoServicoGrv.Valor <= 0)
            {
                string valorFormatado = FaturamentoServicoGrv.Valor.HasValue
                    ? FaturamentoServicoGrv.Valor.Value.ToString("F2", CultureInfo.InvariantCulture)
                    : "nulo";
                motivoNaoCalculo =
                    $"Serviço permite alteração de valor, porém o valor informado é menor ou igual a zero (Valor = {valorFormatado})";
                return false;
            }
            else if (FaturamentoServicoGrv.FlagRealizarCobranca == "N")
            {
                motivoNaoCalculo = "Serviço marcado para não realizar cobrança ";
                return false;
            }
            else if (!ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                     FaturamentoServicoGrv.FlagCobrarSomentePrimeiraFatura == "S")
            {
                motivoNaoCalculo =
                    "Serviço configurado para cobrar somente na primeira fatura e a operação atual não é um faturamento completo/inicial";
                return false;
            }
            else if (FaturamentoServicoGrv.FlagCobrarSomentePrimeiraFatura == "S" &&
                     UltimoFaturamento != null &&
                     UltimoFaturamento.Status == "P")
            {
                motivoNaoCalculo =
                    "Serviço configurado para cobrar somente na primeira fatura e a última fatura já foi quitada";
                return false;
            }
            else if (ParametrosCalculoFaturamento.IsComboio &&
                     FaturamentoServicoGrv.FlagRebocada == "S")
            {
                motivoNaoCalculo =
                    "Serviço não é cobrado quando o veículo não utiliza reboque / entrada no depósito em comboio";
                return false;
            }
            else if (FaturamentoServicoGrv.FaturamentoRegraTipoCodigo != null &&
                     FaturamentoServicoGrv.FaturamentoRegraTipoCodigo ==
                     FaturamentoRegraTipoEnum.CobrarTarifaBancaria &&
                     !ParametrosCalculoFaturamento.TipoMeioCobrancaId.Equals(1))
            {
                motivoNaoCalculo =
                    $"Serviço possui regra de Cobrança de Tarifa Bancária exclusiva para Boleto (Meio de Cobrança utilizado: {ParametrosCalculoFaturamento.TipoMeioCobrancaId})";
                return false;
            }

            return true;
        }

        private static string CreateNumeroIdentificacao(CalculoFaturamentoParametroModel ParametrosCalculoFaturamento,
            int Sequencia)
        {
            return StringHelper.AddCharToLeft(ParametrosCalculoFaturamento.NumeroFormularioGrv, '0', 9) +
                   StringHelper.AddCharToLeft(ParametrosCalculoFaturamento.ClienteDeposito.DepositoId.ToString(), '0',
                       4) +
                   StringHelper.AddCharToLeft(Sequencia.ToString(), '0', 3);
        }

        private async Task DeleteTipoMeioCobrancaAtual(int FaturamentoId, TipoMeioCobrancaModel TipoMeioCobrancaAtual,
            CancellationToken ct)
        {
            if (TipoMeioCobrancaAtual.Alias == TipoMeioCobrancaAliasEnum.Boleto ||
                TipoMeioCobrancaAtual.Alias == TipoMeioCobrancaAliasEnum.BoletoEspecial)
            {
                await new BoletoService(_context, _httpClientFactory)
                    .CancelAsync(FaturamentoId, ct);
            }
            else if (TipoMeioCobrancaAtual.Alias == TipoMeioCobrancaAliasEnum.PixEstatico)
            {
                await _context.PixEstatico
                    .Where(x => x.FaturamentoId == FaturamentoId)
                    .DeleteAsync(ct);
            }
            else if (TipoMeioCobrancaAtual.Alias == TipoMeioCobrancaAliasEnum.PixDinamico)
            {
                int? pixDinamicoId = await _context.PixDinamico
                    .Where(x => x.FaturamentoId == FaturamentoId)
                    .Select(x => x.PixDinamicoId)
                    .FirstOrDefaultAsync(ct);

                if (pixDinamicoId.HasValue)
                {
                    await _context.PixDinamicoConsulta
                        .Where(x => x.PixDinamicoId == pixDinamicoId)
                        .DeleteAsync(ct);
                    await _context.PixDinamico
                        .Where(x => x.FaturamentoId == FaturamentoId)
                        .DeleteAsync(ct);
                }
            }
        }

        private async Task<string> ObterDescricaoTipoVeiculoAsync(int tipoVeiculoId, CancellationToken ct = default)
        {
            if (tipoVeiculoId <= 0)
            {
                return "Não informado";
            }

            string nomeTipoVeiculo = await _context.TipoVeiculo
                .AsNoTracking()
                .Where(x => x.TipoVeiculoId == (byte)tipoVeiculoId)
                .Select(x => x.Descricao)
                .FirstOrDefaultAsync(ct);

            return !string.IsNullOrWhiteSpace(nomeTipoVeiculo)
                ? $"{nomeTipoVeiculo.Trim()}"
                : "";
        }

        private string ObterDescricaoTipoVeiculo(int tipoVeiculoId)
        {
            if (tipoVeiculoId <= 0)
            {
                return "Não informado";
            }

            string nomeTipoVeiculo = _context.TipoVeiculo
                .AsNoTracking()
                .Where(x => x.TipoVeiculoId == (byte)tipoVeiculoId)
                .Select(x => x.Descricao)
                .FirstOrDefault();

            return !string.IsNullOrWhiteSpace(nomeTipoVeiculo)
                ? $"{nomeTipoVeiculo.Trim()}"
                : "";
        }

        public async Task<(FaturamentoModel Faturamento, CalculoDiariasModel CalculoDiarias)> FaturarAsync(
            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento,
            CancellationToken ct = default)
        {
            if (ParametrosCalculoFaturamento.DataHoraFinalParaCalculo == DateTime.MinValue)
            {
                ParametrosCalculoFaturamento.DataHoraFinalParaCalculo =
                    ParametrosCalculoFaturamento.DataHoraPorDeposito;
            }
            #region Selecionar o Atendimento

            AtendimentoModel Atendimento = null;

            if (!ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                Atendimento = await _context.Atendimento
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.GrvId == ParametrosCalculoFaturamento.GrvId, ct);
            }

            #endregion Selecionar o Atendimento

            #region Verificação de Faturamentos anteriores

            // Faturamento.Status:
            // N = Novo Faturamento/Não Pago;
            // A = Faturamento Adicional e Não Pago (Pra quando a Fatura foi paga em atraso);
            // C = Cancelado, pra quando foi gerada uma Fatura para uma Fatura Vencida e que não foi paga;
            // P = Fatura Paga.

            // Se existir ao menos 1 Fatura paga, não deve dar Desconto
            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                if (await _context.Faturamento
                        .Where(x => x.AtendimentoId == Atendimento.AtendimentoId
                                    && x.Status == "P")
                        .AsNoTracking()
                        .AnyAsync(ct))
                {
                    // Faturamentos adicionais não podem receber descontos
                    ParametrosCalculoFaturamento.FaturamentoAdicional = true;
                }
            }

            // Consulta da última Fatura para cancelar
            FaturamentoModel UltimoFaturamento = null;

            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                UltimoFaturamento = await _context.Faturamento
                    .OrderByDescending(x => x.FaturamentoId)
                    .FirstOrDefaultAsync(x => x.AtendimentoId == Atendimento.AtendimentoId, ct);

                if (UltimoFaturamento != null)
                {
                    #region Cancelar o Faturamento atual

                    string statusAnterior = UltimoFaturamento.Status;

                    if (UltimoFaturamento.Status != "P")
                    {
                        UltimoFaturamento.UsuarioAlteracaoId = Atendimento.UsuarioCadastroId;

                        UltimoFaturamento.Status = "C";

                        UltimoFaturamento.DataAlteracao = ParametrosCalculoFaturamento.DataHoraPorDeposito;

                        if (!ParametrosCalculoFaturamento.IsSimulacao)
                        {
                            _context.Faturamento.Update(UltimoFaturamento);
                        }
                    }

                    if (ParametrosCalculoFaturamento.TipoMeioCobrancaId == 0)
                    {
                        ParametrosCalculoFaturamento.TipoMeioCobrancaId = UltimoFaturamento.TipoMeioCobrancaId;
                    }

                    #endregion Cancelar o Faturamento atual

                    // Se a Fatura for Nova, então está sendo cancelada e gerada uma nova, incluindo a aplicação dos Descontos caso houver.
                    if (statusAnterior == "A" || ParametrosCalculoFaturamento.FaturamentoAdicional)
                    {
                        ParametrosCalculoFaturamento.FlagFaturamentoCompleto = false;
                    }
                }
            }

            #endregion Verificação de Faturamentos anteriores


            #region Selecionar os Serviços cadastrados no GRV

            List<ViewFaturamentoServicoGrvModel> FaturamentoServicosGrvs = new();

            if (!ParametrosCalculoFaturamento.FaturarSemGrv &&
                (!ParametrosCalculoFaturamento.IsLeilaoStatus || UltimoFaturamento != null))
            {
                FaturamentoServicosGrvs = await _context.ViewFaturamentoServicoGrv
                    .Where(x => x.GrvId == ParametrosCalculoFaturamento.GrvId &&
                                x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId &&
                                x.FlagTributacao == "N" &&
                                (x.FlagRealizarCobranca == null || x.FlagRealizarCobranca == "S") &&
                                (x.FlagCobrarGGV == "N" || (x.FlagCobrarGGV == "S" && x.Valor > 0)))
                    .AsNoTracking()
                    .ToListAsync(ct);

                if (FaturamentoServicosGrvs?.Count == 0)
                {
                    string tipoVeiculo =
                        await ObterDescricaoTipoVeiculoAsync(ParametrosCalculoFaturamento.TipoVeiculoId, ct);
                    throw new Exception(
                        $"Não foi encontrado Serviço associado a este Processo  para o tipo de veículo: {tipoVeiculo} e Produto: '{ParametrosCalculoFaturamento.FaturamentoProdutoId}' (verifique se os serviços do processo estão ativos para cobrança e possuem valor).");
                }
            }

            #endregion Selecionar os Serviços cadastrados no GRV

            #region Selecionar todos os Serviços associados ao CLIDEP, incluindo os com a Vigência finalizada

            List<ViewFaturamentoServicoAssociadoVeiculoModel> FaturamentoServicosAssociadosVeiculos = await _context
                .ViewFaturamentoServicoAssociadoVeiculo
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId &&
                            x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId &&
                            x.TipoVeiculoId == ParametrosCalculoFaturamento.TipoVeiculoId &&
                            x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId &&
                            x.DataVigenciaFinal == null)
                .AsNoTracking()
                .ToListAsync(ct);

            if (FaturamentoServicosAssociadosVeiculos?.Count == 0)
            {
                string tipoVeiculo =
                    await ObterDescricaoTipoVeiculoAsync(ParametrosCalculoFaturamento.TipoVeiculoId, ct);
                throw new Exception(
                    $"Não foi encontrado Serviço ativo com vigência associado aos parâmetros: Cliente , Depósito, Tipo de Veículo ({tipoVeiculo}) e Produto '{ParametrosCalculoFaturamento.FaturamentoProdutoId}'.");
            }

            if (ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                FaturamentoServicosGrvs = _mapper
                    .Map<List<ViewFaturamentoServicoGrvModel>>(FaturamentoServicosAssociadosVeiculos
                        .Where(x => x.DataVigenciaFinal == null)
                        .ToList());
            }

            if (FaturamentoServicosGrvs?.Count == 0)
            {
                string tipoVeiculo =
                    await ObterDescricaoTipoVeiculoAsync(ParametrosCalculoFaturamento.TipoVeiculoId, ct);
                throw new Exception(
                    $"Não foi encontrado Serviço registrado para faturamento do tipo de veículo: {tipoVeiculo} (Produto: '{ParametrosCalculoFaturamento.FaturamentoProdutoId}').");
            }

            #endregion Selecionar todos os Serviços associados ao CLIDEP, incluindo os com a Vigência finalizada


            #region Cálculo das Diárias

            CalculoDiariasModel CalculoDiarias = await new CalculoDiariasService(_context)
                .CalcularAsync(ParametrosCalculoFaturamento, ct);

            ParametrosCalculoFaturamento.DataHoraInicialParaCalculo = CalculoDiarias.DataHoraInicialParaCalculo;

            #endregion Cálculo das Diárias

            #region Composição do Faturamento

            CalculoFaturamentoQuantidadeAlteradaModel FaturamentoQuantidadeAlterada = new();

            List<FaturamentoComposicaoModel> FaturamentoComposicoes = new();

            FaturamentoComposicaoModel FaturamentoComposicao = new();

            ViewFaturamentoServicoAssociadoVeiculoModel FaturamentoServicoAssociadoVeiculo = new();

            List<ViewFaturamentoServicoAssociadoVeiculoModel>
                FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas = new();

            List<string> servicosDesconsiderados = new();

            decimal ValorFaturado = 0;
            int DiariasCalculadas = 0;
            int Horas = 0;

            foreach (ViewFaturamentoServicoGrvModel FaturamentoServicoGrv in FaturamentoServicosGrvs)
            {
                if (!CheckServicoDeveSerCalculado(FaturamentoServicoGrv, UltimoFaturamento,
                        ParametrosCalculoFaturamento, out string motivoNaoCalculo))
                {
                    string nomeServico = ObterNomeServicoGrv(FaturamentoServicoGrv);
                    servicosDesconsiderados.Add(
                        $"'{nomeServico}': {motivoNaoCalculo}");
                    continue;
                }

                FaturamentoComposicao = new()
                {
                    FaturamentoServicoTipoVeiculoId = FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId,

                    TipoComposicao = FaturamentoServicoGrv.TipoCobranca,

                    ValorTipoComposicao = FaturamentoServicoGrv.PrecoPadrao,
                };

                // DIÁRIAS
                if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Diárias)
                {
                    FaturamentoQuantidadeAlterada = null;

                    if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                        ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas?.Count > 0)
                    {
                        FaturamentoQuantidadeAlterada = ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas
                            .Find(w => w.FaturamentoServicoTipoVeiculoId ==
                                       FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId);
                    }

                    if (new[] { "AM", "VI" }.Contains(FaturamentoServicoGrv.FormaCobranca))
                    {
                        DiariasCalculadas = CalculoDiarias.Diarias;

                        if (FaturamentoServicoGrv.FormaCobranca == "AM")
                        {
                            FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas =
                                FaturamentoServicosAssociadosVeiculos
                                    .Where(x => (x.FaturamentoServicoTipoId ==
                                                 FaturamentoServicoGrv.FaturamentoServicoTipoId &&
                                                 (ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date >=
                                                  x.DataVigenciaInicial &&
                                                  ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date <=
                                                  x.DataVigenciaFinal)) ||
                                                ParametrosCalculoFaturamento.DataHoraInicialParaCalculo <=
                                                x.DataVigenciaFinal || x.DataVigenciaFinal == null)
                                    .ToList();

                            foreach (ViewFaturamentoServicoAssociadoVeiculoModel FaturamentoServicoAssociadoVeiculoAmbos
                                     in FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas)
                            {
                                CalculoDiarias.Diarias = GetQuantidadeDiasServicoDiarias(
                                    FaturamentoServicoAssociadoVeiculoAmbos,
                                    ParametrosCalculoFaturamento.DataHoraInicialParaCalculo,
                                    ParametrosCalculoFaturamento.DataHoraPorDeposito);

                                if (CalculoDiarias.Diarias >= DiariasCalculadas)
                                {
                                    CalculoDiarias.Diarias = DiariasCalculadas;

                                    DiariasCalculadas = 0;
                                }
                                else
                                {
                                    DiariasCalculadas -= CalculoDiarias.Diarias;
                                }

                                FaturamentoComposicao.FaturamentoServicoTipoVeiculoId =
                                    FaturamentoServicoAssociadoVeiculoAmbos.FaturamentoServicoTipoVeiculoId;

                                FaturamentoComposicao.TipoComposicao =
                                    FaturamentoServicoAssociadoVeiculoAmbos.TipoCobranca;

                                FaturamentoComposicao.ValorTipoComposicao =
                                    FaturamentoServicoAssociadoVeiculoAmbos.PrecoPadrao;

                                if (FaturamentoQuantidadeAlterada != null)
                                {
                                    int quantidadeCalculada = CalculoDiarias.Diarias;
                                    FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                        FaturamentoQuantidadeAlterada, quantidadeCalculada);
                                    CalculoDiarias.Diarias = quantidadeCalculada + Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                                    if (CalculoDiarias.Diarias < 0)
                                    {
                                        throw new ArgumentException(
                                            $"A quantidade final não pode ser negativa. Quantidade calculada: {quantidadeCalculada}, Ajuste: {FaturamentoComposicao.QuantidadeAlterada}");
                                    }
                                }

                                FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                                FaturamentoComposicao.ValorComposicao = Math.Round(
                                    FaturamentoServicoAssociadoVeiculoAmbos.PrecoPadrao * CalculoDiarias.Diarias, 2);

                                FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;

                                if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                                    ParametrosCalculoFaturamento.FaturamentoDescontos?.Count > 0)
                                {
                                    FaturamentoComposicao = AplicarDesconto(FaturamentoComposicao,
                                        ParametrosCalculoFaturamento.FaturamentoDescontos);
                                }

                                FaturamentoComposicao.TipoLancamento = TipoLancamentoFaturamentoEnum.Crédito;

                                ValorFaturado += FaturamentoComposicao.ValorFaturado;

                                FaturamentoComposicoes.Add(FaturamentoComposicao);

                                if (DiariasCalculadas == 0)
                                {
                                    break;
                                }
                            }

                            continue;
                        }
                        else if (FaturamentoServicoGrv.FormaCobranca == "VI")
                        {
                            FaturamentoServicoAssociadoVeiculo = FaturamentoServicosAssociadosVeiculos
                                .OrderBy(x => x.DataVigenciaInicial)
                                .FirstOrDefault(x =>
                                    x.FaturamentoServicoTipoId == FaturamentoServicoGrv.FaturamentoServicoTipoId
                                    && (x.DataVigenciaFinal >=
                                        ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date ||
                                        x.DataVigenciaFinal == null));

                            if (FaturamentoQuantidadeAlterada != null)
                            {
                                int quantidadeCalculada = CalculoDiarias.Diarias;

                                FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                    FaturamentoQuantidadeAlterada, quantidadeCalculada);

                                CalculoDiarias.Diarias += Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                            }

                            FaturamentoComposicao.TipoComposicao = FaturamentoServicoAssociadoVeiculo.TipoCobranca;

                            FaturamentoComposicao.FaturamentoServicoTipoVeiculoId = FaturamentoServicoAssociadoVeiculo
                                .FaturamentoServicoTipoVeiculoId;

                            FaturamentoComposicao.ValorTipoComposicao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;

                            FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                            FaturamentoComposicao.ValorComposicao =
                                Math.Round(FaturamentoComposicao.ValorTipoComposicao * CalculoDiarias.Diarias, 2);

                            FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                        }
                    }
                    else
                    {
                        if (FaturamentoQuantidadeAlterada != null)
                        {
                            int quantidadeCalculada = CalculoDiarias.Diarias;

                            FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                FaturamentoQuantidadeAlterada, quantidadeCalculada);

                            CalculoDiarias.Diarias += Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                        }

                        FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                        FaturamentoComposicao.ValorComposicao =
                            Math.Round(FaturamentoServicoGrv.PrecoPadrao * CalculoDiarias.Diarias, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Horas)
                {
                    if (string.IsNullOrWhiteSpace(FaturamentoServicoGrv.TempoTrabalhado))
                    {
                        continue;
                    }

                    FaturamentoComposicao.QuantidadeComposicao = Math.Round(
                        Convert.ToDecimal(TimeSpan.Parse(FaturamentoServicoGrv.TempoTrabalhado).TotalHours), 2);

                    decimal precoUnitario =
                        (FaturamentoServicoGrv.Valor.HasValue && FaturamentoServicoGrv.Valor.Value > 0)
                            ? FaturamentoServicoGrv.Valor.Value
                            : FaturamentoServicoGrv.PrecoPadrao;

                    FaturamentoComposicao.ValorTipoComposicao = precoUnitario;

                    FaturamentoComposicao.ValorComposicao = Math.Round(
                        precoUnitario * FaturamentoComposicao.QuantidadeComposicao.Value, 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Quantidade)
                {
                    FaturamentoQuantidadeAlterada = null;

                    if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                        ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas?.Count > 0)
                    {
                        FaturamentoQuantidadeAlterada = ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas
                            .Find(w => w.FaturamentoServicoTipoVeiculoId ==
                                       FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId);
                    }

                    if (FaturamentoServicoGrv.FlagRebocada == "S")
                    {
                        FaturamentoComposicao.QuantidadeComposicao = 1;

                        if (FaturamentoServicoGrv.FormaCobranca == "VI")
                        {
                            FaturamentoServicoAssociadoVeiculo = FaturamentoServicosAssociadosVeiculos
                                .OrderBy(x => x.DataVigenciaInicial)
                                .FirstOrDefault(x =>
                                    x.FaturamentoServicoTipoId == FaturamentoServicoGrv.FaturamentoServicoTipoId
                                    && (x.DataVigenciaFinal >=
                                        ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date ||
                                        x.DataVigenciaFinal == null));

                            FaturamentoServicoGrv.PrecoPadrao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;

                            FaturamentoComposicao.FaturamentoServicoTipoVeiculoId = FaturamentoServicoAssociadoVeiculo
                                .FaturamentoServicoTipoVeiculoId;

                            FaturamentoComposicao.ValorTipoComposicao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;
                        }
                    }
                    else
                    {
                        FaturamentoComposicao.QuantidadeComposicao =
                            FaturamentoServicoGrv.QuantidadeDesconto.HasValue &&
                            FaturamentoServicoGrv.QuantidadeDesconto.Value >= 0
                                ? FaturamentoServicoGrv.QuantidadeDesconto.Value
                                : (FaturamentoServicoGrv.Valor.HasValue
                                    ? Math.Round(FaturamentoServicoGrv.Valor.Value, 2)
                                    : 1);
                    }

                    if (FaturamentoQuantidadeAlterada != null)
                    {
                        int quantidadeCalculada = Convert.ToInt32(FaturamentoComposicao.QuantidadeComposicao ?? 0);

                        FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                            FaturamentoQuantidadeAlterada, quantidadeCalculada);

                        FaturamentoComposicao.QuantidadeComposicao = quantidadeCalculada + Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                    }

                    FaturamentoComposicao.ValorComposicao = Math.Round(
                        FaturamentoServicoGrv.PrecoPadrao *
                        Math.Round(FaturamentoComposicao.QuantidadeComposicao.Value, 2), 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Valor)
                {
                    if (FaturamentoServicoGrv.FlagPermiteAlteracaoValor == "N" &&
                        (FaturamentoServicoGrv.PrecoPadrao > 0) && (FaturamentoServicoGrv.Valor == 0))
                    {
                        FaturamentoServicoGrv.Valor = 1;
                    }

                    if (FaturamentoServicoGrv.FlagRebocada == "S")
                    {
                        FaturamentoComposicao.QuantidadeComposicao = 1;

                        FaturamentoComposicao.ValorComposicao = Math.Round(FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                    else
                    {
                        FaturamentoComposicao.QuantidadeComposicao = Math.Round(FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorComposicao =
                            Math.Round(FaturamentoServicoGrv.PrecoPadrao * FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Tempo)
                {
                    if ((Horas = (int)(ParametrosCalculoFaturamento.DataHoraPorDeposito -
                                       ParametrosCalculoFaturamento.DataHoraInicialParaCalculo).TotalHours) == 0)
                    {
                        Horas++;
                    }

                    FaturamentoComposicao.ValorComposicao = Math.Round(FaturamentoServicoGrv.PrecoPadrao * Horas, 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }

                if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                    ParametrosCalculoFaturamento.FaturamentoDescontos?.Count > 0)
                {
                    FaturamentoComposicao = AplicarDesconto(FaturamentoComposicao,
                        ParametrosCalculoFaturamento.FaturamentoDescontos);
                }

                FaturamentoComposicao.TipoLancamento = TipoLancamentoFaturamentoEnum.Crédito;

                ValorFaturado += FaturamentoComposicao.ValorFaturado;

                FaturamentoComposicoes.Add(FaturamentoComposicao);
            }

            if (FaturamentoComposicoes.Count == 0)
            {
                string tipoVeiculo =
                    await ObterDescricaoTipoVeiculoAsync(ParametrosCalculoFaturamento.TipoVeiculoId, ct);
                string detalheServicos = servicosDesconsiderados.Count > 0
                    ? $" Detalhes dos serviços avaliados e desconsiderados: {string.Join("; ", servicosDesconsiderados)}."
                    : "";
                throw new Exception(
                    $"Não foi possível compor nenhum serviço de faturamento para o tipo de veículo: {tipoVeiculo}.{detalheServicos}");
            }

            #endregion Composição do Faturamento

            #region Tributação

            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv && ValorFaturado > 0)
            {
                List<CalculoTributacaoModel> Tributacoes = await CalcularTributacaoAsync(_context,
                    ParametrosCalculoFaturamento,
                    ValorFaturado,
                    Atendimento.NotaFiscalDocumento,
                    Atendimento.NotaFiscalMunicipio,
                    Atendimento.NotaFiscalUF,
                    ct);

                if (Tributacoes != null)
                {
                    foreach (CalculoTributacaoModel Tributacao in Tributacoes)
                    {
                        FaturamentoComposicoes.Add(Tributacao);

                        ValorFaturado += Tributacao.ValorFaturado;
                    }
                }
            }

            #endregion Tributação

            #region Cadastro do Faturamento

            FaturamentoModel Faturamento = new();

            var FaturamentoRegra = await _context.FaturamentoRegra
                                            .Include(x => x.FaturamentoRegraTipo)
                                            .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId
                                                        && x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId
                                                        && x.FaturamentoRegraTipo.Codigo == FaturamentoRegraTipoEnum.QuantidadeDiasSomarDataVencimentoBoleto)
                                            .AsNoTracking()
                                            .AnyAsync(ct);

            if (!ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                Faturamento = new()
                {
                    AtendimentoId = Atendimento != null ? Atendimento.AtendimentoId : 0,

                    UsuarioCadastroId = ParametrosCalculoFaturamento.UsuarioCadastroId,

                    TipoMeioCobrancaId = ParametrosCalculoFaturamento.TipoMeioCobrancaId,

                    HoraDiaria = CalculoDiarias.HoraDiaria,

                    MaximoDiariasParaCobranca = CalculoDiarias.MaximoDiariasParaCobranca,

                    MaximoDiasVencimento = CalculoDiarias.MaximoDiasVencimento,

                    FlagUsarHoraDiaria = CalculoDiarias.FlagUsarHoraDiaria ? "S" : "N",

                    FlagClienteRealizaFaturamentoArrecadacao =
                        CalculoDiarias.FlagClienteRealizaFaturamentoArrecadacao ? "S" : "N",

                    FlagCobrarDiariasDiasCorridos = CalculoDiarias.FlagCobrarDiariasDiasCorridos ? "S" : "N",

                    DataCalculo = CalculoDiarias.DataHoraInicialParaCalculo,

                    DataVencimento = CalcularDataVencimento(ParametrosCalculoFaturamento, CalculoDiarias,
                        ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento
                            ? ParametrosCalculoFaturamento.DataHoraPorDeposito
                            : ParametrosCalculoFaturamento.DataHoraFinalParaCalculo, FaturamentoRegra),

                    DataCadastro = ParametrosCalculoFaturamento.DataHoraPorDeposito,

                    ValorFaturado = ValorFaturado,

                    ListagemFaturamentoComposicao = FaturamentoComposicoes
                };
            }
            else
            {
                Faturamento = new()
                {
                    HoraDiaria = CalculoDiarias.HoraDiaria,

                    MaximoDiariasParaCobranca = CalculoDiarias.MaximoDiariasParaCobranca,

                    MaximoDiasVencimento = CalculoDiarias.MaximoDiasVencimento,

                    FlagUsarHoraDiaria = CalculoDiarias.FlagUsarHoraDiaria ? "S" : "N",

                    FlagClienteRealizaFaturamentoArrecadacao =
                        CalculoDiarias.FlagClienteRealizaFaturamentoArrecadacao ? "S" : "N",

                    FlagCobrarDiariasDiasCorridos = CalculoDiarias.FlagCobrarDiariasDiasCorridos ? "S" : "N",

                    DataCalculo = CalculoDiarias.DataHoraInicialParaCalculo,

                    DataVencimento = CalcularDataVencimento(ParametrosCalculoFaturamento, CalculoDiarias,
                        ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento
                            ? ParametrosCalculoFaturamento.DataHoraPorDeposito
                            : ParametrosCalculoFaturamento.DataHoraFinalParaCalculo),

                    DataCadastro = ParametrosCalculoFaturamento.DataHoraPorDeposito,

                    ValorFaturado = ValorFaturado,

                    ListagemFaturamentoComposicao = FaturamentoComposicoes
                };
            }

            if (ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento)
            {
                Faturamento.DataRetroativa = ParametrosCalculoFaturamento.DataHoraFinalParaCalculo.Date;

                Faturamento.FlagPermissaoDataRetroativaFaturamento = "S";
            }

            if (UltimoFaturamento != null)
            {
                Faturamento.Sequencia += UltimoFaturamento.Sequencia;
            }

            if (!ParametrosCalculoFaturamento.FaturarSemGrv && !ParametrosCalculoFaturamento.IsSimulacao)
            {
                Faturamento.NumeroIdentificacao =
                    CreateNumeroIdentificacao(ParametrosCalculoFaturamento, Faturamento.Sequencia);

                await _context.Faturamento.AddAsync(Faturamento, ct);
            }

            return (Faturamento, CalculoDiarias);

            #endregion Cadastro do Faturamento
        }

        public FaturamentoModel Faturar(CalculoFaturamentoParametroModel ParametrosCalculoFaturamento,
            out CalculoDiariasModel CalculoDiarias)
        {
            if (ParametrosCalculoFaturamento.DataHoraFinalParaCalculo == DateTime.MinValue)
            {
                ParametrosCalculoFaturamento.DataHoraFinalParaCalculo =
                    ParametrosCalculoFaturamento.DataHoraPorDeposito;
            }

            #region Selecionar o Atendimento

            AtendimentoModel Atendimento = new();

            if (!ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                Atendimento = _context.Atendimento
                    .AsNoTracking()
                    .FirstOrDefault(x => x.GrvId == ParametrosCalculoFaturamento.GrvId);
            }

            #endregion Selecionar o Atendimento

            #region Verificação de Faturamentos anteriores

            // Faturamento.Status:
            // N = Novo Faturamento/Não Pago;
            // A = Faturamento Adicional e Não Pago (Pra quando a Fatura foi paga em atraso);
            // C = Cancelado, pra quando foi gerada uma Fatura para uma Fatura Vencida e que não foi paga;
            // P = Fatura Paga.

            // Se existir ao menos 1 Fatura paga, não deve dar Desconto
            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                if (_context.Faturamento
                    .Where(x => x.AtendimentoId == Atendimento.AtendimentoId
                                && x.Status == "P")
                    .AsNoTracking()
                    .Any())
                {
                    // Faturamentos adicionais não podem receber descontos
                    ParametrosCalculoFaturamento.FaturamentoAdicional = true;
                }
            }

            // Consulta da última Fatura para cancelar
            FaturamentoModel UltimoFaturamento = null;

            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                UltimoFaturamento = _context.Faturamento
                    .OrderByDescending(x => x.FaturamentoId)
                    .FirstOrDefault(x => x.AtendimentoId == Atendimento.AtendimentoId);

                if (UltimoFaturamento != null)
                {
                    #region Cancelar o Faturamento atual

                    string statusAnterior = UltimoFaturamento.Status;

                    if (UltimoFaturamento.Status != "P")
                    {
                        UltimoFaturamento.UsuarioAlteracaoId = Atendimento.UsuarioCadastroId;

                        UltimoFaturamento.Status = "C";

                        UltimoFaturamento.DataAlteracao = ParametrosCalculoFaturamento.DataHoraPorDeposito;

                        if (!ParametrosCalculoFaturamento.IsSimulacao)
                        {
                            _context.Faturamento.Update(UltimoFaturamento);
                        }
                    }

                    if (ParametrosCalculoFaturamento.TipoMeioCobrancaId == 0)
                    {
                        ParametrosCalculoFaturamento.TipoMeioCobrancaId = UltimoFaturamento.TipoMeioCobrancaId;
                    }

                    #endregion Cancelar o Faturamento atual

                    // Se a Fatura for Nova, então está sendo cancelada e gerada uma nova, incluindo a aplicação dos Descontos caso houver.
                    if (statusAnterior == "A" || ParametrosCalculoFaturamento.FaturamentoAdicional)
                    {
                        ParametrosCalculoFaturamento.FlagFaturamentoCompleto = false;
                    }
                }
            }

            #endregion Verificação de Faturamentos anteriores


            #region Selecionar os Serviços cadastrados no GRV

            List<ViewFaturamentoServicoGrvModel> FaturamentoServicosGrvs = new();

            if (!ParametrosCalculoFaturamento.FaturarSemGrv &&
                (!ParametrosCalculoFaturamento.IsLeilaoStatus || UltimoFaturamento != null))
            {
                FaturamentoServicosGrvs = _context.ViewFaturamentoServicoGrv
                    .Where(x => x.GrvId == ParametrosCalculoFaturamento.GrvId &&
                                x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId &&
                                x.FlagTributacao == "N" &&
                                (x.FlagRealizarCobranca == null || x.FlagRealizarCobranca == "S") &&
                                (x.FlagCobrarGGV == "N" || (x.FlagCobrarGGV == "S" && x.Valor > 0)))
                    .AsNoTracking()
                    .ToList();

                if (FaturamentoServicosGrvs?.Count == 0)
                {
                    string tipoVeiculo = ObterDescricaoTipoVeiculo(ParametrosCalculoFaturamento.TipoVeiculoId);
                    throw new Exception(
                        $"Não foi encontrado Serviço associado a este Processo  para o tipo de veículo: {tipoVeiculo} e Produto: '{ParametrosCalculoFaturamento.FaturamentoProdutoId}' (verifique se os serviços do processo estão ativos para cobrança e possuem valor).");
                }
            }

            #endregion Selecionar os Serviços cadastrados no GRV

            #region Selecionar todos os Serviços associados ao CLIDEP, incluindo os com a Vigência finalizada

            List<ViewFaturamentoServicoAssociadoVeiculoModel> FaturamentoServicosAssociadosVeiculos = _context
                .ViewFaturamentoServicoAssociadoVeiculo
                .Where(x => x.ClienteId == ParametrosCalculoFaturamento.ClienteDeposito.ClienteId &&
                            x.DepositoId == ParametrosCalculoFaturamento.ClienteDeposito.DepositoId &&
                            x.TipoVeiculoId == ParametrosCalculoFaturamento.TipoVeiculoId &&
                            x.FaturamentoProdutoId == ParametrosCalculoFaturamento.FaturamentoProdutoId &&
                            x.DataVigenciaFinal == null)
                .AsNoTracking()
                .ToList();

            if (FaturamentoServicosAssociadosVeiculos?.Count == 0)
            {
                string tipoVeiculo = ObterDescricaoTipoVeiculo(ParametrosCalculoFaturamento.TipoVeiculoId);
                throw new Exception(
                    $"Não foi encontrado Serviço ativo com vigência associado aos parâmetros: Cliente , Depósito , Tipo de Veículo ({tipoVeiculo}) e Produto '{ParametrosCalculoFaturamento.FaturamentoProdutoId}'.");
            }

            if (ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                FaturamentoServicosGrvs = _mapper
                    .Map<List<ViewFaturamentoServicoGrvModel>>(FaturamentoServicosAssociadosVeiculos
                        .Where(x => x.DataVigenciaFinal == null)
                        .ToList());
            }

            if (FaturamentoServicosGrvs?.Count == 0)
            {
                string tipoVeiculo = ObterDescricaoTipoVeiculo(ParametrosCalculoFaturamento.TipoVeiculoId);
                throw new Exception(
                    $"Não foi encontrado Serviço registrado para faturamento do tipo de veículo: {tipoVeiculo} (Produto: '{ParametrosCalculoFaturamento.FaturamentoProdutoId}').");
            }

            #endregion Selecionar todos os Serviços associados ao CLIDEP, incluindo os com a Vigência finalizada


            #region Cálculo das Diárias

            CalculoDiarias = new CalculoDiariasService(_context)
                .Calcular(ParametrosCalculoFaturamento);

            ParametrosCalculoFaturamento.DataHoraInicialParaCalculo = CalculoDiarias.DataHoraInicialParaCalculo;

            #endregion Cálculo das Diárias

            #region Composição do Faturamento

            CalculoFaturamentoQuantidadeAlteradaModel FaturamentoQuantidadeAlterada = new();

            List<FaturamentoComposicaoModel> FaturamentoComposicoes = new();

            FaturamentoComposicaoModel FaturamentoComposicao = new();

            ViewFaturamentoServicoAssociadoVeiculoModel FaturamentoServicoAssociadoVeiculo = new();

            List<ViewFaturamentoServicoAssociadoVeiculoModel>
                FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas = new();

            List<string> servicosDesconsiderados = new();

            decimal ValorFaturado = 0;
            int DiariasCalculadas = 0;
            int Horas = 0;

            foreach (ViewFaturamentoServicoGrvModel FaturamentoServicoGrv in FaturamentoServicosGrvs)
            {
                if (!CheckServicoDeveSerCalculado(FaturamentoServicoGrv, UltimoFaturamento,
                        ParametrosCalculoFaturamento, out string motivoNaoCalculo))
                {
                    string nomeServico = ObterNomeServicoGrv(FaturamentoServicoGrv);
                    servicosDesconsiderados.Add(
                        $"'{nomeServico}' (Tipo ID {FaturamentoServicoGrv.FaturamentoServicoTipoId}): {motivoNaoCalculo}");
                    continue;
                }

                FaturamentoComposicao = new()
                {
                    FaturamentoServicoTipoVeiculoId = FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId,

                    TipoComposicao = FaturamentoServicoGrv.TipoCobranca,

                    ValorTipoComposicao = FaturamentoServicoGrv.PrecoPadrao,
                };

                // DIÁRIAS
                if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Diárias)
                {
                    // Forma de Cobrança:
                    // AM: Ambos;
                    // VA: Vigência Atual (Valor Padrão);
                    // VI: Vigência Inicial.

                    // Quantidade Alterada só se aplica às Diárias
                    FaturamentoQuantidadeAlterada = null;

                    if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                        ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas?.Count > 0)
                    {
                        FaturamentoQuantidadeAlterada = ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas
                            .Find(w => w.FaturamentoServicoTipoVeiculoId ==
                                       FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId);
                    }

                    if (new[] { "AM", "VI" }.Contains(FaturamentoServicoGrv.FormaCobranca))
                    {
                        DiariasCalculadas = CalculoDiarias.Diarias;

                        if (FaturamentoServicoGrv.FormaCobranca == "AM")
                        {
                            // Primeiro filtro, cobrar por todas as vigências encontradas
                            FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas =
                                FaturamentoServicosAssociadosVeiculos
                                    .Where(x => (x.FaturamentoServicoTipoId ==
                                                 FaturamentoServicoGrv.FaturamentoServicoTipoId &&
                                                 (ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date >=
                                                  x.DataVigenciaInicial &&
                                                  ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date <=
                                                  x.DataVigenciaFinal)) ||
                                                ParametrosCalculoFaturamento.DataHoraInicialParaCalculo <=
                                                x.DataVigenciaFinal || x.DataVigenciaFinal == null)
                                    .ToList();

                            foreach (ViewFaturamentoServicoAssociadoVeiculoModel FaturamentoServicoAssociadoVeiculoAmbos
                                     in FaturamentoServicosAssociadosVeiculosTodasVigenciasEncontradas)
                            {
                                // Retorna a quantidade de Dias entre as datas
                                CalculoDiarias.Diarias = GetQuantidadeDiasServicoDiarias(
                                    FaturamentoServicoAssociadoVeiculoAmbos,
                                    ParametrosCalculoFaturamento.DataHoraInicialParaCalculo,
                                    ParametrosCalculoFaturamento.DataHoraPorDeposito);

                                if (CalculoDiarias.Diarias >= DiariasCalculadas)
                                {
                                    CalculoDiarias.Diarias = DiariasCalculadas;

                                    DiariasCalculadas = 0;
                                }
                                else
                                {
                                    DiariasCalculadas -= CalculoDiarias.Diarias;
                                }

                                FaturamentoComposicao.FaturamentoServicoTipoVeiculoId =
                                    FaturamentoServicoAssociadoVeiculoAmbos.FaturamentoServicoTipoVeiculoId;

                                FaturamentoComposicao.TipoComposicao =
                                    FaturamentoServicoAssociadoVeiculoAmbos.TipoCobranca;

                                FaturamentoComposicao.ValorTipoComposicao =
                                    FaturamentoServicoAssociadoVeiculoAmbos.PrecoPadrao;

                                // Aplicar Quantidade Alterada
                                if (FaturamentoQuantidadeAlterada != null)
                                {
                                    int quantidadeCalculada = CalculoDiarias.Diarias;
                                    FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                        FaturamentoQuantidadeAlterada, quantidadeCalculada);
                                    CalculoDiarias.Diarias = quantidadeCalculada + Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                                    if (CalculoDiarias.Diarias < 0)
                                    {
                                        throw new ArgumentException(
                                            $"A quantidade final não pode ser negativa. Quantidade calculada: {quantidadeCalculada}, Ajuste: {FaturamentoComposicao.QuantidadeAlterada}");
                                    }
                                }

                                FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                                FaturamentoComposicao.ValorComposicao = Math.Round(
                                    FaturamentoServicoAssociadoVeiculoAmbos.PrecoPadrao * CalculoDiarias.Diarias, 2);

                                FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;

                                // Aplicar os Descontos
                                if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                                    ParametrosCalculoFaturamento.FaturamentoDescontos?.Count > 0)
                                {
                                    FaturamentoComposicao = AplicarDesconto(FaturamentoComposicao,
                                        ParametrosCalculoFaturamento.FaturamentoDescontos);
                                }

                                FaturamentoComposicao.TipoLancamento = TipoLancamentoFaturamentoEnum.Crédito;

                                ValorFaturado += FaturamentoComposicao.ValorFaturado;

                                FaturamentoComposicoes.Add(FaturamentoComposicao);

                                if (DiariasCalculadas == 0)
                                {
                                    break;
                                }
                            }

                            continue;
                        }
                        else if (FaturamentoServicoGrv.FormaCobranca == "VI")
                        {
                            // Segundo filtro, cobrar pela Vigência Inicial
                            FaturamentoServicoAssociadoVeiculo = FaturamentoServicosAssociadosVeiculos
                                .OrderBy(x => x.DataVigenciaInicial)
                                .FirstOrDefault(x =>
                                    x.FaturamentoServicoTipoId == FaturamentoServicoGrv.FaturamentoServicoTipoId
                                    && (x.DataVigenciaFinal >=
                                        ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date ||
                                        x.DataVigenciaFinal == null));

                            // Aplicar Quantidade Alterada
                            if (FaturamentoQuantidadeAlterada != null)
                            {
                                int quantidadeCalculada = CalculoDiarias.Diarias;

                                FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                    FaturamentoQuantidadeAlterada, quantidadeCalculada);

                                CalculoDiarias.Diarias += Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                            }

                            FaturamentoComposicao.TipoComposicao = FaturamentoServicoAssociadoVeiculo.TipoCobranca;

                            FaturamentoComposicao.FaturamentoServicoTipoVeiculoId = FaturamentoServicoAssociadoVeiculo
                                .FaturamentoServicoTipoVeiculoId;

                            FaturamentoComposicao.ValorTipoComposicao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;

                            FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                            FaturamentoComposicao.ValorComposicao =
                                Math.Round(FaturamentoComposicao.ValorTipoComposicao * CalculoDiarias.Diarias, 2);

                            FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                        }
                    }
                    else
                    {
                        // Aplicar Quantidade Alterada
                        if (FaturamentoQuantidadeAlterada != null)
                        {
                            int quantidadeCalculada = CalculoDiarias.Diarias;

                            FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                                FaturamentoQuantidadeAlterada, quantidadeCalculada);

                            CalculoDiarias.Diarias += Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                        }

                        FaturamentoComposicao.QuantidadeComposicao = CalculoDiarias.Diarias;

                        FaturamentoComposicao.ValorComposicao =
                            Math.Round(FaturamentoServicoGrv.PrecoPadrao * CalculoDiarias.Diarias, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Horas)
                {
                    if (string.IsNullOrWhiteSpace(FaturamentoServicoGrv.TempoTrabalhado))
                    {
                        continue;
                    }

                    FaturamentoComposicao.QuantidadeComposicao = Math.Round(
                        Convert.ToDecimal(TimeSpan.Parse(FaturamentoServicoGrv.TempoTrabalhado).TotalHours), 2);

                    decimal precoUnitario =
                        (FaturamentoServicoGrv.Valor.HasValue && FaturamentoServicoGrv.Valor.Value > 0)
                            ? FaturamentoServicoGrv.Valor.Value
                            : FaturamentoServicoGrv.PrecoPadrao;

                    FaturamentoComposicao.ValorTipoComposicao = precoUnitario;

                    FaturamentoComposicao.ValorComposicao = Math.Round(
                        precoUnitario * FaturamentoComposicao.QuantidadeComposicao.Value, 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Quantidade)
                {
                    FaturamentoQuantidadeAlterada = null;

                    if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                        ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas?.Count > 0)
                    {
                        FaturamentoQuantidadeAlterada = ParametrosCalculoFaturamento.FaturamentoQuantidadesAlteradas
                            .Find(w => w.FaturamentoServicoTipoVeiculoId ==
                                       FaturamentoServicoGrv.FaturamentoServicoTipoVeiculoId);
                    }

                    if (FaturamentoServicoGrv.FlagRebocada == "S")
                    {
                        FaturamentoComposicao.QuantidadeComposicao = 1;

                        if (FaturamentoServicoGrv.FormaCobranca == "VI") // VI: Vigência Inicial
                        {
                            FaturamentoServicoAssociadoVeiculo = FaturamentoServicosAssociadosVeiculos
                                .OrderBy(x => x.DataVigenciaInicial)
                                .FirstOrDefault(x =>
                                    x.FaturamentoServicoTipoId == FaturamentoServicoGrv.FaturamentoServicoTipoId
                                    && (x.DataVigenciaFinal >=
                                        ParametrosCalculoFaturamento.DataHoraInicialParaCalculo.Date ||
                                        x.DataVigenciaFinal == null));

                            FaturamentoServicoGrv.PrecoPadrao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;

                            FaturamentoComposicao.FaturamentoServicoTipoVeiculoId = FaturamentoServicoAssociadoVeiculo
                                .FaturamentoServicoTipoVeiculoId;

                            FaturamentoComposicao.ValorTipoComposicao = FaturamentoServicoAssociadoVeiculo.PrecoPadrao;
                        }
                    }
                    else
                    {
                        FaturamentoComposicao.QuantidadeComposicao =
                            FaturamentoServicoGrv.QuantidadeDesconto.HasValue &&
                            FaturamentoServicoGrv.QuantidadeDesconto.Value >= 0
                                ? FaturamentoServicoGrv.QuantidadeDesconto.Value
                                : (FaturamentoServicoGrv.Valor.HasValue
                                    ? Math.Round(FaturamentoServicoGrv.Valor.Value, 2)
                                    : 1);
                    }

                    if (FaturamentoQuantidadeAlterada != null)
                    {
                        int quantidadeCalculada = Convert.ToInt32(FaturamentoComposicao.QuantidadeComposicao ?? 0);

                        FaturamentoComposicao = AplicarQuantidadeAlterada(FaturamentoComposicao,
                            FaturamentoQuantidadeAlterada, quantidadeCalculada);

                        FaturamentoComposicao.QuantidadeComposicao = quantidadeCalculada + Convert.ToInt32(FaturamentoComposicao.QuantidadeAlterada);
                    }

                    FaturamentoComposicao.ValorComposicao = Math.Round(
                        FaturamentoServicoGrv.PrecoPadrao *
                        Math.Round(FaturamentoComposicao.QuantidadeComposicao.Value, 2), 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Valor)
                {
                    if (FaturamentoServicoGrv.FlagPermiteAlteracaoValor == "N" &&
                        (FaturamentoServicoGrv.PrecoPadrao > 0) && (FaturamentoServicoGrv.Valor == 0))
                    {
                        FaturamentoServicoGrv.Valor = 1;
                    }

                    if (FaturamentoServicoGrv.FlagRebocada == "S")
                    {
                        FaturamentoComposicao.QuantidadeComposicao = 1;

                        FaturamentoComposicao.ValorComposicao = Math.Round(FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                    else
                    {
                        FaturamentoComposicao.QuantidadeComposicao = Math.Round(FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorComposicao =
                            Math.Round(FaturamentoServicoGrv.PrecoPadrao * FaturamentoServicoGrv.Valor.Value, 2);

                        FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                    }
                }
                else if (FaturamentoServicoGrv.TipoCobranca == TipoCobrancaFaturamentoEnum.Tempo)
                {
                    if ((Horas = (int)(ParametrosCalculoFaturamento.DataHoraPorDeposito -
                                       ParametrosCalculoFaturamento.DataHoraInicialParaCalculo).TotalHours) == 0)
                    {
                        Horas++;
                    }

                    FaturamentoComposicao.ValorComposicao = Math.Round(FaturamentoServicoGrv.PrecoPadrao * Horas, 2);

                    FaturamentoComposicao.ValorFaturado = FaturamentoComposicao.ValorComposicao;
                }

                // Aplicar os Descontos
                if (ParametrosCalculoFaturamento.FlagFaturamentoCompleto &&
                    ParametrosCalculoFaturamento.FaturamentoDescontos?.Count > 0)
                {
                    FaturamentoComposicao = AplicarDesconto(FaturamentoComposicao,
                        ParametrosCalculoFaturamento.FaturamentoDescontos);
                }

                FaturamentoComposicao.TipoLancamento = TipoLancamentoFaturamentoEnum.Crédito;

                ValorFaturado += FaturamentoComposicao.ValorFaturado;

                FaturamentoComposicoes.Add(FaturamentoComposicao);
            }

            if (FaturamentoComposicoes.Count == 0)
            {
                string tipoVeiculo = ObterDescricaoTipoVeiculo(ParametrosCalculoFaturamento.TipoVeiculoId);
                string detalheServicos = servicosDesconsiderados.Count > 0
                    ? $" Detalhes dos serviços avaliados e desconsiderados: {string.Join("; ", servicosDesconsiderados)}."
                    : "";
                throw new Exception(
                    $"Não foi possível compor nenhum serviço de faturamento para o tipo de veículo: {tipoVeiculo}.{detalheServicos}");
            }

            #endregion Composição do Faturamento

            #region Tributação

            if (Atendimento != null && !ParametrosCalculoFaturamento.FaturarSemGrv && ValorFaturado > 0)
            {
                List<CalculoTributacaoModel> Tributacoes = CalcularTributacao(_context,
                    ParametrosCalculoFaturamento,
                    ValorFaturado,
                    Atendimento.NotaFiscalDocumento,
                    Atendimento.NotaFiscalMunicipio,
                    Atendimento.NotaFiscalUF);

                if (Tributacoes != null)
                {
                    foreach (CalculoTributacaoModel Tributacao in Tributacoes)
                    {
                        FaturamentoComposicoes.Add(Tributacao);

                        ValorFaturado += Tributacao.ValorFaturado;
                    }
                }
            }

            #endregion Tributação

            #region Cadastro do Faturamento

            FaturamentoModel Faturamento = new();

            if (!ParametrosCalculoFaturamento.FaturarSemGrv)
            {
                Faturamento = new()
                {
                    AtendimentoId = Atendimento != null ? Atendimento.AtendimentoId : 0,

                    UsuarioCadastroId = ParametrosCalculoFaturamento.UsuarioCadastroId,

                    TipoMeioCobrancaId = ParametrosCalculoFaturamento.TipoMeioCobrancaId,

                    HoraDiaria = CalculoDiarias.HoraDiaria,

                    MaximoDiariasParaCobranca = CalculoDiarias.MaximoDiariasParaCobranca,

                    MaximoDiasVencimento = CalculoDiarias.MaximoDiasVencimento,

                    FlagUsarHoraDiaria = CalculoDiarias.FlagUsarHoraDiaria ? "S" : "N",

                    FlagClienteRealizaFaturamentoArrecadacao =
                        CalculoDiarias.FlagClienteRealizaFaturamentoArrecadacao ? "S" : "N",

                    FlagCobrarDiariasDiasCorridos = CalculoDiarias.FlagCobrarDiariasDiasCorridos ? "S" : "N",

                    DataCalculo = CalculoDiarias.DataHoraInicialParaCalculo,

                    DataVencimento = CalcularDataVencimento(ParametrosCalculoFaturamento, CalculoDiarias,
                        ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento
                            ? ParametrosCalculoFaturamento.DataHoraPorDeposito
                            : ParametrosCalculoFaturamento.DataHoraFinalParaCalculo),

                    DataCadastro = ParametrosCalculoFaturamento.DataHoraPorDeposito,

                    ValorFaturado = ValorFaturado,

                    ListagemFaturamentoComposicao = FaturamentoComposicoes
                };
            }
            else
            {
                Faturamento = new()
                {
                    HoraDiaria = CalculoDiarias.HoraDiaria,

                    MaximoDiariasParaCobranca = CalculoDiarias.MaximoDiariasParaCobranca,

                    MaximoDiasVencimento = CalculoDiarias.MaximoDiasVencimento,

                    FlagUsarHoraDiaria = CalculoDiarias.FlagUsarHoraDiaria ? "S" : "N",

                    FlagClienteRealizaFaturamentoArrecadacao =
                        CalculoDiarias.FlagClienteRealizaFaturamentoArrecadacao ? "S" : "N",

                    FlagCobrarDiariasDiasCorridos = CalculoDiarias.FlagCobrarDiariasDiasCorridos ? "S" : "N",

                    DataCalculo = CalculoDiarias.DataHoraInicialParaCalculo,

                    DataVencimento = CalcularDataVencimento(ParametrosCalculoFaturamento, CalculoDiarias,
                        ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento
                            ? ParametrosCalculoFaturamento.DataHoraPorDeposito
                            : ParametrosCalculoFaturamento.DataHoraFinalParaCalculo),

                    DataCadastro = ParametrosCalculoFaturamento.DataHoraPorDeposito,

                    ValorFaturado = ValorFaturado,

                    ListagemFaturamentoComposicao = FaturamentoComposicoes
                };
            }

            if (ParametrosCalculoFaturamento.FlagPermissaoDataRetroativaFaturamento)
            {
                Faturamento.DataRetroativa = ParametrosCalculoFaturamento.DataHoraFinalParaCalculo.Date;

                Faturamento.FlagPermissaoDataRetroativaFaturamento = "S";
            }

            if (UltimoFaturamento != null)
            {
                Faturamento.Sequencia += UltimoFaturamento.Sequencia;
            }

            if (!ParametrosCalculoFaturamento.FaturarSemGrv && !ParametrosCalculoFaturamento.IsSimulacao)
            {
                Faturamento.NumeroIdentificacao =
                    CreateNumeroIdentificacao(ParametrosCalculoFaturamento, Faturamento.Sequencia);

                // _context.SetUserContextInfo(Faturamento.UsuarioCadastroId);

                _context.Faturamento.Add(Faturamento);
            }

            return Faturamento;

            #endregion Cadastro do Faturamento
        }

        private static int GetQuantidadeDiasServicoDiarias(
            ViewFaturamentoServicoAssociadoVeiculoModel FaturamentoServicoAssociadoVeiculo, DateTime DataHoraGuarda,
            DateTime DataHoraAtualPorDeposito)
        {
            DateTime DataInicial = DataHoraGuarda;

            DateTime DataFinal = DataHoraAtualPorDeposito;

            if (FaturamentoServicoAssociadoVeiculo.DataVigenciaInicial > DataHoraGuarda)
            {
                DataInicial = FaturamentoServicoAssociadoVeiculo.DataVigenciaInicial;
            }

            // Se data final da vigência for menor que a data atual
            if ((FaturamentoServicoAssociadoVeiculo.DataVigenciaFinal > DateTime.MinValue) &&
                (FaturamentoServicoAssociadoVeiculo.DataVigenciaFinal.Value.Date < DataHoraAtualPorDeposito.Date))
            {
                DataFinal = new DateTime(FaturamentoServicoAssociadoVeiculo.DataVigenciaFinal.Value.Year,
                    FaturamentoServicoAssociadoVeiculo.DataVigenciaFinal.Value.Month,
                    FaturamentoServicoAssociadoVeiculo.DataVigenciaFinal.Value.Day, 23, 59, 59);
            }

            return 1 + DateTimeHelper.GetDaysBetweenTwoDates(DataInicial, DataFinal);
        }

        public async Task<int> GetUltimoFaturamentoIdAsync(int GrvId)
        {
            GrvModel Grv = await _context.Grv
                .Include(x => x.Atendimento)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId);

            if (Grv?.Atendimento == null)
            {
                return 0;
            }

            int? FaturamentoId = await _context.Faturamento
                .Where(x => x.AtendimentoId == Grv.Atendimento.AtendimentoId && x.Status != "C")
                .AsNoTracking()
                .OrderByDescending(x => x.FaturamentoId)
                .Select(x => x.FaturamentoId)
                .FirstOrDefaultAsync();

            if (FaturamentoId == null)
            {
                return 0;
            }

            return FaturamentoId.Value;
        }

        public async Task<FaturamentoProdutoDTO> GetProdutoAsync(string FaturamentoProdutoId)
        {
            FaturamentoProdutoModel result = await _context.FaturamentoProduto
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaturamentoProdutoId == FaturamentoProdutoId);

            if (result != null)
            {
                return _mapper
                    .Map<FaturamentoProdutoDTO>(result);
            }
            else
            {
                return null;
            }
        }

        public async Task<FaturamentoProdutoListDTO> ListProdutosAsync()
        {
            FaturamentoProdutoListDTO ResultView = new();

            List<FaturamentoProdutoModel> result = await _context.FaturamentoProduto
                .AsNoTracking()
                .ToListAsync();

            ResultView.Listagem = _mapper
                .Map<List<FaturamentoProdutoDTO>>(result
                    .OrderBy(x => x.Descricao)
                    .ToList());

            ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);

            return ResultView;
        }

        public async Task<FaturamentoListDTO> ListByAtendimentoIdAsync(int AtendimentoId, int UsuarioId,
            bool SelecionarFaturasCanceladas)
        {
            List<string> erros = new();

            if (AtendimentoId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorAtendimentoInvalido);
            }

            FaturamentoListDTO ResultView = new();

            if (erros.Count > 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(erros);

                return ResultView;
            }

            AtendimentoModel Atendimento = await _context.Atendimento
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.AtendimentoId == AtendimentoId);

            if (Atendimento == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("Este Processo não possui Atendimento");

                return ResultView;
            }

            return await ListByGrvIdAsync(Atendimento.GrvId, UsuarioId, SelecionarFaturasCanceladas);
        }

        public async Task<FaturamentoListDTO> ListByGrvIdAsync(int GrvId, int UsuarioId,
            bool SelecionarFaturasCanceladas)
        {
            FaturamentoListDTO ResultView = new()
            {
                Mensagem = new GrvService(_context)
                    .ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .Include(x => x.Atendimento)
                .ThenInclude(x => x.ListagemFaturamento)
                .ThenInclude(x => x.ListagemFaturamentoComposicao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId);

            if (Grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);

                return ResultView;
            }
            else if (Grv.Atendimento == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("Este Processo não possui Atendimento");

                return ResultView;
            }
            else if (Grv.Atendimento.ListagemFaturamento == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("Este Processo não possui Faturamento");

                return ResultView;
            }

            List<TabelaGenericaModel> ListagemTipoCobranca = await new TabelaGenericaService(_context)
                .ListAsync("FAT_TIPO_COBRANCA");

            ResultView.IdentificadorProcesso = Grv.GrvId;

            ResultView.IdentificadorAtendimento = Grv.Atendimento.AtendimentoId;

            if (SelecionarFaturasCanceladas)
            {
                ResultView.ListagemFaturamento = _mapper
                    .Map<List<FaturamentoCadastroDTO>>(Grv.Atendimento.ListagemFaturamento
                        .OrderBy(x => x.DataCadastro));
            }
            else
            {
                ResultView.ListagemFaturamento = _mapper
                    .Map<List<FaturamentoCadastroDTO>>(Grv.Atendimento.ListagemFaturamento
                        .Where(x => x.Status != "C")
                        .OrderBy(x => x.DataCadastro));
            }

            FaturamentoServicoTipoVeiculoModel FaturamentoServicoTipoVeiculo = new();

            foreach (var Faturamento in ResultView.ListagemFaturamento)
            {
                foreach (var Servico in Faturamento.ListagemServico)
                {
                    FaturamentoServicoTipoVeiculo = _context.FaturamentoServicoTipoVeiculo
                        .Include(x => x.FaturamentoServicoAssociado)
                        .AsNoTracking()
                        .FirstOrDefault(x =>
                            x.FaturamentoServicoTipoVeiculoId == Servico.IdentificadorFaturamentoServicoTipoVeiculo);

                    Servico.DescricaoTipoServico = ListagemTipoCobranca
                        .Where(x => x.ValorCadastro == Servico.TipoServico).FirstOrDefault().Descricao;

                    Servico.NomeServico = FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.Descricao;

                    Servico.DataVigenciaInicial =
                        FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.DataVigenciaInicial;

                    Servico.DataVigenciaFinal =
                        FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.DataVigenciaFinal;
                }
            }

            ResultView.Mensagem = MensagemViewHelper.SetFound(Grv.Atendimento.ListagemFaturamento.Count);

            return ResultView;
        }

        public async Task<ServicoAssociadoTipoVeiculoListDTO> ListServicoAssociadoTipoVeiculoAsync(int GrvId,
            int UsuarioId, CancellationToken ct)
        {
            ServicoAssociadoTipoVeiculoListDTO ResultView = new();

            MensagemDTO Mensagem = new GrvService(_context)
                .ValidateInputGrv(GrvId, UsuarioId);

            if (Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                ResultView.Mensagem = Mensagem;

                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId, cancellationToken: ct);

            List<ViewFaturamentoServicoAssociadoVeiculoModel> result = _context
                .ViewFaturamentoServicoAssociadoVeiculo
                .Where(x => x.ClienteId == Grv.ClienteId
                            && x.DepositoId == Grv.DepositoId
                            && x.TipoVeiculoId == Grv.TipoVeiculoId
                            && x.FaturamentoProdutoId == Grv.FaturamentoProdutoId
                            && (!new[] { "DEP", "DRF" }.Contains(Grv.FaturamentoProdutoId) || x.FlagCobrarGGV == "S")
                            && x.DataVigenciaFinal == null)
                .AsNoTracking()
                .ToList();

            if (result?.Count > 0)
            {
                List<string> motivosNaoInclusao = new();

                foreach (ViewFaturamentoServicoAssociadoVeiculoModel item in result)
                {
                    if (item.FlagNaoCobrarSeNaoUsouReboque == "S" && Grv.FlagComboio == "S")
                    {
                        string nomeServico = !string.IsNullOrWhiteSpace(item.ServicoDescricao)
                            ? item.ServicoDescricao.Trim()
                            : $"ID {item.FaturamentoServicoTipoVeiculoId}";
                        motivosNaoInclusao.Add(
                            $"'{nomeServico}' (configurado para não cobrar sem uso de reboque / entrada por comboio)");
                        continue;
                    }
                    else if (item.FlagServicoObrigatorio == "S" || item.FlagServicoObrigatorioGlobal == "S")
                    {
                        string nomeServico = !string.IsNullOrWhiteSpace(item.ServicoDescricao)
                            ? item.ServicoDescricao.Trim()
                            : $"ID {item.FaturamentoServicoTipoVeiculoId}";
                        motivosNaoInclusao.Add($"'{nomeServico}' (serviço obrigatório)");
                        continue;
                    }

                    ResultView.Listagem.Add(new()
                    {
                        IdentificadorServicoAssociadoTipoVeiculo = item.FaturamentoServicoTipoVeiculoId,

                        DescricaoServico = item.ServicoDescricao,

                        TipoCobranca = item.TipoCobranca,

                        DescricaoTipoCobranca = item.TipoCobrancaDescricao,

                        FlagPermiteAlteracaoValor = item.FlagPermiteAlteracaoValor,

                        PrecoPadrao = item.PrecoPadrao,

                        PrecoMinimoObrigatorio = item.PrecoValorMinimo,

                        DataVigenciaInicial = item.DataVigenciaInicial.Date
                    });
                }

                if (ResultView.Listagem.Count > 0)
                {
                    ResultView.Mensagem = MensagemViewHelper
                        .SetFound(ResultView.Listagem.Count);
                }
                else
                {
                    string tipoVeiculo = await ObterDescricaoTipoVeiculoAsync(Grv.TipoVeiculoId, ct);
                    string detalhe = motivosNaoInclusao.Count > 0
                        ? $" Serviços desconsiderados: {string.Join("; ", motivosNaoInclusao)}."
                        : "";
                    ResultView.Mensagem =
                        MensagemViewHelper.SetNotFound(
                            $"Nenhum serviço disponível para inclusão manual para o tipo de veículo: {tipoVeiculo}.{detalhe}");
                }
            }
            else
            {
                string tipoVeiculo = await ObterDescricaoTipoVeiculoAsync(Grv.TipoVeiculoId, ct);
                ResultView.Mensagem =
                    MensagemViewHelper.SetNotFound(
                        $"Nenhum serviço associado ativo encontrado para o tipo de veículo: {tipoVeiculo} .");
            }

            return ResultView;
        }

        public async Task<ServicoAssociadoGrvListDTO> ListServicoAssociadoGrvAsync(int GrvId, int UsuarioId,
            CancellationToken ct)
        {
            ServicoAssociadoGrvListDTO ResultView = new();

            MensagemDTO Mensagem = new GrvService(_context)
                .ValidateInputGrv(GrvId, UsuarioId);

            if (Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                ResultView.Mensagem = Mensagem;

                return ResultView;
            }

            // GrvModel Grv = await _context.Grv
            //     .AsNoTracking()
            //     .FirstOrDefaultAsync(x => x.GrvId == GrvId);

            List<FaturamentoServicoGrvModel> result = await _context.FaturamentoServicoGrv
                .Include(x => x.FaturamentoServicoTipoVeiculo)
                .ThenInclude(x => x.FaturamentoServicoAssociado)
                .ThenInclude(x => x.FaturamentoServicoTipo)
                .Where(x => x.GrvId == GrvId)
                .AsNoTracking()
                .ToListAsync(cancellationToken: ct);

            if (result.Any())
            {
                foreach (var item in result)
                {
                    decimal valor = item.Valor / (item.QuantidadeDesconto ?? 1);

                    ResultView.Listagem.Add(new()
                    {
                        IdentificadorServicoGrv = item.FaturamentoServicoGrvId,
                        identificadorServicoAssociadoTipoVeiculo = item.FaturamentoServicoTipoVeiculoId,
                        NomeServico = item.FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.Descricao,
                        GrvId = item.GrvId,
                        Valor = valor,
                        ValorTotal = valor * (item.QuantidadeDesconto ?? 1),
                        Quantidade = item.QuantidadeDesconto ?? 1,
                        TempoTrabalhado = item.TempoTrabalhado,
                        FlagRealizarCobranca = item.FlagRealizarCobranca,
                        TipoCobranca = item.FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado
                            .FaturamentoServicoTipo.TipoCobranca
                    });
                }
            }
            // if (result?.Count > 0)
            // {
            //     foreach (FaturamentoServicoGrvModel item in result)
            //     {
            //         ResultView.Listagem.Add(new()
            //         {
            //             IdentificadorServicoGrv = item.FaturamentoServicoGrvId,
            //             identificadorServicoAssociadoTipoVeiculo = item.FaturamentoServicoTipoVeiculoId,
            //             GrvId = item.GrvId,
            //             Valor = item.Valor / (item.QuantidadeDesconto ?? 1),
            //             ValorTotal = item.Valor * (item.QuantidadeDesconto ?? 1),
            //             Quantidade = item.QuantidadeDesconto ?? 1,
            //             FlagRealizarCobranca = item.FlagRealizarCobranca,
            //         });
            //     }

            if (ResultView.Listagem.Count == 0)
            {
                var grv = await _context.Grv.AsNoTracking().FirstOrDefaultAsync(x => x.GrvId == GrvId, ct);
                string tipoVeiculo = grv != null
                    ? await ObterDescricaoTipoVeiculoAsync(grv.TipoVeiculoId, ct)
                    : "Não informado";
                ResultView.Mensagem =
                    MensagemViewHelper.SetNotFound($"Nenhum serviço registrado para o tipo de veículo: {tipoVeiculo}");
                return ResultView;
            }

            ResultView.Mensagem = MensagemViewHelper
                .SetFound(ResultView.Listagem.Count);
            return ResultView;
        }

        public async Task<SimulacaoDTO> SimularAsync(SimulacaoParameters model, CancellationToken ct)
        {
            #region Consulta

            GrvModel Grv;

            if (model.IdentificadorProcesso > 0)
            {
                Grv = await _context.Grv
                    .Include(x => x.FaturamentoProduto)
                    .Include(x => x.TipoVeiculo)
                    .Include(x => x.Atendimento)
                    .Include(x => x.StatusOperacao)
                    .Include(x => x.Cliente)
                    .AsNoTracking()
                    .OrderByDescending(x => x.DataHoraRemocao)
                    .FirstOrDefaultAsync(x => x.GrvId == model.IdentificadorProcesso, cancellationToken: ct);
            }
            else
            {
                Grv = await _context.Grv
                    .Include(x => x.FaturamentoProduto)
                    .Include(x => x.TipoVeiculo)
                    .Include(x => x.Atendimento)
                    .Include(x => x.StatusOperacao)
                    .Include(x => x.Cliente)
                    .AsNoTracking()
                    .OrderByDescending(x => x.DataHoraRemocao)
                    .FirstOrDefaultAsync(x =>
                        !model.Placa.IsNullOrWhiteSpace()
                            ? x.Placa == model.Placa
                            : model.Chassi.IsNullOrWhiteSpace() || x.Chassi == model.Chassi, cancellationToken: ct);
            }

            #endregion

            SimulacaoDTO ResultView = new();

            #region Validações do Processo GRV

            if (Grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNewMessage(ResultView.Mensagem,
                    MensagemPadraoEnum.NaoEncontradoGrv, MensagemTipoAvisoEnum.Impeditivo);

                ResultView.Mensagem.HtmlStatusCode = HtmlStatusCodeEnum.NotFound;

                return ResultView;
            }

            ResultView.Mensagem = new GrvService(_context)
                .ValidateInputGrv(Grv.GrvId, model.IdentificadorUsuario);

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (!new[] { "V", "G", "O", "H", "1", "3", "7" }.Contains(Grv.StatusOperacaoId))
            {
                var descricaoStatus = Grv.StatusOperacao?.Descricao?.ToUpper();
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a execução da Simulação. " +
                    $"Descrição do Status atual: {descricaoStatus}");

                return ResultView;
            }

            #endregion Validações do Processo GRV

            #region Validações e Ajustes dos Parâmetros

            List<string> erros = new();

            if (model.IdentificadorCliente is <= 0 or null)
            {
                model.IdentificadorCliente = Grv.ClienteId;
            }

            if (model.IdentificadorDeposito is <= 0 or null)
            {
                model.IdentificadorDeposito = Grv.DepositoId;
            }

            if (model.IdentificadorProcesso <= 0 && model.Placa.IsNullOrWhiteSpace() &&
                model.Chassi.IsNullOrWhiteSpace())
            {
                erros.Add("Informe o Identificador do Processo, Placa ou Chassi");
            }

            if (model.IdentificadorProcesso is <= 0 or null)
            {
                if (!model.Placa.IsNullOrWhiteSpace() && !model.Placa.IsPlaca())
                {
                    erros.Add("Placa inválida");
                }
                else if (model.Placa.IsNullOrWhiteSpace() && (model.Chassi.Length < 6 || model.Chassi.Length > 24 ||
                                                              (model.Chassi.Length == 17 && !model.Chassi.IsChassi())))
                {
                    erros.Add("Chassi inválido");
                }
            }

            if (model.IdentificadorCliente is <= 0 or null)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorClienteInvalido);
            }

            if (model.IdentificadorDeposito is <= 0 or null)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorDepositoInvalido);
            }

            DateTime DataHoraPorDeposito = DateTime.MinValue;

            if (model.IdentificadorDeposito > 0)
            {
                DataHoraPorDeposito = new DepositoService(_context)
                    .GetDataHoraPorDeposito(model.IdentificadorDeposito.Value);
            }

            if (model.DataHoraInicialParaCalculo == DateTime.MinValue || model.DataHoraInicialParaCalculo == default)
            {
                model.DataHoraInicialParaCalculo = Grv.DataHoraGuarda;
            }

            if (model.DataHoraFinalParaCalculo == DateTime.MinValue || model.DataHoraFinalParaCalculo == default)
            {
                model.DataHoraFinalParaCalculo =
                    DataHoraPorDeposito != DateTime.MinValue ? DataHoraPorDeposito : DateTime.Now;
            }

            if (DataHoraPorDeposito != DateTime.MinValue && model.DataHoraInicialParaCalculo > DataHoraPorDeposito)
            {
                erros.Add("A Data/Hora Inicial para o Cálculo não pode ser maior do que a Data/Hora do Depósito");
            }

            if (model.DataHoraInicialParaCalculo > model.DataHoraFinalParaCalculo)
            {
                erros.Add(
                    "A Data/Hora Final para o Cálculo não pode ser menor do que a Data/Hora Inicial para o Cálculo");
            }

            if (erros.Count > 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(erros);

                return ResultView;
            }

            #endregion Validações e Ajustes dos Parâmetros

            #region Validações Adicionais

            ResultView.Produto = _mapper.Map<SimulacaoProdutoDTO>(Grv.FaturamentoProduto);

            ResultView.Mensagem = await new ClienteDepositoService(_context)
                .ValidateClienteDepositoAsync(model.IdentificadorCliente.Value, model.IdentificadorDeposito.Value);
            if (Grv.FlagComboio == "S")
                model.IsComboio = true;
            if (!Grv.Placa.IsNullOrWhiteSpace() || !Grv.Chassi.IsNullOrWhiteSpace())
            {
                var detranHubService = _detranHubOptions != null
                    ? new DetranHubService(_httpClientFactory, _mapper, _detranHubOptions)
                    : new DetranHubService(_httpClientFactory, _mapper);

                string placa = Grv.Placa.IsPlaca() ? Grv.Placa : null;
                string chassi = placa == null ? Grv.Chassi : null;

                var detranHubResult = await detranHubService.SearchToPlateOrChassi(placa, chassi, ct);

                if (detranHubResult?.Veiculo != null)
                {
                    ResultView.Veiculo = _mapper.Map<DetranRioVeiculoDTO>(detranHubResult.Veiculo);
                    ResultView.Veiculo.Mensagem = detranHubResult.Mensagem;
                }
                else
                {
                    ResultView.Veiculo = new DetranRioVeiculoDTO
                    {
                        Mensagem = detranHubResult?.Mensagem ?? MensagemViewHelper.SetNotFound("Veículo não encontrado")
                    };
                }

                if (ResultView.Veiculo.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                {
                    // ResultView.Mensagem = MensagemViewHelper.SetNewMessages(ResultView.Mensagem, ResultView.Veiculo.Mensagem);
                }
                else if (ResultView.Veiculo.TipoVeiculo == null)
                {
                    ResultView.Mensagem = MensagemViewHelper.SetNewMessage(ResultView.Mensagem,
                        "Tipo do Veículo não retornado pelo Serviço do Departamento Estadual de Trânsito",
                        MensagemTipoAvisoEnum.Alerta);
                }
            }

            if (ResultView.Mensagem.AvisosImpeditivos.Count + ResultView.Mensagem.Erros.Count > 0)
            {
                ResultView.Mensagem.HtmlStatusCode = HtmlStatusCodeEnum.BadRequest;

                return ResultView;
            }

            #endregion Validações Adicionais

            #region Aplicação das Configurações

            CalculoFaturamentoParametroModel ParametrosCalculoFaturamento = new()
            {
                DataHoraInicialParaCalculo = model.DataHoraInicialParaCalculo.Value,

                DataHoraFinalParaCalculo = model.DataHoraFinalParaCalculo.Value,

                DataHoraPorDeposito = DataHoraPorDeposito,

                FaturarSemGrv = false,

                IsSimulacao = true,

                IsComboio = model.IsComboio,

                StatusOperacaoId =
                    (Grv.StatusOperacaoId == "O" || Grv.StatusOperacaoId == "H" ||
                     !string.IsNullOrWhiteSpace(Grv.DescricaoObjeto))
                        ? "H"
                        : "V",

                IsLeilaoStatus = new[] { "1", "3", "7" }.Contains(Grv.StatusOperacaoId),

                FaturamentoProdutoId = ResultView.Produto.CodigoProduto,

                GrvId = Grv.GrvId,

                NumeroFormularioGrv = Grv.NumeroFormularioGrv,

                TipoVeiculoId = Grv.TipoVeiculoId,

                ClienteDeposito = await _context.ClienteDeposito
                    .Include(x => x.Cliente)
                    .ThenInclude(x => x.Endereco)
                    .Include(x => x.Deposito)
                    .ThenInclude(x => x.Endereco)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                            x.ClienteId == model.IdentificadorCliente && x.DepositoId == model.IdentificadorDeposito,
                        cancellationToken: ct)
            };

            #endregion Aplicação das Configurações

            CalculoDiariasModel CalculoDiarias = new();

            List<TabelaGenericaModel> ListagemTipoCobranca = await new TabelaGenericaService(_context)
                .ListAsync("FAT_TIPO_COBRANCA");

            FaturamentoModel Faturamento;

            try
            {
                (Faturamento, CalculoDiarias) = await FaturarAsync(ParametrosCalculoFaturamento, ct);
            }
            catch (Exception ex)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest(
                        $"Não foi possível realizar o cálculo do faturamento. {ex.Message}");
                return ResultView;
            }

            ResultView.Faturamento = _mapper.Map<SimulacaoFaturamentoDTO>(Faturamento);

            ResultView.Faturamento.ListagemServico =
                _mapper.Map<List<SimulacaoFaturamentoComposicaoDTO>>(Faturamento.ListagemFaturamentoComposicao);

            if (ResultView.Faturamento.ListagemServico?.Count == 0)
            {
                string tipoVeiculo = Grv.TipoVeiculo?.Descricao != null
                    ? $"{Grv.TipoVeiculo.Descricao.Trim()} (ID {Grv.TipoVeiculoId})"
                    : ObterDescricaoTipoVeiculo(Grv.TipoVeiculoId);

                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                    $"Não foi encontrado nenhum Serviço registrado para o tipo de veículo: {tipoVeiculo}");

                return ResultView;
            }

            FaturamentoServicoTipoVeiculoModel FaturamentoServicoTipoVeiculo = new();

            List<SimulacaoFaturamentoComposicaoDTO> servicosValidos = new();

            foreach (var Servico in ResultView.Faturamento.ListagemServico)
            {
                FaturamentoServicoTipoVeiculo = _context.FaturamentoServicoTipoVeiculo
                    .Include(x => x.FaturamentoServicoAssociado)
                    .ThenInclude(x => x.FaturamentoServicoTipo)
                    .Include(x => x.FaturamentoServicosGrvs)
                    .AsNoTracking()
                    .FirstOrDefault(x =>
                        x.FaturamentoServicoTipoVeiculoId == Servico.IdentificadorFaturamentoServicoTipoVeiculo);

                if (FaturamentoServicoTipoVeiculo?.FaturamentoServicoAssociado == null)
                {
                    continue;
                }

                var servicoGrv = FaturamentoServicoTipoVeiculo.FaturamentoServicosGrvs
                    ?.FirstOrDefault(x => x.GrvId == Grv.GrvId);

                Servico.IdentificadorServicoGrv = servicoGrv?.FaturamentoServicoGrvId;
                Servico.TempoTrabalhado = servicoGrv?.TempoTrabalhado;

                if (Servico.TipoServico == TipoCobrancaFaturamentoEnum.Horas || Servico.TipoServico == "H")
                {
                    Servico.QuantidadeServico = null;
                }

                Servico.IdentificadorFaturamentoServicoAssociado =
                    FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociadoId;

                Servico.DescricaoTipoServico = ListagemTipoCobranca
                    .FirstOrDefault(x => x.ValorCadastro == Servico.TipoServico)?.Descricao;

                Servico.NomeServico = FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.Descricao;

                Servico.DataVigenciaInicial =
                    FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.DataVigenciaInicial;

                Servico.DataVigenciaFinal = FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.DataVigenciaFinal;

                Servico.FlagServicoObrigatorio =
                    FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.FlagServicoObrigatorio == "S" ||
                    FaturamentoServicoTipoVeiculo.FaturamentoServicoAssociado.FaturamentoServicoTipo
                        ?.FlagServicoObrigatorio == "S"
                        ? "S"
                        : "N";

                servicosValidos.Add(Servico);
            }

            ResultView.Faturamento.ListagemServico = servicosValidos;

            if (ResultView.Faturamento.ListagemServico.Count == 0)
            {
                string tipoVeiculo = Grv.TipoVeiculo?.Descricao != null
                    ? $"{Grv.TipoVeiculo.Descricao.Trim()} (ID {Grv.TipoVeiculoId})"
                    : ObterDescricaoTipoVeiculo(Grv.TipoVeiculoId);

                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                    $"Não foi encontrado nenhum Serviço válido para o tipo de veículo: {tipoVeiculo}");

                return ResultView;
            }

            ResultView.IdentificadorProcesso = Grv.GrvId;

            ResultView.NumeroProcesso = Grv.NumeroFormularioGrv;
            ResultView.StatusOperacaoId = Grv.StatusOperacaoId;
            ResultView.StatusOperacaoDescricao = Grv.StatusOperacao?.Descricao;

            ResultView.DataHoraRemocao = Grv.DataHoraRemocao;

            ResultView.DataHoraGuarda = Grv.DataHoraGuarda;

            ResultView.DataHoraInicialParaCalculo = CalculoDiarias.DataHoraInicialParaCalculo;

            ResultView.DataHoraFinalParaCalculo = CalculoDiarias.DataHoraFinalParaCalculo.Value;

            ResultView.QuantidadeDiarias = CalculoDiarias.Diarias;

            ResultView.IdentificadorAtendimento = Grv.Atendimento != null ? Grv.Atendimento.AtendimentoId : 0;
            ResultView.DescricaoObjeto = Grv.DescricaoObjeto;
            ResultView.FlagObjetoApreendido = (!string.IsNullOrWhiteSpace(Grv.DescricaoObjeto) ||
                                               Grv.StatusOperacaoId == "O" || Grv.StatusOperacaoId == "H")
                ? "S"
                : "N";
            EnderecoService Endereco = new();

            ResultView.Cliente = new()
            {
                IdentificadorCliente = ParametrosCalculoFaturamento.ClienteDeposito.ClienteId,
                Nome = ParametrosCalculoFaturamento.ClienteDeposito.Cliente.Nome,

                Endereco = Endereco.FormatarEndereco(ParametrosCalculoFaturamento.ClienteDeposito.Cliente.Endereco,
                    ParametrosCalculoFaturamento.ClienteDeposito.Cliente.NumeroEndereco,
                    ParametrosCalculoFaturamento.ClienteDeposito.Cliente.ComplementoEndereco),
                EmitirNota = Grv.Cliente.FlagEmissaoNotaFiscal == "S"
            };

            ResultView.Deposito = new()
            {
                IdentificadorDeposito = ParametrosCalculoFaturamento.ClienteDeposito.ClienteDepositoId,
                Nome = ParametrosCalculoFaturamento.ClienteDeposito.Deposito.Nome,

                Telefone = ParametrosCalculoFaturamento.ClienteDeposito.Deposito.TelefoneMob,

                Endereco = Endereco.FormatarEndereco(ParametrosCalculoFaturamento.ClienteDeposito.Deposito.Endereco,
                    ParametrosCalculoFaturamento.ClienteDeposito.Deposito.NumeroEndereco,
                    ParametrosCalculoFaturamento.ClienteDeposito.Deposito.ComplementoEndereco)
            };


            ResultView.IdentificadorClienteDeposito = ParametrosCalculoFaturamento.ClienteDeposito.ClienteDepositoId;
            ResultView.Mensagem = MensagemViewHelper.SetOk();

            return ResultView;
        }

        public async Task<MensagemDTO> UpdateFormaPagamentoAsync(int FaturamentoId, byte TipoMeioCobrancaId,
            int UsuarioId, CancellationToken ct)
        {
            MensagemDTO ResultView = new();

            List<string> erros = new();

            if (FaturamentoId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorFaturamentoInvalido);
            }

            if (TipoMeioCobrancaId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorTipoMeioCobrancaInvalido);
            }

            if (erros.Count > 0)
            {
                return MensagemViewHelper.SetBadRequest(erros);
            }

            FaturamentoModel Faturamento = await _context.Faturamento
                .Include(x => x.TipoMeioCobranca)
                .Include(x => x.Atendimento)
                .ThenInclude(x => x.Grv)
                .ThenInclude(x => x.Cliente)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaturamentoId == FaturamentoId, ct);

            if (Faturamento == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamento);
            }
            else if (Faturamento.Status == "C")
            {
                return MensagemViewHelper.SetBadRequest("Esse Faturamento foi cancelado");
            }
            else if (Faturamento.Status == "P")
            {
                return MensagemViewHelper.SetBadRequest("Esse Faturamento já foi pago");
            }
            else if (Faturamento.TipoMeioCobrancaId == TipoMeioCobrancaId)
            {
                return MensagemViewHelper.SetBadRequest("Forma de Pagamento já selecionada");
            }

            ResultView = new GrvService(_context)
                .ValidateInputGrv(Faturamento.Atendimento.Grv.GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            TipoMeioCobrancaModel TipoMeioCobranca = await _context.TipoMeioCobranca
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TipoMeioCobrancaId == TipoMeioCobrancaId, ct);

            if (TipoMeioCobranca == null)
            {
                return MensagemViewHelper.SetBadRequest($"Forma de Pagamento inexistente: {TipoMeioCobrancaId}");
            }
            else if (TipoMeioCobranca.FlagAtivo == "N")
            {
                return MensagemViewHelper.SetBadRequest($"Essa Forma de Pagamento está desativada");
            }
            else if (TipoMeioCobranca.Alias == TipoMeioCobrancaAliasEnum.PixEstatico &&
                     Faturamento.Atendimento.Grv.Cliente.FlagPossuiPixEstatico == "N")
            {
                return MensagemViewHelper.SetBadRequest("Este Cliente não está configurado para emitir PIX Estático");
            }
            else if (TipoMeioCobranca.Alias == TipoMeioCobrancaAliasEnum.PixDinamico &&
                     Faturamento.Atendimento.Grv.Cliente.FlagPossuiPixDinamico == "N")
            {
                return MensagemViewHelper.SetBadRequest("Este Cliente não está configurado para emitir PIX Dinâmico");
            }

            await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct);

            try
            {
                await DeleteTipoMeioCobrancaAtual(FaturamentoId, Faturamento.TipoMeioCobranca, ct);

                await _context.Faturamento
                    .Where(x => x.FaturamentoId == FaturamentoId)
                    .UpdateAsync(x => new FaturamentoModel() { TipoMeioCobrancaId = TipoMeioCobrancaId }, ct);

                await _context.SaveChangesAsync(ct);

                await transaction.CommitAsync(ct);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(ct);

                return MensagemViewHelper.SetInternalServerError("Ocorreu um erro ao alterar a Forma de Pagamento");
            }

            return MensagemViewHelper.SetOk("Forma de Pagamento alterada com sucesso");
        }

        public async Task<FaturamentoDTO> ConfirmarPagamentoAsync(PagamentoParameters parameters, CancellationToken ct)
        {
            FaturamentoDTO ResultView = new();

            List<string> erros = new();

            if (parameters.IdentificadorFaturamento <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorFaturamentoInvalido);
            }


            if (erros.Count > 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(erros);
                return ResultView;
            }

            FaturamentoModel Faturamento = await _context.Faturamento
                .Include(x => x.TipoMeioCobranca)
                .Include(x => x.Atendimento)
                .ThenInclude(x => x.Grv)
                .ThenInclude(x => x.Cliente)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaturamentoId == parameters.IdentificadorFaturamento,
                    cancellationToken: ct);

            if (Faturamento == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamento);
                return ResultView;
            }
            else if (Faturamento.Status == "C")
            {
                ResultView.Faturamento = _mapper.Map<FaturamentoCadastroDTO>(Faturamento);
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Esse Faturamento foi cancelado");
                return ResultView;
            }
            else if (Faturamento.Status == "P")
            {
                ResultView.Faturamento = _mapper.Map<FaturamentoCadastroDTO>(Faturamento);
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Esse Faturamento já foi pago");
                return ResultView;
            }

            ResultView.Faturamento = _mapper.Map<FaturamentoCadastroDTO>(Faturamento);

            ResultView.IdentificadorProcesso = Faturamento.Atendimento.Grv.GrvId;

            ResultView.IdentificadorAtendimento = Faturamento.Atendimento.Grv.Atendimento.AtendimentoId;

            if (Faturamento.Atendimento.Grv.StatusOperacaoId is not ("L" or "R" or "T"))
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest(
                        "Status da operação do GRV não permite a confirmação de pagamento");
                return ResultView;
            }

            try
            {
                TipoMeioCobrancaModel TipoMeioCobranca = await _context.TipoMeioCobranca
                    .FirstOrDefaultAsync(x => x.TipoMeioCobrancaId == Faturamento.TipoMeioCobrancaId, ct)!;

                // Se o Tipo de Cobrança for PIX Dinâmico
                if (TipoMeioCobranca.Alias.Equals("PIXDIN"))
                {
                    PixDinamicoDTO pixDinamico = new();
                    pixDinamico = await new PixDinamicoService(_context, _mapper, _httpClientFactory)
                        .ConsultaAsync(parameters.IdentificadorFaturamento, parameters.IdentificadorUsuario, ct);
                    if (pixDinamico.IdentificadorPixDinamicoTipoStatusGeracao != 2 &&
                        !parameters.ConfirmoPagamentoComSenha)
                    {
                        var statusPix =
                            await _context.PixDinamicoTipoStatusGeracao
                                .AsNoTracking()
                                .FirstOrDefaultAsync(x =>
                                    x.PixDinamicoTipoStatusGeracaoId ==
                                    pixDinamico.IdentificadorPixDinamicoTipoStatusGeracao, cancellationToken: ct)!;
                        ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                            $"Pix ainda não confirmado, status atual: {statusPix?.Descricao}");
                        return ResultView;
                    }
                }
                else if (TipoMeioCobranca.Alias.Equals("CCRED") || TipoMeioCobranca.Alias.Equals("CDEBI"))
                {
                    var faturamentoCartao = await CreateFaturamentoCartao(Faturamento, parameters.Cartoes, ct);

                    if (faturamentoCartao.HtmlStatusCode == HtmlStatusCodeEnum.BadRequest)
                    {
                        ResultView.Mensagem =
                            MensagemViewHelper.SetBadRequest("Erro ao efetuar pagamento com cartão");
                        return ResultView;
                    }
                }
                else if (TipoMeioCobranca.Alias.Equals("DAT"))
                {
                    RetornoBancarioAtendimentoDTO statusDat = await _provider.GetService<TransalvadorService>()
                        .ConsultarStatusBancarioAsync(
                            new ConsultarStatusBancarioParameters()
                            {
                                NumeroDat = Faturamento.NumeroDocumentoDat
                            }, ct);

                    if (statusDat.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                    {
                        ResultView.Mensagem = statusDat.Mensagem;
                        return ResultView;
                    }

                    //if (!statusDat.Status.Equals("PAGO") && statusDat.DataPagamento is null)
                    //{
                    //    ResultView.Mensagem =
                    //        MensagemViewHelper.SetBadRequest("Pagamento ainda não confirmado");
                    //    return ResultView;
                    //}
                }

                //Atualização do faturamento
                await _context.Faturamento
                    .Where(x => x.FaturamentoId == parameters.IdentificadorFaturamento)
                    .UpdateAsync(x => new FaturamentoModel()
                    {
                        Status = "P",
                        UsuarioAlteracaoId = parameters.IdentificadorUsuario,
                        DataPrazoRetiradaVeiculo = DateTime.Now.AddDays(1),
                        ValorPagamento = Faturamento.ValorFaturado,
                        DataPagamento = DateTime.Now
                    }, ct);

                // //Atualização da Forma Liberação
                // await _context.Atendimento
                //     .Where(x => x.AtendimentoId == Faturamento.AtendimentoId)
                //     .UpdateAsync(x => new AtendimentoModel()
                //     {
                //         FormaLiberacaoNome = Faturamento.Atendimento.ResponsavelNome,
                //         FormaLiberacaoCNH = Faturamento.Atendimento.ResponsavelCnh,
                //         FormaLiberacaoCPF = Faturamento.Atendimento.ResponsavelDocumento,
                //         FormaLiberacao = "C",
                //         UsuarioAlteracaoId = parameters.IdentificadorUsuario,
                //         FlagPagamentoFinanciado = "N"
                //     }, ct);

                if (!parameters.SaidaParaReparo)
                {
                    await _context.Grv
                        .Where(x => x.GrvId == Faturamento.Atendimento.GrvId)
                        .UpdateAsync(x => new GrvModel()
                        {
                            StatusOperacaoId = "T",
                            DataAlteracao = DateTime.Now,
                            UsuarioAlteracaoId = parameters.IdentificadorUsuario
                        }, ct);
                }

                await _context.SaveChangesAsync(ct);

                ResultView.Faturamento.Status = "P";
                ResultView.Mensagem = MensagemViewHelper.SetUpdateSuccess("Pagamento confirmado com sucesso");
                return ResultView;
            }
            catch (Exception ex)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest("Ocorreu um erro ao confirmar o pagamento.");
                return ResultView;
            }
        }

        private async Task<DetranRioVeiculoDTO> ObterVeiculoDTOAsync(VeiculoConsultaInfo veiculoInfo)
        {
            if (veiculoInfo == null)
            {
                return null;
            }

            DetranRioVeiculoDTO veiculoDTO = null;

            if (!veiculoInfo.Placa.IsNullOrWhiteSpace() || !veiculoInfo.Chassi.IsNullOrWhiteSpace())
            {
                try
                {
                    var detranHubService = _detranHubOptions != null
                        ? new DetranHubService(_httpClientFactory, _mapper, _detranHubOptions)
                        : new DetranHubService(_httpClientFactory, _mapper);

                    string placa = veiculoInfo.Placa.IsPlaca() ? veiculoInfo.Placa : null;
                    string chassi = placa == null ? veiculoInfo.Chassi : null;

                    var detranHubResult = await detranHubService.SearchToPlateOrChassi(placa, chassi);

                    if (detranHubResult?.Veiculo != null)
                    {
                        veiculoDTO = _mapper.Map<DetranRioVeiculoDTO>(detranHubResult.Veiculo);
                        veiculoDTO.Mensagem = detranHubResult.Mensagem;
                    }
                }
                catch
                {
                    // Falha no serviço externo não impede exibição dos dados do GRV
                }
            }

            if (veiculoDTO == null)
            {
                veiculoDTO = new DetranRioVeiculoDTO
                {
                    Placa = veiculoInfo.Placa,
                    Chassi = veiculoInfo.Chassi,
                    Renavam = veiculoInfo.Renavam,
                    Uf = veiculoInfo.Uf,
                    Cor = veiculoInfo.Cor,
                    MarcaModelo = veiculoInfo.MarcaModelo,
                    TipoVeiculo = veiculoInfo.TipoVeiculo,
                    Mensagem = MensagemViewHelper.SetOk()
                };
            }
            else
            {
                if (string.IsNullOrWhiteSpace(veiculoDTO.Placa)) veiculoDTO.Placa = veiculoInfo.Placa;
                if (string.IsNullOrWhiteSpace(veiculoDTO.Chassi)) veiculoDTO.Chassi = veiculoInfo.Chassi;
                if (string.IsNullOrWhiteSpace(veiculoDTO.Renavam)) veiculoDTO.Renavam = veiculoInfo.Renavam;
                if (string.IsNullOrWhiteSpace(veiculoDTO.Uf)) veiculoDTO.Uf = veiculoInfo.Uf;
                if (veiculoDTO.Cor == null && veiculoInfo.Cor != null)
                {
                    veiculoDTO.Cor = veiculoInfo.Cor;
                }

                if (veiculoDTO.MarcaModelo == null && veiculoInfo.MarcaModelo != null)
                {
                    veiculoDTO.MarcaModelo = veiculoInfo.MarcaModelo;
                }

                if ((veiculoDTO.TipoVeiculo == null || veiculoDTO.TipoVeiculo.IdentificadorTipoVeiculo <= 0) &&
                    veiculoInfo.TipoVeiculo != null)
                {
                    veiculoDTO.TipoVeiculo = veiculoInfo.TipoVeiculo;
                }
            }

            return veiculoDTO;
        }

        private async Task<GrvConsultaDados> ObterGrvConsultaDadosAsync(int grvId, CancellationToken ct)
        {
            if (grvId <= 0) return null;

            var g = await _context.Grv
                .Where(x => x.GrvId == grvId)
                .Select(x => new
                {
                    x.GrvId,
                    x.NumeroFormularioGrv,
                    x.DataHoraRemocao,
                    x.DataHoraGuarda,
                    x.StatusOperacaoId,
                    StatusOperacaoDescricao = x.StatusOperacao != null ? x.StatusOperacao.Descricao : null,
                    x.DescricaoObjeto,
                    ClienteId = x.Cliente != null ? (int?)x.Cliente.ClienteId : null,
                    ClienteNome = x.Cliente != null ? x.Cliente.Nome : null,
                    ClienteFlagEmissaoNotaFiscal = x.Cliente != null ? x.Cliente.FlagEmissaoNotaFiscal : null,
                    ClienteNumeroEndereco = x.Cliente != null ? x.Cliente.NumeroEndereco : null,
                    ClienteComplementoEndereco = x.Cliente != null ? x.Cliente.ComplementoEndereco : null,
                    ClienteTipoLogradouro = x.Cliente != null && x.Cliente.Endereco != null
                        ? x.Cliente.Endereco.TipoLogradouro
                        : null,
                    ClienteLogradouro = x.Cliente != null && x.Cliente.Endereco != null
                        ? x.Cliente.Endereco.Logradouro
                        : null,
                    ClienteBairro = x.Cliente != null && x.Cliente.Endereco != null ? x.Cliente.Endereco.Bairro : null,
                    ClienteMunicipio = x.Cliente != null && x.Cliente.Endereco != null
                        ? x.Cliente.Endereco.Municipio
                        : null,
                    ClienteUF = x.Cliente != null && x.Cliente.Endereco != null ? x.Cliente.Endereco.UF : null,
                    DepositoId = x.Deposito != null ? (int?)x.Deposito.DepositoId : null,
                    DepositoNome = x.Deposito != null ? x.Deposito.Nome : null,
                    DepositoTelefoneMob = x.Deposito != null ? x.Deposito.TelefoneMob : null,
                    DepositoNumeroEndereco = x.Deposito != null ? x.Deposito.NumeroEndereco : null,
                    DepositoComplementoEndereco = x.Deposito != null ? x.Deposito.ComplementoEndereco : null,
                    DepositoTipoLogradouro = x.Deposito != null && x.Deposito.Endereco != null
                        ? x.Deposito.Endereco.TipoLogradouro
                        : null,
                    DepositoLogradouro = x.Deposito != null && x.Deposito.Endereco != null
                        ? x.Deposito.Endereco.Logradouro
                        : null,
                    DepositoBairro = x.Deposito != null && x.Deposito.Endereco != null
                        ? x.Deposito.Endereco.Bairro
                        : null,
                    DepositoMunicipio = x.Deposito != null && x.Deposito.Endereco != null
                        ? x.Deposito.Endereco.Municipio
                        : null,
                    DepositoUF = x.Deposito != null && x.Deposito.Endereco != null ? x.Deposito.Endereco.UF : null,
                    x.Placa,
                    x.Chassi,
                    x.Renavam,
                    x.VeiculoUF,
                    CorId = x.Cor != null ? (int?)x.Cor.CorId : null,
                    Cor = x.Cor != null ? x.Cor.Cor : null,
                    CorSecundaria = x.Cor != null ? x.Cor.CorSecundaria : null,
                    MarcaModeloId = x.MarcaModelo != null ? (int?)x.MarcaModelo.MarcaModeloId : null,
                    MarcaModelo = x.MarcaModelo != null ? x.MarcaModelo.MarcaModelo : null,
                    TipoVeiculoId = x.TipoVeiculo != null ? (byte?)x.TipoVeiculo.TipoVeiculoId : null,
                    TipoVeiculoDescricao = x.TipoVeiculo != null ? x.TipoVeiculo.Descricao : null,
                    TipoVeiculoFlagNaoRequerCnh =
                        x.TipoVeiculo != null ? x.TipoVeiculo.FlagNaoRequerCnhNaLiberacao : null,
                    CodigoIdentificacaoCliente = x.ClienteCodigoIdentificacao != null
                        ? x.ClienteCodigoIdentificacao.CodigoIdentificacao
                        : null,
                    x.Rfid
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);

            if (g == null) return null;

            return new GrvConsultaDados
            {
                GrvId = g.GrvId,
                NumeroProcesso = g.NumeroFormularioGrv,
                CodigoAlvaraDeLiberacao = g.Rfid,
                CodigoIdentificacaoCliente = g.CodigoIdentificacaoCliente,
                DataHoraRemocao = g.DataHoraRemocao,
                DataHoraGuarda = g.DataHoraGuarda,
                StatusOperacaoId = g.StatusOperacaoId,
                StatusOperacaoDescricao = g.StatusOperacaoDescricao,
                DescricaoObjeto = g.DescricaoObjeto,
                FlagObjetoApreendido =
                    (!string.IsNullOrWhiteSpace(g.DescricaoObjeto) || g.StatusOperacaoId == "O" ||
                     g.StatusOperacaoId == "H")
                        ? "S"
                        : "N",
                Cliente = g.ClienteId.HasValue
                    ? new ClienteConsultaDados
                    {
                        ClienteId = g.ClienteId.Value,
                        Nome = g.ClienteNome,
                        NumeroEndereco = g.ClienteNumeroEndereco,
                        ComplementoEndereco = g.ClienteComplementoEndereco,
                        TipoLogradouro = g.ClienteTipoLogradouro,
                        Logradouro = g.ClienteLogradouro,
                        Bairro = g.ClienteBairro,
                        Municipio = g.ClienteMunicipio,
                        UF = g.ClienteUF,
                        FlagEmissaoNotaFiscal = g.ClienteFlagEmissaoNotaFiscal
                    }
                    : null,
                Deposito = g.DepositoId.HasValue
                    ? new DepositoConsultaDados
                    {
                        DepositoId = g.DepositoId.Value,
                        Nome = g.DepositoNome,
                        TelefoneMob = g.DepositoTelefoneMob,
                        NumeroEndereco = g.DepositoNumeroEndereco,
                        ComplementoEndereco = g.DepositoComplementoEndereco,
                        TipoLogradouro = g.DepositoTipoLogradouro,
                        Logradouro = g.DepositoLogradouro,
                        Bairro = g.DepositoBairro,
                        Municipio = g.DepositoMunicipio,
                        UF = g.DepositoUF
                    }
                    : null,
                Veiculo = new VeiculoConsultaInfo
                {
                    Placa = g.Placa,
                    Chassi = g.Chassi,
                    Renavam = g.Renavam,
                    Uf = g.VeiculoUF,
                    Cor = g.CorId.HasValue
                        ? new CorDTO
                        {
                            IdentificadorCor = g.CorId.Value,
                            Cor = g.Cor,
                            CorSecundaria = g.CorSecundaria
                        }
                        : null,
                    MarcaModelo = g.MarcaModeloId.HasValue
                        ? new MarcaModeloDTO
                        {
                            IdentificadorMarcaModelo = g.MarcaModeloId.Value,
                            MarcaModelo = g.MarcaModelo
                        }
                        : null,
                    TipoVeiculo = g.TipoVeiculoId.HasValue
                        ? new TipoVeiculoDTO
                        {
                            IdentificadorTipoVeiculo = g.TipoVeiculoId.Value,
                            Descricao = g.TipoVeiculoDescricao,
                            FlagNaoRequerCnhNaLiberacao = g.TipoVeiculoFlagNaoRequerCnh
                        }
                        : null
                }
            };
        }

        private async Task<AtendimentoDTO> ObterAtendimentoConsultaDTOAsync(int? atendimentoId, int? grvId,
            int identificadorUsuario, CancellationToken ct)
        {
            var query = _context.Atendimento.AsNoTracking();

            if (atendimentoId.HasValue && atendimentoId.Value > 0)
            {
                query = query.Where(x => x.AtendimentoId == atendimentoId.Value);
            }
            else if (grvId.HasValue && grvId.Value > 0)
            {
                query = query.Where(x => x.GrvId == grvId.Value);
            }
            else
            {
                return null;
            }

            var raw = await query
                .Select(x => new
                {
                    x.AtendimentoId,
                    x.GrvId,
                    x.QualificacaoResponsavelId,
                    UsuarioNome = x.UsuarioCadastro != null && x.UsuarioCadastro.Pessoa != null
                        ? x.UsuarioCadastro.Pessoa.Nome
                        : null,
                    UsuarioNomeMeio = x.UsuarioCadastro != null && x.UsuarioCadastro.Pessoa != null
                        ? x.UsuarioCadastro.Pessoa.NomeMeio
                        : null,
                    UsuarioSobrenome = x.UsuarioCadastro != null && x.UsuarioCadastro.Pessoa != null
                        ? x.UsuarioCadastro.Pessoa.Sobrenome
                        : null,
                    x.ResponsavelNome,
                    x.ResponsavelDocumento,
                    ResponsavelCNH = x.ResponsavelCnh,
                    x.ResponsavelEndereco,
                    x.ResponsavelNumero,
                    x.ResponsavelComplemento,
                    x.ResponsavelBairro,
                    x.ResponsavelMunicipio,
                    x.ResponsavelUF,
                    x.ResponsavelCEP,
                    x.ResponsavelDDD,
                    x.ResponsavelTelefone,
                    x.ProprietarioNome,
                    x.ProprietarioTipoDocumentoId,
                    x.ProprietarioDocumento,
                    x.FormaLiberacao,
                    x.FormaLiberacaoNome,
                    x.FormaLiberacaoCNH,
                    x.FormaLiberacaoCPF,
                    x.FormaLiberacaoPlaca,
                    x.ProprietarioEndereco,
                    x.ProprietarioNumero,
                    x.ProprietarioComplemento,
                    x.ProprietarioBairro,
                    x.ProprietarioMunicipio,
                    x.ProprietarioUF,
                    x.ProprietarioCEP,
                    x.ProprietarioDDD,
                    x.ProprietarioTelefone,
                    x.NotaFiscalNome,
                    x.NotaFiscalDocumento,
                    x.NotaFiscalEndereco,
                    x.NotaFiscalNumero,
                    x.NotaFiscalComplemento,
                    x.NotaFiscalBairro,
                    x.NotaFiscalMunicipio,
                    x.NotaFiscalUF,
                    x.NotaFiscalCEP,
                    x.NotaFiscalDDD,
                    x.NotaFiscalTelefone,
                    x.NotaFiscalEmail,
                    x.NotaFiscalInscricaoMunicipal,
                    x.TotalImpressoes,
                    x.StatusCadastroERP,
                    StatusCadastroOrdensVendaERP = x.StatusCadastroOrdemVendaERP,
                    x.FlagPagamentoFinanciado,
                    FlagAtendimentoWS = x.FlagAtendimentoWs,
                    x.DataHoraInicioAtendimento,
                    x.DataCadastro,
                    x.DataAlteracao,
                    SaidaParaReparoId = x.SaidaParaReparo != null ? (int?)x.SaidaParaReparo.Id : null,
                    SaidaParaReparoAtendimentoId =
                        x.SaidaParaReparo != null ? (int?)x.SaidaParaReparo.AtendimentoId : null,
                    SaidaParaReparoDataSaida =
                        x.SaidaParaReparo != null ? (DateTime?)x.SaidaParaReparo.DataSaida : null,
                    SaidaParaReparoDataPrevisaoRetorno = x.SaidaParaReparo != null
                        ? (DateTime?)x.SaidaParaReparo.DataPrevisaoRetorno
                        : null,
                    SaidaParaReparoMotivoSaida = x.SaidaParaReparo != null ? x.SaidaParaReparo.MotivoSaida : null
                })
                .FirstOrDefaultAsync(ct);

            if (raw == null)
            {
                return null;
            }

            string nomeCompletoUsuario = null;
            if (!string.IsNullOrWhiteSpace(raw.UsuarioNome))
            {
                var partes = new[] { raw.UsuarioNome, raw.UsuarioNomeMeio, raw.UsuarioSobrenome }
                    .Where(p => !string.IsNullOrWhiteSpace(p));
                nomeCompletoUsuario = string.Join(" ", partes);
            }

            var dto = new AtendimentoDTO
            {
                IdentificadorAtendimento = raw.AtendimentoId,
                IdentificadorProcesso = raw.GrvId,
                IdentificadorQualificacaoResponsavel = raw.QualificacaoResponsavelId,
                NomeUsuarioResponsavelCadastro = nomeCompletoUsuario,
                ResponsavelNome = raw.ResponsavelNome,
                ResponsavelDocumento = raw.ResponsavelDocumento,
                ResponsavelCNH = raw.ResponsavelCNH,
                ResponsavelEndereco = raw.ResponsavelEndereco,
                ResponsavelNumero = raw.ResponsavelNumero,
                ResponsavelComplemento = raw.ResponsavelComplemento,
                ResponsavelBairro = raw.ResponsavelBairro,
                ResponsavelMunicipio = raw.ResponsavelMunicipio,
                ResponsavelUF = raw.ResponsavelUF,
                ResponsavelCEP = raw.ResponsavelCEP,
                ResponsavelDDD = raw.ResponsavelDDD,
                ResponsavelTelefone = raw.ResponsavelTelefone,
                ProprietarioNome = raw.ProprietarioNome,
                IdentificadorProprietarioTipoDocumento = raw.ProprietarioTipoDocumentoId,
                ProprietarioDocumento = raw.ProprietarioDocumento,
                FormaLiberacao = raw.FormaLiberacao,
                FormaLiberacaoNome = raw.FormaLiberacaoNome,
                FormaLiberacaoCNH = raw.FormaLiberacaoCNH,
                FormaLiberacaoCPF = raw.FormaLiberacaoCPF,
                FormaLiberacaoPlaca = raw.FormaLiberacaoPlaca,
                ProprietarioEndereco = raw.ProprietarioEndereco,
                ProprietarioNumero = raw.ProprietarioNumero,
                ProprietarioComplemento = raw.ProprietarioComplemento,
                ProprietarioBairro = raw.ProprietarioBairro,
                ProprietarioMunicipio = raw.ProprietarioMunicipio,
                ProprietarioUF = raw.ProprietarioUF,
                ProprietarioCEP = raw.ProprietarioCEP,
                ProprietarioDDD = raw.ProprietarioDDD,
                ProprietarioTelefone = raw.ProprietarioTelefone,
                NotaFiscalNome = raw.NotaFiscalNome,
                NotaFiscalDocumento = raw.NotaFiscalDocumento,
                NotaFiscalEndereco = raw.NotaFiscalEndereco,
                NotaFiscalNumero = raw.NotaFiscalNumero,
                NotaFiscalComplemento = raw.NotaFiscalComplemento,
                NotaFiscalBairro = raw.NotaFiscalBairro,
                NotaFiscalMunicipio = raw.NotaFiscalMunicipio,
                NotaFiscalUF = raw.NotaFiscalUF,
                NotaFiscalCEP = raw.NotaFiscalCEP,
                NotaFiscalDDD = raw.NotaFiscalDDD,
                NotaFiscalTelefone = raw.NotaFiscalTelefone,
                NotaFiscalEmail = raw.NotaFiscalEmail,
                NotaFiscalInscricaoMunicipal = raw.NotaFiscalInscricaoMunicipal,
                TotalImpressoes = raw.TotalImpressoes,
                StatusCadastroERP = raw.StatusCadastroERP,
                StatusCadastroOrdensVendaERP = raw.StatusCadastroOrdensVendaERP,
                FlagPagamentoFinanciado = raw.FlagPagamentoFinanciado,
                FlagAtendimentoWS = raw.FlagAtendimentoWS,
                DataHoraInicioAtendimento = raw.DataHoraInicioAtendimento,
                DataCadastro = raw.DataCadastro,
                DataAlteracao = raw.DataAlteracao,
                SaidaParaReparo = raw.SaidaParaReparoId.HasValue
                    ? new AtendimentoSaidaParaReparoDTO
                    {
                        IdentificadorSaidaReparo = raw.SaidaParaReparoId.Value,
                        IdentificadorAtendimento = raw.SaidaParaReparoAtendimentoId ?? raw.AtendimentoId,
                        DataSaida = raw.SaidaParaReparoDataSaida ?? default,
                        DataPrevisaoRetorno = raw.SaidaParaReparoDataPrevisaoRetorno ?? default,
                        MotivoSaida = raw.SaidaParaReparoMotivoSaida
                    }
                    : null
            };

            if (dto.IdentificadorAtendimento > 0)
            {
                try
                {
                    ImageListDTO fotoResponsavel = await new AtendimentoService(_context, _mapper, _httpClientFactory)
                        .GetFotoResponsavelAsync(dto.IdentificadorAtendimento, identificadorUsuario);

                    if (fotoResponsavel.Listagem?.Count > 0)
                    {
                        dto.FotoResponsavel = fotoResponsavel.Listagem.FirstOrDefault()?.Imagem;
                    }
                }
                catch
                {
                    // Falha ao obter foto não impede retorno do atendimento
                }
            }

            return dto;
        }

        public async Task<FaturamentoConsultaDTO> ConsultarPorProcessoAsync(int identificadorProcesso,
            int identificadorUsuario, CancellationToken ct)
        {
            FaturamentoConsultaDTO ResultView = new();

            if (identificadorProcesso <= 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Identificador do Processo inválido");
                return ResultView;
            }

            var grvData = await ObterGrvConsultaDadosAsync(identificadorProcesso, ct);

            if (grvData == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
                return ResultView;
            }

            var atendimentoDTO = await ObterAtendimentoConsultaDTOAsync(null, grvData.GrvId, identificadorUsuario, ct);

            ResultView.IdentificadorProcesso = grvData.GrvId;
            ResultView.NumeroProcesso = grvData.NumeroProcesso;
            ResultView.CodigoAlvaraDeLiberacao = grvData.CodigoAlvaraDeLiberacao;
            ResultView.CodigoIdentificacaoCliente = grvData.CodigoIdentificacaoCliente;
            ResultView.DataHoraRemocao = grvData.DataHoraRemocao;
            ResultView.DataHoraGuarda = grvData.DataHoraGuarda;
            ResultView.StatusOperacaoId = grvData.StatusOperacaoId;
            ResultView.StatusOperacaoDescricao = grvData.StatusOperacaoDescricao;
            ResultView.FlagObjetoApreendido = grvData.FlagObjetoApreendido;
            ResultView.DescricaoObjeto = grvData.DescricaoObjeto;
            ResultView.Faturamentos = new List<SimulacaoFaturamentoDTO>();
            ResultView.NotaFiscal = new List<NFERetornoFaturamentoDTO>();
            ResultView.IdentificadorFaturamento = null;
            ResultView.TipoMeioCobrancaId = null;

            EnderecoService enderecoService = new();

            if (grvData.Cliente != null)
            {
                ResultView.Cliente = new SimulacaoClienteDTO
                {
                    IdentificadorCliente = grvData.Cliente.ClienteId,
                    Nome = grvData.Cliente.Nome,
                    Endereco = enderecoService.FormatarEndereco(
                        grvData.Cliente.TipoLogradouro,
                        grvData.Cliente.Logradouro,
                        grvData.Cliente.NumeroEndereco,
                        grvData.Cliente.ComplementoEndereco,
                        grvData.Cliente.Bairro,
                        grvData.Cliente.Municipio,
                        grvData.Cliente.UF),
                    EmitirNota = grvData.Cliente.FlagEmissaoNotaFiscal == "S"
                };
            }
            else
            {
                ResultView.Cliente = null;
            }

            if (grvData.Deposito != null)
            {
                ResultView.Deposito = new SimulacaoDepositoDTO
                {
                    IdentificadorDeposito = grvData.Deposito.DepositoId,
                    Nome = grvData.Deposito.Nome,
                    Telefone = grvData.Deposito.TelefoneMob,
                    Endereco = enderecoService.FormatarEndereco(
                        grvData.Deposito.TipoLogradouro,
                        grvData.Deposito.Logradouro,
                        grvData.Deposito.NumeroEndereco,
                        grvData.Deposito.ComplementoEndereco,
                        grvData.Deposito.Bairro,
                        grvData.Deposito.Municipio,
                        grvData.Deposito.UF)
                };
            }
            else
            {
                ResultView.Deposito = null;
            }

            ResultView.IdentificadorAtendimento = atendimentoDTO?.IdentificadorAtendimento;
            ResultView.Atendimento = atendimentoDTO;
            ResultView.Veiculo = await ObterVeiculoDTOAsync(grvData.Veiculo);
            ResultView.Mensagem = MensagemViewHelper.SetOk();

            return ResultView;
        }

        public async Task<FaturamentoConsultaDTO> ConsultarPorFaturamentoAsync(int identificadorFaturamento,
            int identificadorUsuario, CancellationToken ct)
        {
            FaturamentoConsultaDTO ResultView = new();

            if (identificadorFaturamento <= 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(new List<string>
                    { MensagemPadraoEnum.IdentificadorFaturamentoInvalido });
                return ResultView;
            }

            var faturamentoBase = await _context.Faturamento
                .Where(x => x.FaturamentoId == identificadorFaturamento)
                .Select(x => new
                {
                    x.FaturamentoId,
                    x.AtendimentoId,
                    x.TipoMeioCobrancaId,
                    x.ValorPagamento
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);

            if (faturamentoBase == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("Faturamento não encontrado");
                return ResultView;
            }

            AtendimentoDTO atendimentoDTO = null;
            if (faturamentoBase.AtendimentoId > 0)
            {
                atendimentoDTO =
                    await ObterAtendimentoConsultaDTOAsync(faturamentoBase.AtendimentoId, null, identificadorUsuario,
                        ct);
            }

            GrvConsultaDados grvData = null;
            if (atendimentoDTO != null && atendimentoDTO.IdentificadorProcesso > 0)
            {
                grvData = await ObterGrvConsultaDadosAsync(atendimentoDTO.IdentificadorProcesso, ct);
            }

            var faturamentosQuery = _context.Faturamento.AsNoTracking();

            var listagemFaturamentosAtendimento = faturamentoBase.AtendimentoId > 0
                ? await faturamentosQuery
                    .Where(x => x.AtendimentoId == faturamentoBase.AtendimentoId && x.Status != "C")
                    .OrderBy(x => x.FaturamentoId)
                    .Select(f => new SimulacaoFaturamentoDTO
                    {
                        FaturamentoId = f.FaturamentoId,
                        Status = f.Status,
                        ValorFaturado = f.ValorFaturado,
                        HoraDiaria = f.HoraDiaria,
                        MaximoDiariasParaCobranca = f.MaximoDiariasParaCobranca,
                        MaximoDiasVencimento = f.MaximoDiasVencimento,
                        DataCalculo = f.DataCalculo,
                        DataVencimento = f.DataVencimento,
                        DataPagamento = f.DataPagamento,
                        FlagUsarHoraDiaria = f.FlagUsarHoraDiaria,
                        FlagLimitacaoJudicial = f.FlagLimitacaoJudicial,
                        FlagClienteRealizaFaturamentoArrecadacao = f.FlagClienteRealizaFaturamentoArrecadacao,
                        FlagCobrarDiariasDiasCorridos = f.FlagCobrarDiariasDiasCorridos,
                        FlagPermissaoDataRetroativaFaturamento = f.FlagPermissaoDataRetroativaFaturamento,
                        ListagemServico = f.ListagemFaturamentoComposicao
                            .Select(c => new SimulacaoFaturamentoComposicaoDTO
                            {
                                IdentificadorFaturamentoServicoTipoVeiculo = c.FaturamentoServicoTipoVeiculoId,
                                TipoServico = c.TipoComposicao,
                                QuantidadeServico = c.QuantidadeComposicao,
                                ValorTipoServico = c.ValorTipoComposicao,
                                TipoDesconto = c.TipoDesconto,
                                ValorDesconto = c.ValorDesconto,
                                TipoLancamento = c.TipoLancamento,
                                ValorFaturado = c.ValorFaturado
                            })
                            .ToList()
                    })
                    .ToListAsync(ct)
                : new List<SimulacaoFaturamentoDTO>();
            ResultView.IdentificadorClienteDeposito = await _context.ClienteDeposito
                .AsNoTracking()
                .Where(x => x.ClienteId == grvData.Cliente.ClienteId && x.DepositoId == grvData.Deposito.DepositoId)
                .Select(x => x.ClienteDepositoId)
                .FirstOrDefaultAsync(ct);
            if (listagemFaturamentosAtendimento.Count == 0)
            {
                var faturamentoUnico = await faturamentosQuery
                    .Where(x => x.FaturamentoId == faturamentoBase.FaturamentoId)
                    .Select(f => new SimulacaoFaturamentoDTO
                    {
                        FaturamentoId = f.FaturamentoId,
                        Status = f.Status,
                        ValorFaturado = f.ValorFaturado,
                        HoraDiaria = f.HoraDiaria,
                        MaximoDiariasParaCobranca = f.MaximoDiariasParaCobranca,
                        MaximoDiasVencimento = f.MaximoDiasVencimento,
                        DataCalculo = f.DataCalculo,
                        DataVencimento = f.DataVencimento,
                        DataPagamento = f.DataPagamento,
                        FlagUsarHoraDiaria = f.FlagUsarHoraDiaria,
                        FlagLimitacaoJudicial = f.FlagLimitacaoJudicial,
                        FlagClienteRealizaFaturamentoArrecadacao = f.FlagClienteRealizaFaturamentoArrecadacao,
                        FlagCobrarDiariasDiasCorridos = f.FlagCobrarDiariasDiasCorridos,
                        FlagPermissaoDataRetroativaFaturamento = f.FlagPermissaoDataRetroativaFaturamento,
                        ListagemServico = f.ListagemFaturamentoComposicao
                            .Select(c => new SimulacaoFaturamentoComposicaoDTO
                            {
                                IdentificadorFaturamentoServicoTipoVeiculo = c.FaturamentoServicoTipoVeiculoId,
                                TipoServico = c.TipoComposicao,
                                QuantidadeServico = c.QuantidadeComposicao,
                                ValorTipoServico = c.ValorTipoComposicao,
                                TipoDesconto = c.TipoDesconto,
                                ValorDesconto = c.ValorDesconto,
                                TipoLancamento = c.TipoLancamento,
                                ValorFaturado = c.ValorFaturado
                            })
                            .ToList()
                    })
                    .FirstOrDefaultAsync(ct);

                if (faturamentoUnico != null)
                {
                    listagemFaturamentosAtendimento.Add(faturamentoUnico);
                }
            }

            var idsServicosTipoVeiculo = listagemFaturamentosAtendimento
                .SelectMany(f => f.ListagemServico ?? Enumerable.Empty<SimulacaoFaturamentoComposicaoDTO>())
                .Select(s => s.IdentificadorFaturamentoServicoTipoVeiculo)
                .Where(id => id.HasValue && id.Value > 0)
                .Select(id => id.Value)
                .Distinct()
                .ToList();

            int? grvId = grvData?.GrvId;

            var servicosTipoVeiculoMap = idsServicosTipoVeiculo.Count > 0
                ? await _context.FaturamentoServicoTipoVeiculo
                    .Where(x => idsServicosTipoVeiculo.Contains(x.FaturamentoServicoTipoVeiculoId))
                    .Select(x => new
                    {
                        x.FaturamentoServicoTipoVeiculoId,
                        x.FaturamentoServicoAssociadoId,
                        NomeServico = x.FaturamentoServicoAssociado != null
                            ? x.FaturamentoServicoAssociado.Descricao
                            : null,
                        DataVigenciaInicial = x.FaturamentoServicoAssociado != null
                            ? x.FaturamentoServicoAssociado.DataVigenciaInicial
                            : (DateTime?)null,
                        DataVigenciaFinal = x.FaturamentoServicoAssociado != null
                            ? x.FaturamentoServicoAssociado.DataVigenciaFinal
                            : null,
                        FlagServicoObrigatorio = (x.FaturamentoServicoAssociado != null &&
                                                  x.FaturamentoServicoAssociado.FlagServicoObrigatorio == "S") ||
                                                 (x.FaturamentoServicoAssociado != null &&
                                                  x.FaturamentoServicoAssociado.FaturamentoServicoTipo != null &&
                                                  x.FaturamentoServicoAssociado.FaturamentoServicoTipo
                                                      .FlagServicoObrigatorio == "S")
                            ? "S"
                            : "N",
                        ServicoGrv = grvId.HasValue
                            ? x.FaturamentoServicosGrvs
                                .Where(g => g.GrvId == grvId.Value)
                                .Select(g => new { g.FaturamentoServicoGrvId, g.TempoTrabalhado })
                                .FirstOrDefault()
                            : null
                    })
                    .AsNoTracking()
                    .ToDictionaryAsync(x => x.FaturamentoServicoTipoVeiculoId, cancellationToken: ct)
                : new();

            List<TabelaGenericaModel> listagemTipoCobranca = await new TabelaGenericaService(_context)
                .ListAsync("FAT_TIPO_COBRANCA");

            foreach (var faturamentoDto in listagemFaturamentosAtendimento)
            {
                if (faturamentoDto.ListagemServico == null) continue;

                foreach (var servico in faturamentoDto.ListagemServico)
                {
                    if (servico.IdentificadorFaturamentoServicoTipoVeiculo.HasValue &&
                        servicosTipoVeiculoMap.TryGetValue(servico.IdentificadorFaturamentoServicoTipoVeiculo.Value,
                            out var servicoInfo))
                    {
                        servico.IdentificadorServicoGrv = servicoInfo.ServicoGrv?.FaturamentoServicoGrvId;
                        servico.TempoTrabalhado = servicoInfo.ServicoGrv?.TempoTrabalhado;
                        servico.IdentificadorFaturamentoServicoAssociado = servicoInfo.FaturamentoServicoAssociadoId;
                        servico.NomeServico = servicoInfo.NomeServico;
                        if (servicoInfo.DataVigenciaInicial.HasValue)
                        {
                            servico.DataVigenciaInicial = servicoInfo.DataVigenciaInicial.Value;
                        }

                        servico.DataVigenciaFinal = servicoInfo.DataVigenciaFinal;
                        servico.FlagServicoObrigatorio = servicoInfo.FlagServicoObrigatorio;
                    }

                    if (servico.TipoServico == TipoCobrancaFaturamentoEnum.Horas || servico.TipoServico == "H")
                    {
                        servico.QuantidadeServico = null;
                    }

                    servico.DescricaoTipoServico = listagemTipoCobranca
                        .FirstOrDefault(x => x.ValorCadastro == servico.TipoServico)?.Descricao;
                }
            }

            ResultView.Faturamentos = listagemFaturamentosAtendimento;
            ResultView.IdentificadorFaturamento = faturamentoBase.FaturamentoId;
            if (grvId.HasValue)
            {
                var notas = await _context.Nfe
                    .Where(x =>
                        x.GrvId == grvId.Value &&
                        !_context.Nfe.Any(sb =>
                            sb.GrvId == x.GrvId &&
                            sb.NfeComplementarId == x.NfeId))
                    .Select(model => new
                    {
                        model.NfeId,
                        model.IdentificadorNota,
                        model.NumeroNotaFiscal,
                        model.Status,
                        model.StatusNfe,
                        model.Url,
                        model.DataEmissao,
                        Composicoes = model.NfeFaturamentoComposicao
                            .Select(nfc => new
                            {
                                Valor = nfc.FaturamentoComposicao != null
                                    ? (decimal?)nfc.FaturamentoComposicao.ValorComposicao
                                    : null,

                                Servico = nfc.FaturamentoComposicao != null &&
                                          nfc.FaturamentoComposicao.FaturamentoServicoTipoVeiculo != null &&
                                          nfc.FaturamentoComposicao.FaturamentoServicoTipoVeiculo
                                              .FaturamentoServicoAssociado != null
                                    ? nfc.FaturamentoComposicao
                                        .FaturamentoServicoTipoVeiculo
                                        .FaturamentoServicoAssociado
                                        .Descricao
                                    : null
                            })
                            .ToList()
                    })
                    .AsNoTracking()
                    .ToListAsync(cancellationToken: ct);

                if (notas.Count > 0)
                {
                    var notasDto = new List<NFERetornoFaturamentoDTO>();

                    var nfeIdentificadoresComErro = notas
                        .Where(x => x.Status == "E")
                        .Select(x => x.IdentificadorNota)
                        .Distinct()
                        .ToList();

                    var erroPorIdentificadorNota =
                        new Dictionary<int, (string Status, string MensagemErro, string CorrecaoErro)>();
                    if (nfeIdentificadoresComErro.Count > 0)
                    {
                        var errosNfe = await _context.NfeWsErros
                            .Where(x =>
                                x.GrvId == grvId.Value &&
                                x.IdentificadorNota != null &&
                                nfeIdentificadoresComErro.Contains(x.IdentificadorNota.ToString()))
                            .Select(x => new
                            {
                                x.IdentificadorNota,
                                x.Status,
                                x.MensagemErro,
                                x.CorrecaoErro,
                                x.DataHoraCadastro
                            })
                            .AsNoTracking()
                            .ToListAsync(cancellationToken: ct);

                        erroPorIdentificadorNota = errosNfe
                            .Where(x => x.IdentificadorNota.HasValue)
                            .GroupBy(x => x.IdentificadorNota.Value)
                            .ToDictionary(
                                g => g.Key,
                                g =>
                                {
                                    var last = g.OrderByDescending(x => x.DataHoraCadastro).First();
                                    return (last.Status, last.MensagemErro, last.CorrecaoErro);
                                });
                    }

                    foreach (var item in notas)
                    {
                        string statusDescricao = item.Status == "C" ? "Cadastro" :
                            item.Status == "A" ? "Aguardando Processamento" :
                            item.Status == "P" ? "Processado" :
                            item.Status == "E" ? "Erro" :
                            item.Status == "R" ? "Reprocessar" :
                            item.Status == "S" ? "Aguardando Reprocessamento" :
                            item.Status == "I" ? "Inválido" :
                            item.Status == "N" ? "Cancelado" :
                            item.Status == "M" ? "Cadastro Manual" :
                            item.Status == "T" ? "Reprocessado" : item.Status;

                        if (item.Status == "E")
                        {
                            var nfDto = new NFERetornoFaturamentoDTO
                            {
                                NfeId = item.NfeId,
                                identificadorNota = item.IdentificadorNota,
                                NumeroNotaFiscal = item.NumeroNotaFiscal,
                                StatusId = item.Status,
                                Status = statusDescricao,
                                StatusNfe = item.StatusNfe,
                                Url = item.Url,
                                DataEmissao = item.DataEmissao
                            };

                            if (int.TryParse(item.IdentificadorNota, out var idNota) &&
                                erroPorIdentificadorNota.TryGetValue(idNota, out var erro))
                            {
                                nfDto.StatusErro = erro.Status;
                                nfDto.MensagemErro = erro.MensagemErro;
                                nfDto.CorrecaoErro = erro.CorrecaoErro;
                            }

                            if (item.Composicoes != null && item.Composicoes.Any())
                            {
                                var composicoesComValor = item.Composicoes.Where(x => x.Valor.HasValue).ToList();
                                nfDto.Valor = composicoesComValor.Count > 0
                                    ? composicoesComValor.Sum(x => x.Valor.Value)
                                    : null;
                                nfDto.Servico = item.Composicoes.Count > 1
                                    ? "Vários"
                                    : item.Composicoes.FirstOrDefault()?.Servico;
                            }

                            notasDto.Add(nfDto);
                        }
                        else if (item.Composicoes != null && item.Composicoes.Any())
                        {
                            foreach (var composicao in item.Composicoes)
                            {
                                var nfDto = new NFERetornoFaturamentoDTO
                                {
                                    NfeId = item.NfeId,
                                    identificadorNota = item.IdentificadorNota,
                                    NumeroNotaFiscal = item.NumeroNotaFiscal,
                                    StatusId = item.Status,
                                    Status = statusDescricao,
                                    StatusNfe = item.StatusNfe,
                                    Url = item.Url,
                                    DataEmissao = item.DataEmissao,
                                    Valor = composicao.Valor,
                                    Servico = composicao.Servico
                                };

                                notasDto.Add(nfDto);
                            }
                        }
                        else
                        {
                            notasDto.Add(new NFERetornoFaturamentoDTO
                            {
                                NfeId = item.NfeId,
                                identificadorNota = item.IdentificadorNota,
                                NumeroNotaFiscal = item.NumeroNotaFiscal,
                                StatusId = item.Status,
                                Status = statusDescricao,
                                StatusNfe = item.StatusNfe,
                                Url = item.Url,
                                DataEmissao = item.DataEmissao
                            });
                        }
                    }

                    ResultView.NotaFiscal = notasDto;
                }
                else
                {
                    ResultView.NotaFiscal = new List<NFERetornoFaturamentoDTO>();
                }
            }
            else
            {
                ResultView.NotaFiscal = new List<NFERetornoFaturamentoDTO>();
            }

            var liberacaoEspecial = await _context.LiberacaoEspecial
                .Where(x => x.IdFaturamento == identificadorFaturamento)
                .Select(x => new LiberacaoEspecialDTO
                {
                    IdLiberacaoEspecialTipo = x.IdLiberacaoEspecialTipo,
                    NumeroDocumento = x.NumeroDocumento,
                    TipoDocumento = x.TipoDocumento,
                    NumeroProcesso = x.NumeroProcesso,
                    OrgaoEmissor = x.OrgaoEmissor,
                    PortadorNome = x.PortadorNome,
                    PortadorCargo = x.PortadorCargo,
                    PortadorMatricula = x.PortadorMatricula,
                    SignatarioNomeDocumento = x.SignatarioNomeDocumento,
                    SignatarioMatricula = x.SignatarioMatricula,
                    SignatarioTitulo = x.SignatarioTitulo,
                    DataEmissaoDocumento = x.DataEmissaoDocumento,
                    Valor = faturamentoBase.ValorPagamento
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);

            ResultView.LiberacaoEspecial = liberacaoEspecial;


            EnderecoService endereco = new();

            if (grvData?.Cliente != null)
            {
                ResultView.Cliente = new SimulacaoClienteDTO
                {
                    IdentificadorCliente = grvData.Cliente.ClienteId,
                    Nome = grvData.Cliente.Nome,
                    Endereco = endereco.FormatarEndereco(
                        grvData.Cliente.TipoLogradouro,
                        grvData.Cliente.Logradouro,
                        grvData.Cliente.NumeroEndereco,
                        grvData.Cliente.ComplementoEndereco,
                        grvData.Cliente.Bairro,
                        grvData.Cliente.Municipio,
                        grvData.Cliente.UF),
                    EmitirNota = grvData.Cliente.FlagEmissaoNotaFiscal == "S"
                };
            }
            else
            {
                ResultView.Cliente = null;
            }

            if (grvData?.Deposito != null)
            {
                ResultView.Deposito = new SimulacaoDepositoDTO
                {
                    IdentificadorDeposito = grvData.Deposito.DepositoId,
                    Nome = grvData.Deposito.Nome,
                    Telefone = grvData.Deposito.TelefoneMob,
                    Endereco = endereco.FormatarEndereco(
                        grvData.Deposito.TipoLogradouro,
                        grvData.Deposito.Logradouro,
                        grvData.Deposito.NumeroEndereco,
                        grvData.Deposito.ComplementoEndereco,
                        grvData.Deposito.Bairro,
                        grvData.Deposito.Municipio,
                        grvData.Deposito.UF)
                };
            }
            else
            {
                ResultView.Deposito = null;
            }

            ResultView.IdentificadorProcesso = grvData?.GrvId;
            ResultView.NumeroProcesso = grvData?.NumeroProcesso;
            ResultView.CodigoAlvaraDeLiberacao = grvData?.CodigoAlvaraDeLiberacao;
            ResultView.CodigoIdentificacaoCliente = grvData?.CodigoIdentificacaoCliente;
            ResultView.DataHoraRemocao = grvData?.DataHoraRemocao;
            ResultView.DataHoraGuarda = grvData?.DataHoraGuarda;
            ResultView.IdentificadorAtendimento = atendimentoDTO?.IdentificadorAtendimento;
            ResultView.StatusOperacaoId = grvData?.StatusOperacaoId;
            ResultView.StatusOperacaoDescricao = grvData?.StatusOperacaoDescricao;
            ResultView.FlagObjetoApreendido = grvData?.FlagObjetoApreendido;
            ResultView.DescricaoObjeto = grvData?.DescricaoObjeto;
            ResultView.TipoMeioCobrancaId = faturamentoBase.TipoMeioCobrancaId;
            ResultView.Atendimento = atendimentoDTO;
            ResultView.Veiculo = grvData != null ? await ObterVeiculoDTOAsync(grvData.Veiculo) : null;
            ResultView.Mensagem = MensagemViewHelper.SetOk();

            return ResultView;
        }

        public async Task<FaturamentoConsultaDTO> ConsultarFaturamentoAsync(int? identificadorFaturamento,
            int identificadorUsuario, CancellationToken ct, int? identificadorProcesso = null)
        {
            if (identificadorFaturamento.HasValue && identificadorFaturamento.Value > 0)
            {
                return await ConsultarPorFaturamentoAsync(identificadorFaturamento.Value, identificadorUsuario, ct);
            }

            if (identificadorProcesso.HasValue && identificadorProcesso.Value > 0)
            {
                return await ConsultarPorProcessoAsync(identificadorProcesso.Value, identificadorUsuario, ct);
            }

            FaturamentoConsultaDTO erroResult = new();
            erroResult.Mensagem = MensagemViewHelper.SetBadRequest(new List<string>
                { MensagemPadraoEnum.IdentificadorFaturamentoInvalido });
            return erroResult;
        }

        // public async Task<FaturamentoConsultaDTO> ReprocessarFaturamentoAsync(int identificadorFaturamento, int identificadorUsuario, CancellationToken ct)
        // {
        //     FaturamentoConsultaDTO ResultView = new();
        //
        //     var faturamentoAtual = await _context.Faturamento
        //         .Include(x => x.Atendimento)
        //         .ThenInclude(x => x.Grv)
        //         .ThenInclude(x => x.TipoVeiculo)
        //         .Include(x => x.Atendimento)
        //         .ThenInclude(x => x.Grv)
        //         .ThenInclude(x => x.StatusOperacao)
        //         .FirstOrDefaultAsync(x => x.FaturamentoId == identificadorFaturamento, cancellationToken: ct);
        //
        //     if (faturamentoAtual == null)
        //     {
        //         ResultView.Mensagem = MensagemViewHelper.SetNotFound("Faturamento não encontrado");
        //         return ResultView;
        //     }
        //
        //     if (faturamentoAtual.Status == "P")
        //     {
        //         ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Não é possível reprocessar um faturamento que já foi pago.");
        //         return ResultView;
        //     }
        //
        //     var grv = faturamentoAtual.Atendimento?.Grv;
        //
        //     if (grv == null)
        //     {
        //         ResultView.Mensagem = MensagemViewHelper.SetNotFound("GRV do faturamento não encontrado");
        //         return ResultView;
        //     }
        //
        //     DateTime dataHoraDeposito = new DepositoService(_context).GetDataHoraPorDeposito(grv.DepositoId);
        //
        //     CalculoFaturamentoParametroModel parametrosCalculo = new()
        //     {
        //         DataHoraInicialParaCalculo = grv.DataHoraGuarda!.Value,
        //         DataHoraFinalParaCalculo = dataHoraDeposito != DateTime.MinValue ? dataHoraDeposito : DateTime.Now,
        //         DataHoraPorDeposito = dataHoraDeposito,
        //         FaturarSemGrv = false,
        //         IsSimulacao = false,
        //         IsComboio = false,
        //         StatusOperacaoId = grv.StatusOperacaoId,
        //         IsLeilaoStatus = new[] { "1", "3", "7" }.Contains(grv.StatusOperacaoId),
        //         FaturamentoProdutoId = grv.FaturamentoProdutoId,
        //         GrvId = grv.GrvId,
        //         NumeroFormularioGrv = grv.NumeroFormularioGrv,
        //         TipoVeiculoId = grv.TipoVeiculoId,
        //         TipoMeioCobrancaId = faturamentoAtual.TipoMeioCobrancaId,
        //         ClienteDeposito = await _context.ClienteDeposito
        //             .Include(x => x.Cliente)
        //             .ThenInclude(x => x.Endereco)
        //             .Include(x => x.Deposito)
        //             .ThenInclude(x => x.Endereco)
        //             .AsNoTracking()
        //             .FirstOrDefaultAsync(x => x.ClienteId == grv.ClienteId && x.DepositoId == grv.DepositoId, cancellationToken: ct)
        //     };
        //
        //     FaturamentoModel novoFaturamento = Faturar(parametrosCalculo, out var  calculoDiarias);
        //     novoFaturamento.UsuarioCadastroId = identificadorUsuario;
        //
        //     _context.Faturamento.Add(novoFaturamento);
        //     await _context.SaveChangesAsync(ct);
        //
        //     return await ConsultarFaturamentoAsync(novoFaturamento.FaturamentoId, identificadorUsuario, ct);
        // }

        private async Task<MensagemDTO> CreateFaturamentoCartao(FaturamentoModel faturamento,
            List<PagamentoParameterCartao> cartoes, CancellationToken ct)
        {
            try
            {
                #region Validações dos parâmetros

                if (cartoes == null || !cartoes.Any())
                {
                    return MensagemViewHelper.SetBadRequest("Pelo menos um cartão é obrigatório");
                }

                bool possuiCartoesExistentes =
                    await _context.FaturamentoCodigoAutorizacaoCartao.AnyAsync(x =>
                        x.FaturamentoId == faturamento.FaturamentoId, ct);

                if (possuiCartoesExistentes)
                    return MensagemViewHelper.SetBadRequest("Este faturamento á possui cartôes registrados");

                var cartoesDuplicados = cartoes
                    .GroupBy(x => x.NumeroCartao)
                    .Where(x => !string.IsNullOrWhiteSpace(x.Key) && x.Count() > 1)
                    .Select(x => x.Key)
                    .ToList();
                if (cartoesDuplicados.Any())
                    return MensagemViewHelper.SetBadRequest(
                        $"Existem cartões duplicados com o número: {string.Join(", ", cartoesDuplicados)}");

                #endregion Validações dos parâmetros

                if (cartoes.Count == 1)
                {
                    var cartao = cartoes.First();

                    await _context.FaturamentoCodigoAutorizacaoCartao.AddAsync(
                        new FaturamentoCodigoAutorizacaoCartaoModel()
                        {
                            CartaoId = cartao.Bandeira,
                            CodigoAutorizacaoCartao = cartao.CodigoAutorizacao,
                            NumeroCartao = cartao.NumeroCartao,
                            FaturamentoId = faturamento.FaturamentoId,
                            Valor = faturamento.ValorFaturado
                        }, ct);
                }
                else
                {
                    var cartoesComValor = cartoes.Where(c => c.Valor.HasValue && c.Valor.Value > 0).ToList();
                    var cartoesSemValor = cartoes.Where(c => !c.Valor.HasValue && c.Valor.Value <= 0).ToList();

                    decimal valorTotalCartoes = cartoesComValor.Sum(c => c.Valor.Value);
                    decimal valorRestante = faturamento.ValorFaturado - valorTotalCartoes;


                    if (valorTotalCartoes > faturamento.ValorFaturado)
                        return MensagemViewHelper.SetBadRequest(
                            $"O valor total dos cartões ({valorTotalCartoes:C}) excede o valor do faturamento ({faturamento.ValorFaturado:C})");

                    if (cartoesComValor.Count == cartoes.Count && valorTotalCartoes < faturamento.ValorFaturado)
                        return MensagemViewHelper.SetBadRequest(
                            $"O valor total dos cartões ({valorTotalCartoes:C}) é menor que o valor do faturamento ({faturamento.ValorFaturado:C})");

                    if (cartoesSemValor.Any())
                        return MensagemViewHelper.SetBadRequest(
                            $"O cartão ({cartoesSemValor.Where(x => x.Valor == 0)} precisa ter um valor )"
                        );

                    var cartoesParaAdicionar = cartoes.Select(cartao => new FaturamentoCodigoAutorizacaoCartaoModel
                    {
                        CartaoId = cartao.Bandeira,
                        CodigoAutorizacaoCartao = cartao.CodigoAutorizacao,
                        NumeroCartao = cartao.NumeroCartao,
                        FaturamentoId = faturamento.FaturamentoId,
                        Valor = cartao.Valor.Value
                    }).ToList();

                    if (cartoesParaAdicionar.Any())
                    {
                        decimal somaValores = cartoesParaAdicionar.Sum(x => x.Valor);
                        decimal diferenca = faturamento.ValorFaturado - somaValores;

                        if (Math.Abs(diferenca) > 0.01m)
                        {
                            if (diferenca > 0)
                                return MensagemViewHelper.SetBadRequest(
                                    $"O valor total dos cartões ({somaValores:C}) é menor que o valor do faturamento ({faturamento.ValorFaturado:C}). Faltam {diferenca:C}");
                            else
                                return MensagemViewHelper.SetBadRequest(
                                    $"O valor total dos cartões ({somaValores:C}) excede o valor do faturamento ({faturamento.ValorFaturado:C}). Diferença de {Math.Abs(diferenca):C}");
                        }
                    }

                    await _context.FaturamentoCodigoAutorizacaoCartao.AddRangeAsync(cartoesParaAdicionar, ct);
                }

                await _context.SaveChangesAsync(ct);

                string mensagem = cartoes.Count == 1
                    ? "Faturamento do cartão registrado com sucesso"
                    : $"Faturamento de {cartoes.Count} cartões registrados com sucesso";

                return MensagemViewHelper.SetOk(mensagem);
            }
            catch (Exception ex)
            {
                return MensagemViewHelper.SetBadRequest("Erro ao registrar faturamento do cartão");
            }
        }

        public async Task<MensagemDTO> GerarFaturamentoAdicionalAsync(
            int identificadorProcesso,
            int identificadorUsuario,
            int? identificadorSaidaReparo = null,
            CancellationToken ct = default)
        {
            try
            {
                GrvModel grv = await _context.Grv
                    .Include(x => x.Atendimento)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.GrvId == identificadorProcesso, ct);

                if (grv == null)
                {
                    return MensagemViewHelper.SetNotFound("Processo (GRV) não encontrado.");
                }

                AtendimentoSaidaParaReparoModel saidaReparo = null;
                if (identificadorSaidaReparo.HasValue && identificadorSaidaReparo.Value > 0)
                {
                    saidaReparo = await _context.SaidaReparo
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == identificadorSaidaReparo.Value, ct);
                }

                FaturamentoModel ultimoFaturamento = await _context.Faturamento
                    .AsNoTracking()
                    .Where(x => x.AtendimentoId == grv.Atendimento.AtendimentoId && x.Status != "C")
                    .OrderByDescending(x => x.DataCadastro)
                    .FirstOrDefaultAsync(ct);

                if (ultimoFaturamento == null)
                {
                    return MensagemViewHelper.SetBadRequest(
                        "Nenhum faturamento anterior encontrado para a geração do faturamento adicional.");
                }

                DateTime dataInicialCalculo;
                if (saidaReparo != null)
                {
                    dataInicialCalculo = saidaReparo.DataSaida.AddDays(1);
                }
                else
                {
                    dataInicialCalculo = ultimoFaturamento.DataPagamento.Value.AddDays(1);
                }

                DateTime DataHoraPorDeposito = new DepositoService(_context)
                    .GetDataHoraPorDeposito(grv.DepositoId);
                CalculoFaturamentoParametroModel parametrosCalculo = new()
                {
                    DataHoraInicialParaCalculo = dataInicialCalculo,
                    DataHoraFinalParaCalculo =
                        DataHoraPorDeposito != DateTime.MinValue ? DataHoraPorDeposito : DateTime.Now,
                    DataHoraPorDeposito = DataHoraPorDeposito,
                    FaturarSemGrv = false,
                    IsSimulacao = false,
                    IsComboio = false,
                    StatusOperacaoId = grv.StatusOperacaoId,
                    IsLeilaoStatus = new[] { "1", "3", "7" }.Contains(grv.StatusOperacaoId),
                    FaturamentoProdutoId = grv.FaturamentoProdutoId,
                    GrvId = grv.GrvId,
                    FaturamentoAdicional = true,
                    NumeroFormularioGrv = grv.NumeroFormularioGrv,
                    TipoVeiculoId = grv.TipoVeiculoId,
                    TipoMeioCobrancaId = ultimoFaturamento.TipoMeioCobrancaId,
                    ClienteDeposito = await _context.ClienteDeposito
                        .Include(x => x.Cliente)
                        .ThenInclude(x => x.Endereco)
                        .Include(x => x.Deposito)
                        .ThenInclude(x => x.Endereco)
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            x => x.ClienteId == grv.ClienteId && x.DepositoId == grv.DepositoId,
                            cancellationToken: ct)
                };

                (FaturamentoModel faturamentoAdicional, _) = await FaturarAsync(parametrosCalculo, ct);
                faturamentoAdicional.UsuarioCadastroId = identificadorUsuario;

                await _context.Faturamento.AddAsync(faturamentoAdicional, ct);
                await _context.SaveChangesAsync(ct);
                return MensagemViewHelper.SetCreateSuccess("Faturamento adicional gerado com sucesso");
            }
            catch (Exception ex)
            {
                return MensagemViewHelper.SetInternalServerError($"Erro ao gerar faturamento adiciona");
            }
        }
    }
}