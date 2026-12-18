using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System.ServiceModel;
using Microsoft.IdentityModel.Tokens;
using WebZi.Plataform.CrossCutting.Documents;
using WebZi.Plataform.CrossCutting.Localizacao;
using WebZi.Plataform.CrossCutting.Strings;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Cliente;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.WSnfse;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.DTO.WebServices.Nfe;
using WebZi.Plataform.Domain.DTO.WebServices.Nfse;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Nfe;
using WebZi.Plataform.Domain.Models.Sistema;
using WebZi.Plataform.Domain.Options;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Domain.ViewModel.NFe;
using static System.Net.WebRequestMethods;
using System.Runtime.InteropServices;
using System.Transactions;
using System.Configuration;

namespace WebZi.Plataform.Data.Services.WebServices;

public class WSNfseService
{
    private readonly AppDbContext _context;
    private readonly IOptions<WSNfseOptions> _options;
    private readonly IMapper _mapper;
    private readonly ErrorFileLoggerService? _errorLogger;

    public WSNfseService(AppDbContext context)
    {
        _context = context;
    }

    public WSNfseService(AppDbContext context, IOptions<WSNfseOptions> options)
    {
        _context = context;
        _options = options;
    }

    public WSNfseService(AppDbContext context, IOptions<WSNfseOptions> options, IMapper mapper)
    {
        _context = context;
        _options = options;
        _mapper = mapper;
    }

    public WSNfseService(AppDbContext context, IOptions<WSNfseOptions> options, IMapper mapper, ErrorFileLoggerService errorLogger)
    {
        _context = context;
        _options = options;
        _mapper = mapper;
        _errorLogger = errorLogger;
    }

    private async Task<(string NumeroProcesso, int? ClienteId, string? ClienteNome)> GetGrvLogContextAsync(int grvId, CancellationToken ct)
    {
        var grvInfo = await _context.Grv
            .AsNoTracking()
            .Where(x => x.GrvId == grvId)
            .Select(x => new
            {
                x.NumeroFormularioGrv,
                x.ClienteId,
                ClienteNome = x.Cliente != null ? x.Cliente.Nome : null
            })
            .FirstOrDefaultAsync(ct);

        string numeroProcesso = !string.IsNullOrWhiteSpace(grvInfo?.NumeroFormularioGrv)
            ? grvInfo.NumeroFormularioGrv
            : grvId.ToString();

        return (numeroProcesso, grvInfo?.ClienteId, grvInfo?.ClienteNome);
    }

    private static string FormatClienteDetalhes(int? clienteId, string? clienteNome, string? extra = null)
    {
        string clienteSegment = $"Cliente: {clienteId?.ToString() ?? "N/A"} - {clienteNome ?? "N/A"}";

        return !string.IsNullOrWhiteSpace(extra)
            ? $"{clienteSegment} | {extra}"
            : clienteSegment;
    }



    public async Task<MensagemDTO> DeleteNotaAsync(int nfeId, int grvId, int userId, CancellationToken ct) 
    {
        MensagemDTO ResultView = new();

        var permiteEdicaoNota = await _context.PerfilAcessoUsuario
                                .AsNoTracking()
                                .AnyAsync(x => x.UsuarioId == userId
                                               && x.PerfilAcessoId == (int)PerfisDeAcessoEnum.NfeEditProd
                                               && _context.SistemaPerfilAcessoSubModulos
                                                   .Any(s => (
                                                                 s.IdPerfilAcesso == (int)PerfisDeAcessoEnum.NfeEditProd)
                                                             && s.IdSubModulo == (int)SubModuloEnum.EditarNfe), cancellationToken: ct);

        if (permiteEdicaoNota)
            return MensagemViewHelper.SetForbidden();
        if (!await _context.Grv.AnyAsync(x => x.GrvId == grvId, ct))
            return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoGrv);

        var nfe = await _context.Nfe
            .AsNoTracking()
            .Include(x => x.StatusModel)
            .FirstOrDefaultAsync(x => x.NfeId == nfeId && x.GrvId == grvId, ct);
        if (nfe == null)
            return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoNfe);
        var erros = new List<string>();

        if (!new[] { "E", "I", "Z" }.Contains(nfe.Status))
            erros.Add($"Nota em um status que não pode ser excluido {nfe.StatusModel?.Descricao}");

        if (erros.Count > 0)
        {
            ResultView = MensagemViewHelper.SetBadRequest(erros);
            return ResultView;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        try
        {
            await _context.NfeFaturamentoComposicao
                .Where(x => x.NfeId == nfeId)
                .ExecuteDeleteAsync(ct);
            await _context.NfeFaturamentoComposicao
                .Where(x => x.NfeId == nfeId)
                .ExecuteDeleteAsync(ct);
            await _context.NfeRetornoSolicitacao
                .Where(x => x.NfeId == nfeId)
                .ExecuteDeleteAsync(ct);

            var deleted = await _context.Nfe
                .Where(x => x.NfeId == nfeId && x.GrvId == grvId)
                .ExecuteDeleteAsync(ct);
            if(deleted == 0)
            {
                await transaction.RollbackAsync(ct);
                return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoNfe);
            }
            await transaction.CommitAsync(ct);
            return MensagemViewHelper.SetOk();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);

            if (_errorLogger != null)
            {
                var logContext = await GetGrvLogContextAsync(grvId, CancellationToken.None);
                await _errorLogger.LogExceptionAsync(
                    $"{nameof(WSNfseService)}.{nameof(DeleteNotaAsync)}",
                    logContext.NumeroProcesso,
                    ex,
                    FormatClienteDetalhes(logContext.ClienteId, logContext.ClienteNome, $"NfeId: {nfeId}"));
            }

            return MensagemViewHelper.SetInternalServerError("Erro ao excluir a Nota Fiscal.");
        }
    }
    public async Task<NFERetornoFaturamentoDTOList> ConsultarNfeAsync(int grvId, int usuarioId,
        CancellationToken ct)
    {
        NFERetornoFaturamentoDTOList ResultView = new();
        List<string> Erros = new();


        ResultView.Mensagem = new GrvService(_context).ValidateInputGrv(grvId, usuarioId);

        if (ResultView.Mensagem.Erros.Count > 0)
        {
            return ResultView;
        }

        #region Consulta

        var notas = await _context.Nfe
            .Where(x =>
                x.GrvId == grvId &&
                !_context.Nfe.Any(j =>
                    j.GrvId == x.GrvId &&
                    j.NfeComplementarId == x.NfeId))
            .Select(x => new
            {
                Nfe = x,
                StatusDescricao = x.StatusModel != null ? x.StatusModel.Descricao : null,
                Composicoes = x.NfeFaturamentoComposicao
                    .Select(nfc => new
                    {
                        Valor = nfc.FaturamentoComposicao != null
                            ? nfc.FaturamentoComposicao.ValorFaturado
                            : 0,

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

        #endregion

        if (notas.Count <= 0)
        {
            ResultView.Mensagem = MensagemViewHelper.SetNotFound("Não possui nota");
            return ResultView;
        }

        List<NFERetornoFaturamentoDTO> notasDto = new();

        var nfeIdentificadoresComErro = notas
            .Where(x => x.Nfe.Status == "E")
            .Select(x => x.Nfe.IdentificadorNota)
            .Distinct()
            .ToList();

        var erroPorIdentificadorNota = new Dictionary<int, NfeWsErrosModel>();

        if (nfeIdentificadoresComErro.Count > 0)
        {
            var errosNfe = await _context.NfeWsErros
                .Where(x =>
                    x.GrvId == grvId &&
                    x.IdentificadorNota != null &&
                    nfeIdentificadoresComErro.Contains(x.IdentificadorNota.ToString()))
                .AsNoTracking()
                .ToListAsync(cancellationToken: ct);

            erroPorIdentificadorNota = errosNfe
                .Where(x => x.IdentificadorNota.HasValue)
                .GroupBy(x => x.IdentificadorNota.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g
                        .OrderByDescending(x => x.DataHoraCadastro)
                        .First());
        }

        foreach (var item in notas)
        {
            var nfe = item.Nfe;

            if (nfe.Status == "E")
            {
                var nfDto = _mapper.Map<NFERetornoFaturamentoDTO>(nfe);
                nfDto.Status = item.StatusDescricao;

                if (int.TryParse(nfe.IdentificadorNota, out var identificadorNota) &&
                    erroPorIdentificadorNota.TryGetValue(identificadorNota, out var erro))
                {
                    nfDto.StatusErro = erro.Status;
                    nfDto.MensagemErro = erro.MensagemErro;
                    nfDto.CorrecaoErro = erro.CorrecaoErro;
                }

                if (item.Composicoes != null && item.Composicoes.Any())
                {
                    nfDto.Valor = item.Composicoes.Sum(x => x.Valor);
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
                    var nfDto = _mapper.Map<NFERetornoFaturamentoDTO>(nfe);
                    nfDto.Status = item.StatusDescricao;

                    nfDto.Valor = composicao.Valor;
                    nfDto.Servico = composicao.Servico;

                    notasDto.Add(nfDto);
                }
            }
            else
            {
                var nfDto = _mapper.Map<NFERetornoFaturamentoDTO>(nfe);
                nfDto.Status = item.StatusDescricao;
                notasDto.Add(nfDto);
            }
        }

        ResultView.Listagem = notasDto;

        ResultView.Mensagem = MensagemViewHelper.SetFound(ResultView.Listagem.Count);

        return ResultView;
    }

    public async Task<MensagemDTO> ReprocessNfseAsync(int grvId, string notaId, int usuarioId, CancellationToken ct)
    {
        try
        {
            MensagemDTO ResultView = new GrvService(_context).ValidateInputGrv(grvId, usuarioId);

            #region Consulta

            var nfeDB = await _context.Nfe
                .AsNoTracking()
                .AnyAsync(x => x.GrvId == grvId && x.IdentificadorNota == notaId, cancellationToken: ct);

            #endregion

            if (!nfeDB)
            {
                ResultView = MensagemViewHelper.SetOk("Nota não existe");
                return ResultView;
            }

            if (_options.Value.Enable)
            {
                var result = await ReprocessNfseFromWSAsync(grvId, notaId, usuarioId, ct);
                if (result.Mensagem.Erros.Count > 0 || result.Mensagem.AvisosImpeditivos.Count > 0)
                {
                    string mensagemErro = result.Mensagem.Erros.Count > 0
                        ? string.Join(" | ", result.Mensagem.Erros)
                        : string.Join(" | ", result.Mensagem.AvisosImpeditivos);

                    if (_errorLogger != null)
                    {
                        var logContext = await GetGrvLogContextAsync(grvId, ct);
                        await _errorLogger.LogErrorAsync(
                            $"{nameof(WSNfseService)}.{nameof(ReprocessNfseAsync)}",
                            logContext.NumeroProcesso,
                            mensagemErro,
                            FormatClienteDetalhes(logContext.ClienteId, logContext.ClienteNome, $"NotaId: {notaId}"));
                    }

                    ResultView = MensagemViewHelper.SetBadRequest(mensagemErro);
                    return ResultView;
                }
            }

            return MensagemViewHelper.SetCreateSuccess("Nota Fiscal Emitida");
        }
        catch (Exception ex)
        {
            if (_errorLogger != null)
            {
                var logContext = await GetGrvLogContextAsync(grvId, CancellationToken.None);
                await _errorLogger.LogExceptionAsync(
                    $"{nameof(WSNfseService)}.{nameof(ReprocessNfseAsync)}",
                    logContext.NumeroProcesso,
                    ex,
                    FormatClienteDetalhes(logContext.ClienteId, logContext.ClienteNome, $"NotaId: {notaId}"));
            }

            return MensagemViewHelper.SetInternalServerError("Erro ao reprocessar a Nota Fiscal.");
        }
    }

    public async Task<MensagemDTO> CreateNfseAsync(int grvId, int usuarioId, CancellationToken ct, bool logarErro = true)
    {
        string numeroProcesso = grvId.ToString();
        int? clienteId = null;
        string? clienteNome = null;

        try
        {
            MensagemDTO ResultView = new GrvService(_context).ValidateInputGrv(grvId, usuarioId);

            #region Consulta

            var grv = await _context.Grv
                .AsNoTracking()
                .Where(x => x.GrvId == grvId)
                .Select(x => new
                {
                    x.GrvId,
                    x.ClienteId,
                    x.DepositoId,
                    x.NumeroFormularioGrv,
                    ClienteNome = x.Cliente != null ? x.Cliente.Nome : null
                })
                .FirstOrDefaultAsync(cancellationToken: ct);

            if (grv is null)
            {
                ResultView = MensagemViewHelper.SetNotFound("Não foi encontrado este grv");
                return ResultView;
            }

            numeroProcesso = !string.IsNullOrWhiteSpace(grv.NumeroFormularioGrv)
                ? grv.NumeroFormularioGrv
                : grvId.ToString();
            clienteId = grv.ClienteId;
            clienteNome = grv.ClienteNome;

            NfeModel nfeDB = await _context.Nfe
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == grvId, cancellationToken: ct);

            var permitirEmissao = await _context.FaturamentoRegra
                .AnyAsync(x =>
                    x.ClienteId == grv.ClienteId && x.DepositoId == grv.DepositoId &&
                    x.FaturamentoRegraTipoId == 11, cancellationToken: ct);

            #endregion

            if (nfeDB is not null)
            {
                ResultView = MensagemViewHelper.SetOk("Nota fiscal já foi emitida");
                return ResultView;
            }

            if (!_options.Value.Enable)
            {
                ResultView = MensagemViewHelper.SetCreateSuccess("Emissão de nota desativada");
                return ResultView;
            }

            if (_options.Value.Enable && !permitirEmissao)
            {
                ResultView = MensagemViewHelper.SetCreateSuccess("Não possui permissão para emitir nota");
                return ResultView;
            }

            var result = await CreateNfseFromWSAsync(grvId, usuarioId, ct);
            if (result.Mensagem.Erros.Count > 0 || result.Mensagem.AvisosImpeditivos.Count > 0)
            {
                string mensagemErro = result.Mensagem.Erros.Count > 0
                    ? string.Join(" | ", result.Mensagem.Erros)
                    : string.Join(" | ", result.Mensagem.AvisosImpeditivos);

                if (logarErro && _errorLogger != null)
                {
                    await _errorLogger.LogErrorAsync(
                        $"{nameof(WSNfseService)}.{nameof(CreateNfseAsync)}",
                        numeroProcesso,
                        mensagemErro,
                        FormatClienteDetalhes(clienteId, clienteNome));
                }

                ResultView = MensagemViewHelper.SetBadRequest(mensagemErro);
                return ResultView;
            }

            return MensagemViewHelper.SetCreateSuccess("Nota Fiscal Emitida");
        }
        catch (Exception ex)
        {
            if (logarErro && _errorLogger != null)
            {
                await _errorLogger.LogExceptionAsync(
                    $"{nameof(WSNfseService)}.{nameof(CreateNfseAsync)}",
                    numeroProcesso,
                    ex,
                    FormatClienteDetalhes(clienteId, clienteNome));

                return MensagemViewHelper.SetInternalServerError("Erro ao emitir a Nota Fiscal.");
            }

            throw;
        }
    }


    private async Task<WSNfseGerarNotaFiscalDTO> ReprocessNfseFromWSAsync(int grvId, string identificadorNota,
        int usuarioId, CancellationToken ct)
    {
        WSNfseGerarNotaFiscalDTO ResultView = new();
        var config = _options?.Value;
        if (config == null)
        {
            throw new ArgumentException($"Falha ao achar a configuração de dev");
        }

        string webServiceUrl = await GetWebServiceUrlAsync(config, ct);
        List<string>? avisos = new List<string>();
        List<string>? erros = new List<string>();

        List<string> result;
        try
        {
            var response = await ClientConfig(webServiceUrl)
                .GerarNovaNotaFiscalAsync(grvId, identificadorNota, usuarioId, config.IsDev);

            result = response?.Body?.GerarNovaNotaFiscalResult;
        }
        catch (Exception ex)
        {
            string detalheErro = ex.InnerException != null
                ? $"{ex.Message} ({ex.InnerException.Message})"
                : ex.Message;
            ResultView.Mensagem.Erros.Add($"Falha na comunicação com o serviço de emissão de NFSe: {detalheErro}");
            return ResultView;
        }

        foreach (var item in result.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var txt = item.Trim();

            if (txt.StartsWith("ERRO:", StringComparison.OrdinalIgnoreCase))
            {
                erros.Add(txt);
                continue;
            }

            if (txt.StartsWith("AVISO:", StringComparison.OrdinalIgnoreCase))
            {
                avisos.Add(txt);
                continue;
            }

            try
            {
                var value = JsonConvert.DeserializeObject<WSNfseGerarNotaFiscalDTO>(txt);
                if (value != null)
                    ResultView = value;
            }
            catch
            {
                avisos.Add($"Retorno não reconhecido: {txt}");
            }
        }

        if (erros?.Count > 0)
        {
            ResultView.Mensagem.Erros.Add(string.Join(" | ", erros));
        }

        if (avisos?.Count > 0)
        {
            ResultView.Mensagem.AvisosImpeditivos.Add(string.Join(" | ", avisos));
        }

        return ResultView;
    }

    private async Task<WSNfseGerarNotaFiscalDTO> CreateNfseFromWSAsync(int grvId, int usuarioId,
        CancellationToken ct)
    {
        WSNfseGerarNotaFiscalDTO ResultView = new();
        var config = _options?.Value;
        if (config == null)
        {
            throw new ArgumentException($"Falha ao achar a configuração de dev");
        }

        string webServiceUrl = await GetWebServiceUrlAsync(config, ct);
        List<string>? avisos = new List<string>();
        List<string>? erros = new List<string>();

        List<string> result;
        try
        {
            var response = await ClientConfig(webServiceUrl)
                .GerarNotaFiscalAsync(grvId, usuarioId, config.IsDev);

            result = response?.Body?.GerarNotaFiscalResult;
        }
        catch (Exception ex)
        {
            string detalheErro = ex.InnerException != null
                ? $"{ex.Message} ({ex.InnerException.Message})"
                : ex.Message;
            ResultView.Mensagem.Erros.Add($"Falha na comunicação com o serviço de emissão de NFSe: {detalheErro}");
            return ResultView;
        }

        foreach (var item in result.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var txt = item.Trim();

            if (txt.StartsWith("ERRO:", StringComparison.OrdinalIgnoreCase))
            {
                erros.Add(txt);
                continue;
            }

            if (txt.StartsWith("AVISO:", StringComparison.OrdinalIgnoreCase))
            {
                avisos.Add(txt);
                continue;
            }

            try
            {
                var value = JsonConvert.DeserializeObject<WSNfseGerarNotaFiscalDTO>(txt);
                if (value != null)
                    ResultView = value;
            }
            catch
            {
                avisos.Add($"Retorno não reconhecido: {txt}");
            }
        }

        if (erros?.Count > 0)
        {
            ResultView.Mensagem.Erros.Add(string.Join(" | ", erros));
        }

        if (avisos?.Count > 0)
        {
            ResultView.Mensagem.AvisosImpeditivos.Add(string.Join(" | ", avisos));
        }

        return ResultView;
    }

    public async Task<NfeJsonEnvioDTO> GetJsonNfeAsync(long nfeId, CancellationToken ct)
    {
        NfeJsonEnvioDTO ResultView = new();

        #region Consulta

        var nfe = await _context.NfeRetornoSolicitacao.AsNoTracking()
            .FirstOrDefaultAsync(x => x.NfeId == nfeId, cancellationToken: ct);

        #endregion

        if (nfe == null)
        {
            ResultView.Mensagem.Erros.Add("Nenhuma NFe correspondente encontrada para este identificador.");
            return ResultView;
        }

        if (string.IsNullOrEmpty(nfe.Json))
        {
            ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            return ResultView;
        }

        try
        {
            var parsedJson = JsonConvert.DeserializeObject(nfe.Json);
            ResultView.Json = JsonConvert.SerializeObject(parsedJson, Formatting.Indented);
            ResultView.Mensagem = MensagemViewHelper.SetFound();
            return ResultView;
        }
        catch (Exception e)
        {
            ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Formato do JSON da NFe inválido.");
            return ResultView;
        }
    }

    public async Task<MensagemDTO> UpdateNFeAsync(AtualizarDadosNFeParameters parameters, CancellationToken ct)
    {
        MensagemDTO ResultView = await ValidateInputsAsync(parameters);

        if (ResultView.AvisosImpeditivos.Count > 0 || ResultView.Erros.Count > 0)
        {
            return ResultView;
        }

        #region Consulta

        var atendimento = await _context.Atendimento.AsTracking()
            .FirstOrDefaultAsync(x => x.GrvId == parameters.IdentificadorProcesso, cancellationToken: ct);
        var permitirEmissao = await _context.FaturamentoRegra
            .AnyAsync(x =>
                x.ClienteId == parameters.IdentificadorCliente &&
                x.DepositoId == parameters.IdentificadorDeposito &&
                x.FaturamentoRegraTipoId == 11, cancellationToken: ct);
        var permiteEdicaoNota = await _context.PerfilAcessoUsuario
            .AsNoTracking()
            .AnyAsync(x => x.UsuarioId == parameters.IdentificadorUsuario
                           && x.PerfilAcessoId == (int)PerfisDeAcessoEnum.NfeEditProd
                           && _context.SistemaPerfilAcessoSubModulos
                               .Any(s => (
                                             s.IdPerfilAcesso == (int)PerfisDeAcessoEnum.NfeEditProd)
                                         && s.IdSubModulo == (int)SubModuloEnum.EditarNfe), cancellationToken: ct);

        #endregion

        if (atendimento == null)
        {
            ResultView = MensagemViewHelper.SetNotFound();
            return ResultView;
        }

        try
        {
            var documento = string.Empty;
            if (!string.IsNullOrEmpty(parameters.Cpf) && parameters.Cpf.IsCPF())
            {
                documento = parameters.Cpf;
            }
            else if (!string.IsNullOrEmpty(parameters.Cnpj) && parameters.Cnpj.IsCNPJ())
            {
                documento = parameters.Cnpj;
            }

            if (permitirEmissao && permiteEdicaoNota)
            {
                atendimento.NotaFiscalNome = parameters.Nome.ToUpperTrim();
                atendimento.NotaFiscalDocumento = documento.Replace(".", "")
                    .Replace("/", "")
                    .Replace("-", "");
                atendimento.NotaFiscalEndereco = parameters.Logradouro.ToUpperTrim();
                atendimento.NotaFiscalNumero = parameters.Numero.ToUpperTrim();
                atendimento.NotaFiscalCEP = parameters.Cep.Replace("-", "");
                atendimento.NotaFiscalComplemento = parameters.Complemento.ToUpperTrim();
                atendimento.NotaFiscalBairro = parameters.Bairro.ToUpperTrim();
                atendimento.NotaFiscalMunicipio = parameters.Municipio.ToUpperTrim();
                atendimento.NotaFiscalUF = parameters.UF.ToUpperTrim();
                atendimento.NotaFiscalDDD = parameters.DDD;
                atendimento.NotaFiscalTelefone = parameters.Telefone.Replace("-", "");
                atendimento.NotaFiscalEmail = parameters.Email.ToLowerTrim();
                atendimento.NotaFiscalInscricaoMunicipal =
                    parameters.InscricaoMTS.ToUpperTrim();
            }
            else
            {
                if (!permitirEmissao)
                {
                    ResultView.AvisosImpeditivos.Add(
                        "Emissão de nota fiscal não permitida para as configurações do cliente/depósito atuais.");
                }

                if (!permiteEdicaoNota)
                {
                    ResultView.AvisosImpeditivos.Add("Usuário sem permissão para editar dados da Nota Fiscal.");
                }

                ResultView.HtmlStatusCode = CrossCutting.Web.HtmlStatusCodeEnum.BadRequest;
                return ResultView;
            }

            atendimento.UsuarioAlteracaoId = parameters.IdentificadorUsuario;
            atendimento.DataAlteracao = DateTime.Now;

            await _context.SaveChangesAsync(ct);

            ResultView = MensagemViewHelper.SetUpdateSuccess();
            return ResultView;
        }
        catch (Exception e)
        {
            ResultView = MensagemViewHelper.SetInternalServerError("Erro ao atualizar dados da Nota Fiscal.");
            return ResultView;
        }
    }

    private async Task<MensagemDTO> ValidateInputsAsync(AtualizarDadosNFeParameters parameters)
    {
        MensagemDTO ResultView = new();

        var clienteResult =
            await new ClienteService(_context).ValidateClienteAsync(parameters.IdentificadorCliente);
        if (clienteResult.AvisosImpeditivos.Count > 0)
        {
            ResultView.AvisosImpeditivos.AddRange(clienteResult.AvisosImpeditivos);
        }

        if (clienteResult.Erros.Count > 0)
        {
            ResultView.Erros.AddRange(clienteResult.Erros);
        }

        var GrvResult =
            new GrvService(_context).ValidateInputGrv(parameters.IdentificadorProcesso,
                parameters.IdentificadorUsuario);
        if (GrvResult.AvisosImpeditivos.Count > 0)
        {
            ResultView.AvisosImpeditivos.AddRange(GrvResult.AvisosImpeditivos);
        }

        if (GrvResult.Erros.Count > 0)
        {
            ResultView.Erros.AddRange(GrvResult.Erros);
        }

        if (string.IsNullOrWhiteSpace(parameters.Nome))
        {
            ResultView.AvisosImpeditivos.Add("Informe o Nome do Receptor da Nota Fiscal.");
        }

        if (string.IsNullOrWhiteSpace(parameters.Cpf) && string.IsNullOrWhiteSpace(parameters.Cnpj))
        {
            ResultView.AvisosImpeditivos.Add("Informe o CPF ou CNPJ do Receptor da Nota Fiscal.");
        }
        else
        {
            if (!string.IsNullOrEmpty(parameters.Cpf) && !parameters.Cpf.IsCPF())
            {
                ResultView.AvisosImpeditivos.Add("CPF do Receptor da Nota Fiscal inválido.");
            }

            if (!string.IsNullOrEmpty(parameters.Cnpj) && !parameters.Cnpj.IsCNPJ())
            {
                ResultView.AvisosImpeditivos.Add("CNPJ do Receptor da Nota Fiscal inválido.");
            }
        }

        if (string.IsNullOrWhiteSpace(parameters.Cep))
        {
            ResultView.AvisosImpeditivos.Add("Informe o CEP do Receptor da Nota Fiscal.");
        }
        else if (!parameters.Cep.IsCEP())
        {
            ResultView.AvisosImpeditivos.Add("CEP do Receptor da Nota Fiscal inválido.");
        }

        if (ResultView.AvisosImpeditivos.Count > 0 || ResultView.Erros.Count > 0)
        {
            ResultView.HtmlStatusCode = WebZi.Plataform.CrossCutting.Web.HtmlStatusCodeEnum.BadRequest;
        }

        return ResultView;
    }


    private async Task<string> GetWebServiceUrlAsync(WSNfseOptions config, CancellationToken ct)
    {
        if (config.IsDev)
        {
            if (string.IsNullOrWhiteSpace(config.DevUrl))
            {
                throw new InvalidOperationException("WSNFSE:DevUrl não configurada para o ambiente de desenvolvimento.");
            }

            return config.DevUrl;
        }

        WebServiceUrlModel webServiceUrl = await _context.WebServiceUrl
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Name == "Wsnfse", cancellationToken: ct);

        if (webServiceUrl == null || string.IsNullOrWhiteSpace(webServiceUrl.Url))
        {
            throw new InvalidOperationException("URL do WebService 'Wsnfse' não encontrada no banco de dados.");
        }

        return webServiceUrl.Url;
    }

    private WSnfseSoapClient ClientConfig(string WebServiceUrl)
    {
        BasicHttpBinding httpBinding = new()
        {
            MaxReceivedMessageSize = int.MaxValue,
            MaxBufferSize = int.MaxValue
        };

        // httpBinding.Security.Mode = BasicHttpSecurityMode.Transport;
        httpBinding.Security.Mode = BasicHttpSecurityMode.None;
        // httpBinding.Security.Transport.ClientCredentialType = HttpClientCredentialType.None;
        WSnfseSoapClient client = new(httpBinding, new(new Uri(WebServiceUrl)));

        client.ChannelFactory.CreateChannel();

        return client;
    }
}