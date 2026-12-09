using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Text.RegularExpressions;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Transalvador;
using WebZi.Plataform.Domain.DTO.Banco;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Banco;
using WebZi.Plataform.Domain.Models.Faturamento;
using WebZi.Plataform.Domain.ViewModel.Transalvador.DAT.Consultar;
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

    public async Task<ConsultaDATDTO> ConsultarAsync(int faturamentoId, CancellationToken ct = default)
    {
        ConsultaDATDTO ResultView = new();
        
        if (faturamentoId <= 0)
        {
            ResultView.Mensagem =
                MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorFaturamentoInvalido);
            return ResultView;
        }
        var service = _provider.GetService<TransalvadorService>();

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
            if (faturamento.Status != "P" && string.IsNullOrEmpty(faturamento.NumeroDocumentoDat))
            {
                DATDTO gerado = await GerarAsync(faturamentoId, ct);
                return MapToConsultaDto(gerado, "A");
            }

            if (service != null && !string.IsNullOrWhiteSpace(faturamento.NumeroDocumentoDat))
            {
                try
                {
                    var statusBancarios = await service.ConsultarStatusBancarioAsync(
                        new ConsultarStatusBancarioParameters
                        {
                            NumeroDat = faturamento.NumeroDocumentoDat
                        }, ct);

                    if (statusBancarios?.Mensagem?.HtmlStatusCode == HtmlStatusCodeEnum.Ok)
                    {
                        return MapToConsultaDto(statusBancarios, faturamento);
                    }
                }
                catch
                {
                    // Não interrompe o fluxo caso haja erro na consulta bancária.
                }
            }

            ResultView.Mensagem = MensagemViewHelper.SetNotFound("DAT não encontrado");
            return ResultView;
        }



        string statusPagamento = faturamentoDat.Status ?? "A";
        string situacaoDat = null;
        string nomePagante = null;
        DateTime? dataPagamento = faturamentoDat.DataPagamento;

        try
        {
            AtualizarStatusBancarioDATDTO resultadoAtualizacao = await AtualizarStatusBancarioAsync(faturamentoId, ct);
            if (resultadoAtualizacao?.Mensagem?.HtmlStatusCode == HtmlStatusCodeEnum.Ok)
            {
                statusPagamento = resultadoAtualizacao.Status;
                situacaoDat = resultadoAtualizacao.SituacaoDat;
                nomePagante = resultadoAtualizacao.NomePagante;
                dataPagamento = resultadoAtualizacao.DataPagamento;
            }
        }
        catch
        {
            statusPagamento = "A";
        }

        return MapToConsultaDto(faturamentoDat, faturamento.AtendimentoId, statusPagamento, situacaoDat, dataPagamento, nomePagante);
    }

    public async Task<AtualizarStatusBancarioDATDTO> AtualizarStatusBancarioAsync(int faturamentoId, CancellationToken ct = default)
    {
        try
        {
            if (faturamentoId <= 0)
            {
                return new AtualizarStatusBancarioDATDTO
                {
                    Mensagem = MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorFaturamentoInvalido)
                };
            }

            FaturamentoDatModel faturamentoDat = await _context.FaturamentoDat
                .AsTracking()
                .Where(x => x.FaturamentoId == faturamentoId && x.Status != "C")
                .OrderByDescending(x => x.FaturamentoDatId)
                .FirstOrDefaultAsync(ct);

            if (faturamentoDat == null)
            {
                return new AtualizarStatusBancarioDATDTO
                {
                    Mensagem = MensagemViewHelper.SetNotFound("DAT não encontrado.")
                };
            }

            if (string.IsNullOrWhiteSpace(faturamentoDat.NumeroDocumentoDat))
            {
                return new AtualizarStatusBancarioDATDTO
                {
                    Mensagem = MensagemViewHelper.SetBadRequest("O DAT não possui número de documento para consulta bancária."),
                    DataPagamento = faturamentoDat.DataPagamento
                };
            }

            var service = _provider.GetRequiredService<TransalvadorService>();
            var statusBancarios = await service.ConsultarStatusBancarioAsync(
                new ConsultarStatusBancarioParameters
                {
                    NumeroDat = faturamentoDat.NumeroDocumentoDat
                }, ct);

            if (statusBancarios?.Mensagem?.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return new AtualizarStatusBancarioDATDTO
                {
                    Mensagem = statusBancarios?.Mensagem ??
                               MensagemViewHelper.SetBadRequest("Erro ao consultar status bancário do DAT."),
                    DataPagamento = faturamentoDat.DataPagamento
                };
            }

            bool pago = string.Equals(statusBancarios.Status?.Trim(), "PAGO", StringComparison.OrdinalIgnoreCase) ||
                        statusBancarios.DataPagamento != null;

            string novoStatus = pago ? "P" : "A";
            DateTime? novaDataPagamento = ParseDateOnly(statusBancarios.DataPagamento);

            bool houveMudanca = faturamentoDat.Status != novoStatus;

            if (houveMudanca)
            {
                faturamentoDat.Status = novoStatus;
                faturamentoDat.DataPagamento = novaDataPagamento;
                _context.FaturamentoDat.Update(faturamentoDat);
                await _context.SaveChangesAsync(ct);
            }

            return new AtualizarStatusBancarioDATDTO
            {
                Mensagem = MensagemViewHelper.SetUpdateSuccess(),
                Status = novoStatus,
                SituacaoDat = statusBancarios.Status,
                NomePagante = statusBancarios.NomeRequerente,
                DataPagamento = novaDataPagamento
            };
        }
        catch (Exception ex)
        {
            ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
            if (errorLogger != null)
            {
                await errorLogger.LogExceptionAsync(
                    $"{nameof(DATService)}.{nameof(AtualizarStatusBancarioAsync)}",
                    faturamentoId.ToString(),
                    ex);
            }

            return new AtualizarStatusBancarioDATDTO
            {
                Mensagem = MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao)
            };
        }
    }

    public async Task CancelAsync(int faturamentoId, CancellationToken ct = default)
    {
        List<FaturamentoDatModel> result = await _context.FaturamentoDat
            .Where(x => x.FaturamentoId == faturamentoId
                        && x.Status == "A")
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

    private static FaturamentoDatModel MapToModel(
        RetornoBancarioAtendimentoDTO statusBancarios,
        FaturamentoModel faturamento,
        string status)
    {
        return new FaturamentoDatModel
        {
            FaturamentoId = faturamento.FaturamentoId,
            UsuarioCadastroId = faturamento.UsuarioCadastroId,
            SegundaVia = false,
            Status = status,
            NumeroDocumentoDat = statusBancarios.NumeroDat ?? faturamento.NumeroDocumentoDat,
            NumeroProcesso = faturamento.Atendimento?.Grv?.NumeroFormularioGrv,
            DataVencimento = ParseDateOnly(statusBancarios.DataVencimento),
            DataPagamento = ParseDateOnly(statusBancarios.DataPagamento),
            SacadoNome = statusBancarios.NomeRequerente ?? faturamento.Atendimento?.ResponsavelNome,
            SacadoCpfCnpj = statusBancarios.CpfCnpj ?? faturamento.Atendimento?.ResponsavelDocumento,
            SacadoEndereco = faturamento.Atendimento?.ResponsavelEndereco,
            SacadoCep = faturamento.Atendimento?.ResponsavelCEP,
            SacadoCidade = faturamento.Atendimento?.ResponsavelMunicipio,
            SacadoUf = faturamento.Atendimento?.ResponsavelUF,
            ServicoCodigo = statusBancarios.ReceitaId,
            ServicoDescricao = statusBancarios.ReceitaDescricao,
            ValorDocumento = statusBancarios.Valor ?? faturamento.ValorFaturado,
            ValorCobrado = statusBancarios.Valor ?? faturamento.ValorFaturado
        };
    }

    private static FaturamentoDatModel MapToModel(DATDTO dto, int faturamentoId, int usuarioCadastroId, bool segundaVia)
    {
        return new FaturamentoDatModel
        {
            FaturamentoId = faturamentoId,
            UsuarioCadastroId = usuarioCadastroId,
            SegundaVia = segundaVia,
            Status = "A",
            TituloDocumento = dto.TituloDocumento,
            NumeroDocumentoDat = dto.NumeroDocumentoDat,
            NumeroProcesso = dto.NumeroProcesso,
            DataDocumento = ParseDateOnly(dto.DataDocumento),
            DataVencimento = ParseDateOnly(dto.DataVencimento),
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

    private static ConsultaDATDTO MapToConsultaDto(
        FaturamentoDatModel model,
        int atendimentoId,
        string status,
        string situacaoDat = null,
        DateTime? dataPagamento = null,
        string nomePagante = null)
    {
        return new ConsultaDATDTO
        {
            Mensagem = MensagemViewHelper.SetFound(),
            IdentificadorAtendimento = atendimentoId,
            IdentificadorFaturamento = model.FaturamentoId,
            TituloDocumento = model.TituloDocumento,
            NumeroDocumentoDat = model.NumeroDocumentoDat,
            NumeroProcesso = model.NumeroProcesso,
            DataDocumento = FormatDateOnly(model.DataDocumento),
            DataVencimento = FormatDateOnly(model.DataVencimento),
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
            StatusBancario = new StatusBancarioDATDTO
            {
                Status = status,
                SituacaoDat = situacaoDat,
                NomePagante = nomePagante ?? model.SacadoNome,
                DataVencimento = FormatDateOnly(model.DataVencimento),
                DataPagamento = FormatDateOnly(dataPagamento ?? model.DataPagamento),
                Valor = model.ValorCobrado ?? model.ValorDocumento
            },
            Instrucoes = model.Instrucoes
        };
    }

    private static ConsultaDATDTO MapToConsultaDto(RetornoBancarioAtendimentoDTO statusBancarios, FaturamentoModel faturamento)
    {
        bool pago = string.Equals(statusBancarios.Status?.Trim(), "PAGO", StringComparison.OrdinalIgnoreCase) ||
                    statusBancarios.DataPagamento != null;

        DateTime? dataVencimento = ParseDateOnly(statusBancarios.DataVencimento);
        DateTime? dataPagamento = ParseDateOnly(statusBancarios.DataPagamento);
        string dataVencimentoFormatada = FormatDateOnly(dataVencimento) ?? statusBancarios.DataVencimento;
        string dataPagamentoFormatada = FormatDateOnly(dataPagamento) ?? statusBancarios.DataPagamento;

        return new ConsultaDATDTO
        {
            Mensagem = MensagemViewHelper.SetFound(),
            IdentificadorAtendimento = faturamento.AtendimentoId,
            IdentificadorFaturamento = faturamento.FaturamentoId,
            NumeroDocumentoDat = statusBancarios.NumeroDat ?? faturamento.NumeroDocumentoDat,
            NumeroProcesso = faturamento.Atendimento?.Grv?.NumeroFormularioGrv,
            DataVencimento = dataVencimentoFormatada,
            SacadoNome = statusBancarios.NomeRequerente ?? faturamento.Atendimento?.ResponsavelNome,
            SacadoCpfCnpj = statusBancarios.CpfCnpj ?? faturamento.Atendimento?.ResponsavelDocumento,
            SacadoEndereco = faturamento.Atendimento?.ResponsavelEndereco,
            SacadoCep = faturamento.Atendimento?.ResponsavelCEP,
            SacadoCidade = faturamento.Atendimento?.ResponsavelMunicipio,
            SacadoUf = faturamento.Atendimento?.ResponsavelUF,
            ServicoCodigo = statusBancarios.ReceitaId,
            ServicoDescricao = statusBancarios.ReceitaDescricao,
            ValorDocumento = statusBancarios.Valor ?? faturamento.ValorFaturado,
            ValorCobrado = statusBancarios.Valor ?? faturamento.ValorFaturado,
            StatusBancario = new StatusBancarioDATDTO
            {
                Status = pago ? "P" : "A",
                SituacaoDat = statusBancarios.Status,
                NomePagante = statusBancarios.NomeRequerente ?? faturamento.Atendimento?.ResponsavelNome,
                DataVencimento = dataVencimentoFormatada,
                DataPagamento = dataPagamentoFormatada,
                Valor = statusBancarios.Valor ?? faturamento.ValorFaturado
            }
        };
    }

    private static DateTime? ParseDateOnly(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        string[] formats =
        {
            "dd/MM/yyyy",
            "yyyy-MM-dd",
            "dd/MM/yyyy HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-ddTHH:mm:ssZ",
            "yyyy-MM-ddTHH:mm:ss.fffZ"
        };

        DateTime parsed;
        bool ok = DateTime.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)
                  || DateTime.TryParse(trimmed, new CultureInfo("pt-BR"), DateTimeStyles.None, out parsed)
                  || DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed);

        if (!ok)
        {
            return null;
        }

        DateTime dateOnly = parsed.Date;
        if (dateOnly < new DateTime(1900, 1, 1) || dateOnly > new DateTime(2079, 6, 6))
        {
            return null;
        }

        return dateOnly;
    }

    private static string FormatDateOnly(DateTime? value)
    {
        return value?.ToString("dd/MM/yyyy");
    }

    private static ConsultaDATDTO MapToConsultaDto(DATDTO dto, string status)
    {
        return new ConsultaDATDTO
        {
            Mensagem = dto.Mensagem,
            IdentificadorAtendimento = dto.IdentificadorAtendimento,
            IdentificadorFaturamento = dto.IdentificadorFaturamento,
            TituloDocumento = dto.TituloDocumento,
            NumeroDocumentoDat = dto.NumeroDocumentoDat,
            NumeroProcesso = dto.NumeroProcesso,
            DataDocumento = FormatDateOnly(ParseDateOnly(dto.DataDocumento)) ?? dto.DataDocumento,
            DataVencimento = FormatDateOnly(ParseDateOnly(dto.DataVencimento)) ?? dto.DataVencimento,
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
            StatusBancario = new StatusBancarioDATDTO
            {
                Status = status,
                NomePagante = dto.SacadoNome,
                DataVencimento = FormatDateOnly(ParseDateOnly(dto.DataVencimento)) ?? dto.DataVencimento,
                Valor = dto.ValorCobrado ?? dto.ValorDocumento
            },
            Instrucoes = dto.Instrucoes
        };
    }
}