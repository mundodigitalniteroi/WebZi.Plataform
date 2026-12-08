using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Transalvador;
using WebZi.Plataform.Domain.DTO.Banco;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Banco;
using WebZi.Plataform.Domain.Models.Faturamento;
using WebZi.Plataform.Domain.ViewModel.Transalvador.DAT.Gerar;
using Z.EntityFramework.Plus;

namespace WebZi.Plataform.Data.Services.Banco.DAT;

public class DATService
{
    private readonly AppDbContext _context;
    private readonly IServiceProvider _provider;

    public DATService(AppDbContext context)
    {
        _context = context;
    }

    public DATService(AppDbContext context, IServiceProvider provider)
    {
        _context = context;
        _provider = provider;
    }

    public async Task<DATDTO> GerarAsync(int faturamentoId, CancellationToken ct = default)
    {
        try
        {
            DATDTO ResultView = new();

            var faturamento = await _context.Faturamento
                .AsTracking()
                .Where(x => x.FaturamentoId == faturamentoId && x.Status != "C")
                .OrderBy(x => x.DataCadastro)
                .Select(x => new
                {
                    x.FaturamentoId,
                    x.AtendimentoId,
                    x.ValorFaturado,
                    x.DataVencimento,
                    x.UsuarioCadastroId,
                    NumeroProcesso = x.Atendimento.Grv.NumeroFormularioGrv,
                    x.Atendimento.ResponsavelNome,
                    x.Atendimento.ResponsavelDocumento,
                    x.Atendimento.NotaFiscalEmail,
                    x.Atendimento.Grv.IdEntradaTransalvador,
                    ReceitaId = x.Atendimento.Grv.Deposito.ClientesDepositos
                        .Where(cd => cd.ClienteId == x.Atendimento.Grv.ClienteId && cd.FlagAtivo == "S")
                        .Select(cd => cd.SistemaExternoId)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync(ct);
            if (faturamento == null)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetNotFound("Faturamento não encontrado.");
                return ResultView;
            }

            if (faturamento.IdEntradaTransalvador == null)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest(
                        "O veículo não possui o ID de entrada na Transalvador.");
                return ResultView;
            }

            var parsed = int.TryParse(faturamento.ReceitaId, out var receitaId);
            if (!parsed)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest(
                        "Erro ao tentar tratar Identificador Sistema Externo.");
                return ResultView;
            }
            string? dataVencimento = null;
            if (faturamento.DataVencimento > DateTime.MinValue)
            {
                DateTime dataAjustada = faturamento.DataVencimento.Date >= DateTime.Today
                    ? faturamento.DataVencimento.Date
                    : DateTime.Today;

                dataVencimento = dataAjustada.ToString("yyyy-MM-dd");
            }

            GerarDATParameters parameters = new()
            {
                IdVpa = faturamento.IdEntradaTransalvador.Value.ToString(),
                NomeRequerente = faturamento.ResponsavelNome,
                Cpf = faturamento.ResponsavelDocumento,
                Email = string.IsNullOrWhiteSpace(faturamento.NotaFiscalEmail) ? null : faturamento.NotaFiscalEmail,
                Valor = faturamento.ValorFaturado,
                ReceitaId = receitaId,
                DataVencimento = dataVencimento,
            };
            var result = await _provider.GetRequiredService<TransalvadorService>().GerarDATAsync(parameters, ct);

            if (result.Mensagem.HtmlStatusCode is HtmlStatusCodeEnum.Ok or HtmlStatusCodeEnum.Created)
            {
                await CancelAsync(faturamento.FaturamentoId, ct);

                await _context.Faturamento
                    .Where(x => x.FaturamentoId == faturamento.FaturamentoId)
                    .UpdateAsync(x => new FaturamentoModel()
                    {
                        NumeroDocumentoDat = result.NumeroDocumentoDat,
                        DataAlteracao = DateTime.Now
                    }, ct);

                result.IdentificadorAtendimento = faturamento.AtendimentoId;
                result.IdentificadorFaturamento = faturamento.FaturamentoId;
                result.NumeroProcesso = faturamento.NumeroProcesso;

                var faturamentoDat = MapToModel(result, faturamento.FaturamentoId, faturamento.UsuarioCadastroId, segundaVia: false);
                await _context.FaturamentoDat.AddAsync(faturamentoDat, ct);
                await _context.SaveChangesAsync(ct);
            }

            return result;
        }
        catch (Exception ex)
        {
            ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
            if (errorLogger != null)
            {
                await errorLogger.LogExceptionAsync(
                    $"{nameof(DATService)}.{nameof(GerarAsync)}", null,
                    ex);
            }
            return new DATDTO
            {
                Mensagem = MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao)
            };
        }
    }

    public async Task<DATDTO> ConsultarAsync(int faturamentoId, CancellationToken ct = default)
    {
        DATDTO ResultView = new();

        if (faturamentoId <= 0)
        {
            ResultView.Mensagem =
                MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorFaturamentoInvalido);
            return ResultView;
        }

        FaturamentoModel faturamento = await _context.Faturamento
            .Include(x => x.ListagemDat.Where(d => d.Status != "C"))
            .Include(x => x.TipoMeioCobranca)
            .Include(x => x.Atendimento)
            .ThenInclude(x => x.Grv)
            .OrderByDescending(x => x.DataCadastro)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.FaturamentoId == faturamentoId, ct);

        if (faturamento == null)
        {
            ResultView.Mensagem =
                MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamento);
            return ResultView;
        }

        if (faturamento.TipoMeioCobranca.Alias != TipoMeioCobrancaAliasEnum.Dat)
        {
            ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                $"Esse Faturamento está cadastrado em outra Forma de Pagamento: {faturamento.TipoMeioCobranca.Descricao}");
            return ResultView;
        }
        else if (faturamento.Status == "C")
        {
            ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Esse Faturamento foi cancelado");
            return ResultView;
        }

        FaturamentoDatModel faturamentoDat = faturamento.ListagemDat?
            .OrderByDescending(x => x.FaturamentoDatId)
            .FirstOrDefault();

        if (faturamentoDat == null)
        {
            if (faturamento.Status != "P")
            {
                return await GerarAsync(faturamentoId, ct);
            }

            ResultView.Mensagem = MensagemViewHelper.SetNotFound("DAT não encontrado");
            return ResultView;
        }

        return MapToDto(faturamentoDat, faturamento.AtendimentoId);
    }

    public async Task CancelAsync(int faturamentoId, CancellationToken ct = default)
    {
        List<FaturamentoDatModel> result = await _context.FaturamentoDat
            .Where(x => x.FaturamentoId == faturamentoId
                        && x.Status == "N")
            .OrderByDescending(x => x.DataDocumento)
            .ToListAsync(ct);

        if (result?.Count > 0)
        {
            foreach (FaturamentoDatModel faturamentoDat in result)
            {
                faturamentoDat.Status = "C";
                _context.FaturamentoDat.Update(faturamentoDat);
            }

            await _context.SaveChangesAsync(ct);
        }
    }

    public async Task<DATDTO> EmitirSegundaViaAsync(int faturamentoId, CancellationToken ct = default)
    {
        try
        {
            DATDTO ResultView = new();

            var faturamento = await _context.Faturamento
                .AsNoTracking()
                .Where(x => x.FaturamentoId == faturamentoId && x.Status != "C")
                .OrderByDescending(x => x.DataCadastro)
                .Select(x => new
                {
                    x.AtendimentoId,
                    x.FaturamentoId,
                    x.UsuarioCadastroId,
                    x.NumeroDocumentoDat,
                    NumeroProcesso = x.Atendimento.Grv.NumeroFormularioGrv,
                })
                .FirstOrDefaultAsync(ct);

            if (faturamento == null)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetNotFound("Faturamento não encontrado.");
                return ResultView;
            }

            if (string.IsNullOrEmpty(faturamento.NumeroDocumentoDat))
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest("O faturamento não possui número de documento DAT para emitir segunda via.");
                return ResultView;
            }

            var result = await _provider.GetRequiredService<TransalvadorService>()
                .EmitirSegundaViaAsync(faturamento.NumeroDocumentoDat, ct);
            DateTime.TryParse(result.DataVencimento, out var dataVencimento);
            if (result.Mensagem.HtmlStatusCode is HtmlStatusCodeEnum.Ok or HtmlStatusCodeEnum.Created)
            {
                await CancelAsync(faturamento.FaturamentoId, ct);

                if (!string.IsNullOrWhiteSpace(result.NumeroDocumentoDat))
                {
                    await _context.Faturamento
                        .Where(x => x.FaturamentoId == faturamento.FaturamentoId)
                        .UpdateAsync(x => new FaturamentoModel()
                        {
                            DataVencimento = dataVencimento,
                            DataAlteracao = DateTime.Now
                        }, ct);
                }

                result.IdentificadorAtendimento = faturamento.AtendimentoId;
                result.IdentificadorFaturamento = faturamento.FaturamentoId;
                result.NumeroProcesso = faturamento.NumeroProcesso;

                var faturamentoDat = MapToModel(result, faturamento.FaturamentoId, faturamento.UsuarioCadastroId, segundaVia: true);
                await _context.FaturamentoDat.AddAsync(faturamentoDat, ct);
                await _context.SaveChangesAsync(ct);
            }

            return result;
        }
        catch (Exception ex)
        {
            ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
            if (errorLogger != null)
            {
                await errorLogger.LogExceptionAsync(
                    $"{nameof(DATService)}.{nameof(EmitirSegundaViaAsync)}", null,
                    ex);
            }
            return new DATDTO
            {
                Mensagem = MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao)
            };
        }
    }

    private static FaturamentoDatModel MapToModel(DATDTO dto, int faturamentoId, int usuarioCadastroId, bool segundaVia)
    {
        return new FaturamentoDatModel
        {
            FaturamentoId = faturamentoId,
            UsuarioCadastroId = usuarioCadastroId,
            SegundaVia = segundaVia,
            Status = "N",
            TituloDocumento = dto.TituloDocumento,
            NumeroDocumentoDat = dto.NumeroDocumentoDat,
            NumeroProcesso = dto.NumeroProcesso,
            DataDocumento = dto.DataDocumento,
            DataVencimento = dto.DataVencimento,
            Referencia = dto.Referencia,
            TipoSaldo = dto.TipoSaldo,
            PdfUrl = dto.PdfUrl,
            CedenteRazaoSocial = dto.CedenteRazaoSocial,
            CedenteSigla = dto.CedenteSigla,
            CedenteCnpj = dto.CedenteCnpj,
            SacadoNome = dto.SacadoNome,
            SacadoCpfCnpj = dto.SacadoCpfCnpj,
            SacadoEndereco = dto.SacadoEndereco,
            SacadoCep = dto.SacadoCep,
            SacadoCidade = dto.SacadoCidade,
            SacadoUf = dto.SacadoUf,
            ServicoCodigo = dto.ServicoCodigo,
            ServicoDescricao = dto.ServicoDescricao,
            ServicoRotuloCompleto = dto.ServicoRotuloCompleto,
            PossuiIss = dto.PossuiIss,
            IssAliquotaPercentual = dto.IssAliquotaPercentual,
            IssPercentualBaseServico = dto.IssPercentualBaseServico,
            IssValorBaseServicoDesconto = dto.IssValorBaseServicoDesconto,
            IssValorRetido = dto.IssValorRetido,
            IssTextoReferencia = dto.IssTextoReferencia,
            ValorDocumento = dto.ValorDocumento,
            DescontoAbatimento = dto.DescontoAbatimento,
            OutrasDeducoes = dto.OutrasDeducoes,
            JurosMultas = dto.JurosMultas,
            OutrosAcrescimos = dto.OutrosAcrescimos,
            ValorCobrado = dto.ValorCobrado,
            LinhaDigitavel = dto.LinhaDigitavel,
            CodigoBarras = dto.CodigoBarras,
            PixCopiaECola = dto.PixCopiaECola,
            TxId = dto.TxId,
            QrCodeBase64 = dto.QrCodeBase64,
            QrCode = dto.QrCode,
            Instrucoes = dto.Instrucoes
        };
    }

    private static DATDTO MapToDto(FaturamentoDatModel model, int atendimentoId)
    {
        return new DATDTO
        {
            Mensagem = MensagemViewHelper.SetFound(),
            IdentificadorAtendimento = atendimentoId,
            IdentificadorFaturamento = model.FaturamentoId,
            TituloDocumento = model.TituloDocumento,
            NumeroDocumentoDat = model.NumeroDocumentoDat,
            NumeroProcesso = model.NumeroProcesso,
            DataDocumento = model.DataDocumento,
            DataVencimento = model.DataVencimento,
            Referencia = model.Referencia,
            TipoSaldo = model.TipoSaldo,
            PdfUrl = model.PdfUrl,
            CedenteRazaoSocial = model.CedenteRazaoSocial,
            CedenteSigla = model.CedenteSigla,
            CedenteCnpj = model.CedenteCnpj,
            SacadoNome = model.SacadoNome,
            SacadoCpfCnpj = model.SacadoCpfCnpj,
            SacadoEndereco = model.SacadoEndereco,
            SacadoCep = model.SacadoCep,
            SacadoCidade = model.SacadoCidade,
            SacadoUf = model.SacadoUf,
            ServicoCodigo = model.ServicoCodigo,
            ServicoDescricao = model.ServicoDescricao,
            ServicoRotuloCompleto = model.ServicoRotuloCompleto,
            PossuiIss = model.PossuiIss,
            IssAliquotaPercentual = model.IssAliquotaPercentual,
            IssPercentualBaseServico = model.IssPercentualBaseServico,
            IssValorBaseServicoDesconto = model.IssValorBaseServicoDesconto,
            IssValorRetido = model.IssValorRetido,
            IssTextoReferencia = model.IssTextoReferencia,
            ValorDocumento = model.ValorDocumento,
            DescontoAbatimento = model.DescontoAbatimento,
            OutrasDeducoes = model.OutrasDeducoes,
            JurosMultas = model.JurosMultas,
            OutrosAcrescimos = model.OutrosAcrescimos,
            ValorCobrado = model.ValorCobrado,
            LinhaDigitavel = model.LinhaDigitavel,
            CodigoBarras = model.CodigoBarras,
            PixCopiaECola = model.PixCopiaECola,
            TxId = model.TxId,
            QrCodeBase64 = model.QrCodeBase64,
            QrCode = model.QrCode,
            Instrucoes = model.Instrucoes
        };
    }
}