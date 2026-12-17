using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using System.ServiceModel.Channels;
using WebZi.Plataform.CrossCutting.Contacts;
using WebZi.Plataform.CrossCutting.Documents;
using WebZi.Plataform.CrossCutting.Linq;
using WebZi.Plataform.CrossCutting.Localizacao;
using WebZi.Plataform.CrossCutting.Number;
using WebZi.Plataform.CrossCutting.Strings;
using WebZi.Plataform.CrossCutting.Veiculo;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Services.Cliente;
using WebZi.Plataform.Data.Services.Deposito;
using WebZi.Plataform.Data.Services.DRFA;
using WebZi.Plataform.Data.Services.Faturamento;
using WebZi.Plataform.Data.Services.Localizacao;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.Usuario;
using WebZi.Plataform.Data.Services.WebServices;
using WebZi.Plataform.Domain.DTO.Deposito;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.GRV;
using WebZi.Plataform.Domain.DTO.GRV.Cadastro;
using WebZi.Plataform.Domain.DTO.GRV.Pesquisa;
using WebZi.Plataform.Domain.DTO.Localizacao;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.DTO.Usuario;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Bucket;
using WebZi.Plataform.Domain.Models.Bucket.Work;
using WebZi.Plataform.Domain.Models.Cliente;
using WebZi.Plataform.Domain.Models.ClienteDeposito;
using WebZi.Plataform.Domain.Models.Condutor;
using WebZi.Plataform.Domain.Models.Deposito;
using WebZi.Plataform.Domain.Models.Documento;
using WebZi.Plataform.Domain.Models.Faturamento;
using WebZi.Plataform.Domain.Models.GRV;
using WebZi.Plataform.Domain.Models.Servico;
using WebZi.Plataform.Domain.Models.Sistema;
using WebZi.Plataform.Domain.Models.Usuario;
using WebZi.Plataform.Domain.Models.Veiculo;
using WebZi.Plataform.Domain.Models.WebServices.Boleto;
using WebZi.Plataform.Domain.ViewModel.GGV;
using WebZi.Plataform.Domain.ViewModel.GRV.Atualizar;
using WebZi.Plataform.Domain.ViewModel.GRV.Cadastro;
using WebZi.Plataform.Domain.ViewModel.GRV.Pesquisa;
using WebZi.Plataform.Domain.ViewModel.GRV.Situacao;
using WebZi.Plataform.Domain.Views.Usuario;
using Z.EntityFramework.Plus;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace WebZi.Plataform.Domain.Services.GRV
{
    public class GrvService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly IServiceProvider _provider;
        private readonly IHttpClientFactory _httpClientFactory;

        public GrvService(AppDbContext context)
        {
            _context = context;
        }

        public GrvService(AppDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
        }

        public GrvService(AppDbContext context, IMapper mapper, IServiceProvider provider,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _mapper = mapper;
            _provider = provider;
            _httpClientFactory = httpClientFactory;
        }
        
        public async Task<MensagemDTO> UpdateStatusProcessoAsync(GrvAtualizarStatusParameters parameters, int UsuarioId,
            CancellationToken ct = default)
        {
            if (parameters == null)
            {
                return MensagemViewHelper.SetBadRequest("Parâmetros inválidos");
            }

            string statusId = parameters.IdentificadorStatusOperacao;

            if (string.IsNullOrWhiteSpace(statusId))
            {
                return MensagemViewHelper.SetBadRequest("Informe o Identificador do Status de Operação");
            }

            if (UsuarioId <= 0)
            {
                return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            if (!new UsuarioService(_context).IsUserActive(UsuarioId))
            {
                return MensagemViewHelper.SetUnauthorized();
            }

            bool temIds = parameters.IdentificadoresProcesso != null && parameters.IdentificadoresProcesso.Count > 0;
            bool temNumeros = parameters.NumerosProcesso != null && parameters.NumerosProcesso.Count > 0;

            if (!temIds && !temNumeros)
            {
                return MensagemViewHelper.SetBadRequest("Informe ao menos um Identificador de Processo ou Número de Processo");
            }

            if (temIds && temNumeros)
            {
                return MensagemViewHelper.SetBadRequest("Informe apenas Identificadores de Processo ou Números de Processo, não ambos");
            }

            if (temNumeros && (!parameters.IdentificadorCliente.HasValue || parameters.IdentificadorCliente.Value <= 0))
            {
                return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorClienteInvalido);
            }

            List<string> atualizados = new();
            List<string> problemas = new();

            if (temIds)
            {
                List<int> idsUnicos = parameters.IdentificadoresProcesso.Distinct().ToList();

                foreach (int grvId in idsUnicos)
                {
                    MensagemDTO validacao = ValidateInputGrv(grvId, UsuarioId);

                    if (validacao.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                    {
                        AdicionarMensagensValidacao($"Processo {grvId}", validacao, problemas);
                        continue;
                    }

                    GrvModel grv = await _context.Grv.AsTracking()
                        .Include(x => x.StatusOperacao)
                        .FirstOrDefaultAsync(x => x.GrvId == grvId, cancellationToken: ct);

                    if (grv == null)
                    {
                        problemas.Add($"Processo {grvId}: Processo não encontrado");
                        continue;
                    }

                    if (await TryAtualizarStatusGrvAsync(grv, $"Processo {grvId}", statusId, UsuarioId, problemas, ct))
                    {
                        atualizados.Add(grvId.ToString());
                    }
                }
            }
            else
            {
                int clienteId = parameters.IdentificadorCliente.Value;
                List<string> numerosUnicos = parameters.NumerosProcesso
                    .Select(n => n != null ? n.Trim() : null)
                    .Distinct()
                    .ToList();

                foreach (string numeroProcesso in numerosUnicos)
                {
                    if (string.IsNullOrWhiteSpace(numeroProcesso))
                    {
                        problemas.Add($"Processo (vazio): {MensagemPadraoEnum.NumeroProcessoInvalido}");
                        continue;
                    }

                    List<GrvModel> grvs = await _context.Grv.AsTracking()
                        .Include(x => x.StatusOperacao)
                        .Where(x => x.ClienteId == clienteId && x.NumeroFormularioGrv == numeroProcesso)
                        .ToListAsync(ct);

                    if (grvs.Count == 0)
                    {
                        problemas.Add($"Processo {numeroProcesso}: Processo não encontrado para o cliente {clienteId}");
                        continue;
                    }

                    if (grvs.Count > 1)
                    {
                        problemas.Add($"Processo {numeroProcesso}: Mais de um processo encontrado para o cliente {clienteId}");
                        continue;
                    }

                    GrvModel grv = grvs[0];
                    MensagemDTO validacao = ValidateInputGrv(grv.GrvId, UsuarioId);

                    if (validacao.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
                    {
                        AdicionarMensagensValidacao($"Processo {numeroProcesso}", validacao, problemas);
                        continue;
                    }

                    if (await TryAtualizarStatusGrvAsync(grv, $"Processo {numeroProcesso}", statusId, UsuarioId, problemas, ct))
                    {
                        atualizados.Add(numeroProcesso);
                    }
                }
            }

            if (atualizados.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest(problemas);
            }

            if (problemas.Count == 0)
            {
                string mensagemSucesso = atualizados.Count == 1
                    ? $"Processo {atualizados[0]} atualizado com sucesso"
                    : $"{atualizados.Count} processos atualizados com sucesso";
                return MensagemViewHelper.SetUpdateSuccess(atualizados.Count, mensagemSucesso);
            }

            MensagemDTO resultView = new()
            {
                HtmlStatusCode = HtmlStatusCodeEnum.Ok,
                QuantidadeRegistros = atualizados.Count,
                AvisosInformativos = new List<string>
                {
                    $"{atualizados.Count} processo(s) atualizado(s) com sucesso: {string.Join(", ", atualizados)}"
                },
                AvisosImpeditivos = problemas
            };

            return resultView;
        }

        private static void AdicionarMensagensValidacao(string rotuloProcesso, MensagemDTO validacao, List<string> problemas)
        {
            List<string> mensagensErro = new();
            mensagensErro.AddRange(validacao.AvisosImpeditivos);
            mensagensErro.AddRange(validacao.Erros);
            mensagensErro.AddRange(validacao.Alertas);

            if (mensagensErro.Count == 0)
            {
                problemas.Add($"{rotuloProcesso}: Não foi possível validar o processo (HTTP {(int)validacao.HtmlStatusCode})");
                return;
            }

            foreach (string mensagem in mensagensErro)
            {
                problemas.Add($"{rotuloProcesso}: {mensagem}");
            }
        }

        private async Task<bool> TryAtualizarStatusGrvAsync(GrvModel grv, string rotuloProcesso, string statusId,
            int usuarioId, List<string> problemas, CancellationToken ct)
        {
            if (grv.StatusOperacaoId == statusId)
            {
                string descricaoStatus = grv.StatusOperacao != null
                    ? grv.StatusOperacao.Descricao
                    : statusId;
                problemas.Add($"{rotuloProcesso}: O Status já está definido como: {descricaoStatus}");
                return false;
            }

            try
            {
                grv.StatusOperacaoId = statusId;
                grv.UsuarioAlteracaoId = usuarioId;
                grv.DataAlteracao = DateTime.Now;
                await _context.SaveChangesAsync(ct);
                return true;
            }
            catch (Exception)
            {
                _context.Entry(grv).State = EntityState.Unchanged;
                problemas.Add($"{rotuloProcesso}: {MensagemPadraoEnum.ErroInternoPadrao}");
                return false;
            }
        }

        public async Task<MensagemDTO> CreateAssinaturaAgenteAsync(int GrvId, int UsuarioId, byte[] Imagem,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (Imagem == null)
            {
                return MensagemViewHelper.SetBadRequest("Nenhuma imagem enviada para a API");
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (Grv.StatusOperacao.StatusOperacaoId != "G")
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite o envio da Imagem da Assinatura do Agente. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.BucketNomeTabelaOrigem.Codigo == BucketNomeTabelaOrigemEnum.AssinaturaAgente &&
                    x.TabelaOrigemId == GrvId, cancellationToken: ct);

            if (BucketArquivo != null)
            {
                return MensagemViewHelper.SetBadRequest("Já existe uma Imagem da Assinatura do Agente cadastrada");
            }

            new BucketService(_context, _httpClientFactory)
                .SendFile(BucketNomeTabelaOrigemEnum.AssinaturaAgente, GrvId, UsuarioId, Imagem);

            return MensagemViewHelper.SetCreateSuccess();
        }

        public async Task<MensagemDTO> CreateAssinaturaCondutorAsync(int GrvId, int UsuarioId, byte[] Imagem,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (Imagem == null)
            {
                return MensagemViewHelper.SetBadRequest("Nenhuma imagem enviada para a API");
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (Grv.StatusOperacao.StatusOperacaoId != "G")
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite o envio da Imagem da Assinatura do Condutor. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.BucketNomeTabelaOrigem.Codigo == BucketNomeTabelaOrigemEnum.AssinaturaCondutor &&
                    x.TabelaOrigemId == GrvId, cancellationToken: ct);

            if (BucketArquivo != null)
            {
                return MensagemViewHelper.SetBadRequest("Já existe uma Imagem da Assinatura do Condutor cadastrada");
            }

            new BucketService(_context, _httpClientFactory)
                .SendFile(BucketNomeTabelaOrigemEnum.AssinaturaCondutor, GrvId, UsuarioId, Imagem);

            return MensagemViewHelper.SetCreateSuccess();
        }

        public async Task<MensagemDTO> UpdateGrvAsync(GrvAtualizarParameters GrvPersistencia,
            CancellationToken ct = default)
        {
            GrvModel grv = null;
            try
            {
            MensagemDTO ResultView = new();

            #region Consulta

            grv = await _context.Grv
                .Include(x => x.UsuarioClienteDepositoGrv)
                .Include(x => x.Condutor)
                .Include(x => x.ListagemEnquadramentoInfracao)
                .Include(x => x.ListagemLacre)
                .Include(x => x.ListagemCondutorEquipamentoOpcional)
                .Include(x => x.ListagemFaturamentoServicoGrv)
                .Include(x => x.ClienteCodigoIdentificacao)
                .AsTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvPersistencia.IdentificadorGrv, cancellationToken: ct);
            #endregion Consulta

            if (grv == null)
            {
                ResultView = MensagemViewHelper.SetBadRequest("Grv não existe");
                return ResultView;
            }

            bool isObjeto = GrvPersistencia.FlagRecolhimentoDeObjeto == "S" ||
                            GrvPersistencia.IdentificadorMotivoApreensao == 8 ||
                            grv.StatusOperacaoId == "O" ||
                            grv.StatusOperacaoId == "H" ||
                            !string.IsNullOrWhiteSpace(grv.DescricaoObjeto) ||
                            !string.IsNullOrWhiteSpace(GrvPersistencia.DescricaoObjeto);

            grv.ClienteId = GrvPersistencia.IdentificadorCliente;
            grv.DepositoId = GrvPersistencia.IdentificadorDeposito;
            grv.TipoVeiculoId = GrvPersistencia.IdentificadorTipoVeiculo;
            grv.ReboquistaId = GrvPersistencia.IdentificadorReboquista;
            grv.ReboqueId = GrvPersistencia.IdentificadorReboque;
            grv.AutoridadeResponsavelId = GrvPersistencia.IdentificadorAutoridadeResponsavel;
            grv.CorId = isObjeto
                ? null
                : (GrvPersistencia.IdentificadorCor > 0 ? GrvPersistencia.IdentificadorCor : null);
            grv.MarcaModeloId = isObjeto
                ? null
                : (GrvPersistencia.IdentificadorMarcaModelo > 0 ? GrvPersistencia.IdentificadorMarcaModelo : null);
            grv.MotivoApreensaoId = GrvPersistencia.IdentificadorMotivoApreensao;
            grv.NumeroFormularioGrv = GrvPersistencia.NumeroProcesso;
            grv.FaturamentoProdutoId = GrvPersistencia.CodigoProduto;
            grv.MatriculaAutoridadeResponsavel =
                GrvPersistencia.MatriculaAutoridadeResponsavel.ToUpperTrim().ToNullIfEmpty();
            grv.NomeAutoridadeResponsavel = GrvPersistencia.NomeAutoridadeResponsavel.ToUpperTrim().ToNullIfEmpty();
            grv.Placa = isObjeto ? null : GrvPersistencia.Placa.ToUpperTrim().ToNullIfEmpty();
            grv.Chassi = isObjeto ? null : GrvPersistencia.Chassi.ToUpperTrim().ToNullIfEmpty();
            grv.Renavam = isObjeto ? null : GrvPersistencia.Renavam.ToUpperTrim().ToNullIfEmpty();
            grv.Rfid = isObjeto ? null : GrvPersistencia.Rfid.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoLogradouro =
                GrvPersistencia.EnderecoLocalizacaoVeiculoLogradouro.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoNumero =
                GrvPersistencia.EnderecoLocalizacaoVeiculoNumero.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoComplemento =
                GrvPersistencia.EnderecoLocalizacaoVeiculoComplemento.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoBairro =
                GrvPersistencia.EnderecoLocalizacaoVeiculoBairro.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoMunicipio =
                GrvPersistencia.EnderecoLocalizacaoVeiculoMunicipio.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoUF =
                GrvPersistencia.EnderecoLocalizacaoVeiculoUF.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoReferencia =
                GrvPersistencia.EnderecoLocalizacaoVeiculoReferencia.ToUpperTrim().ToNullIfEmpty();
            grv.EnderecoLocalizacaoVeiculoPontoReferencia = GrvPersistencia.EnderecoLocalizacaoVeiculoPontoReferencia
                .ToUpperTrim().ToNullIfEmpty();
            grv.NumeroChave = isObjeto ? null : GrvPersistencia.NumeroChave.ToUpperTrim().ToNullIfEmpty();
            grv.EstacionamentoSetor = GrvPersistencia.EstacionamentoSetor.ToUpperTrim().ToNullIfEmpty();
            grv.EstacionamentoNumeroVaga = GrvPersistencia.EstacionamentoNumeroVaga.ToUpperTrim().ToNullIfEmpty();
            grv.Latitude = GrvPersistencia.Latitude.ToUpperTrim().ToNullIfEmpty();
            grv.Longitude = GrvPersistencia.Longitude.ToUpperTrim().ToNullIfEmpty();
            grv.VeiculoUF = isObjeto ? null : GrvPersistencia.VeiculoUF.ToUpperTrim().ToNullIfEmpty();
            grv.DataHoraRemocao = GrvPersistencia.DataHoraRemocao;
            grv.LatitudeAcautelamento = GrvPersistencia.LatitudeAcautelamento.ToUpperTrim().ToNullIfEmpty();
            grv.LongitudeAcautelamento = GrvPersistencia.LongitudeAcautelamento.ToUpperTrim().ToNullIfEmpty();
            grv.FlagComboio = GrvPersistencia.FlagVeiculoNaoUsouReboque;
            grv.FlagVeiculoNaoIdentificado = isObjeto ? "N" : GrvPersistencia.FlagVeiculoNaoIdentificado;
            grv.FlagVeiculoSemRegistro = isObjeto ? "N" : GrvPersistencia.FlagVeiculoSemRegistro;
            grv.FlagVeiculoRoubadoFurtado = isObjeto ? "N" : GrvPersistencia.FlagVeiculoRoubadoFurtado;
            grv.FlagEstadoLacre = GrvPersistencia.FlagEstadoLacre;
            grv.FlagVeiculoNaoOstentaPlaca = isObjeto ? "N" : GrvPersistencia.FlagVeiculoNaoOstentaPlaca;

            grv.UsuarioAlteracaoId = GrvPersistencia.IdentificadorUsuario;
            grv.DataAlteracao = DateTime.UtcNow;

            grv.Condutor = _mapper.Map<CondutorModel>(GrvPersistencia.Condutor);
            grv.Condutor.Email = grv.Condutor.Email
                .ToLowerTrim()
                .ToNullIfEmpty();

            TabelaGenericaModel AssinaturaCondutor = new TabelaGenericaService(_context)
                .GetById(GrvPersistencia.Condutor.IdentificadorAssinaturaCondutor);

            grv.Condutor.StatusAssinaturaCondutor = AssinaturaCondutor.ValorCadastro;

            if (isObjeto)
            {
                grv.Condutor.FlagChaveVeiculo = "N";
                grv.Condutor.NumeroChaveVeiculo = null;
            }

            if (!string.IsNullOrWhiteSpace(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP))
            {
                EnderecoDTO Endereco = new EnderecoService(_context, _mapper)
                    .GetByCEP(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP
                        .Replace("-", ""));

                if (Endereco.Mensagem.Erros.Count < 0 && Endereco != null)
                {
                    grv.EnderecoLocalizacaoVeiculoCEPId = Endereco.IdentificadorCEP;

                    grv.EnderecoLocalizacaoVeiculoLogradouro = Endereco.Logradouro;

                    grv.EnderecoLocalizacaoVeiculoBairro = Endereco.Bairro;

                    grv.EnderecoLocalizacaoVeiculoMunicipio = Endereco.MunicipioPtbr;

                    grv.EnderecoLocalizacaoVeiculoUF = Endereco.UF;
                }
            }

            if (GrvPersistencia.ListagemEnquadramentoInfracao?.Count > 0)
            {
                var identificadoresEntrada = GrvPersistencia.ListagemEnquadramentoInfracao
                    .Where(x => x.IdentificadorEnquadramentoGrv.HasValue)
                    .Select(x => x.IdentificadorEnquadramentoGrv.Value)
                    .ToList();

                var infracoesParaRemover = grv.ListagemEnquadramentoInfracao
                    .Where(e => !identificadoresEntrada.Contains(e.GrvEnquadramentoInfracaoId) &&
                                e.GrvEnquadramentoInfracaoId > 0)
                    .ToList();

                foreach (var infracao in infracoesParaRemover)
                {
                    grv.ListagemEnquadramentoInfracao.Remove(infracao);
                }

                foreach (var input in GrvPersistencia.ListagemEnquadramentoInfracao)
                {
                    string numeroInfracao = input.NumeroInfracao.ToUpperTrim().ToNullIfEmpty();

                    if (input.IdentificadorEnquadramentoGrv.HasValue)
                    {
                        EnquadramentoInfracaoGrvModel infracaoExistente = grv.ListagemEnquadramentoInfracao
                            .FirstOrDefault(e =>
                                e.GrvEnquadramentoInfracaoId == input.IdentificadorEnquadramentoGrv.Value);

                        if (infracaoExistente != null)
                        {
                            infracaoExistente.EnquadramentoInfracaoId = input.IdentificadorEnquadramentoInfracao;

                            infracaoExistente.NumeroInfracao = numeroInfracao;
                        }
                    }
                    else
                    {
                        if (!grv.ListagemEnquadramentoInfracao.Any(e =>
                                e.EnquadramentoInfracaoId == input.IdentificadorEnquadramentoInfracao &&
                                e.NumeroInfracao == numeroInfracao))
                        {
                            grv.ListagemEnquadramentoInfracao.Add(new EnquadramentoInfracaoGrvModel
                            {
                                GrvId = grv.GrvId,

                                EnquadramentoInfracaoId = input.IdentificadorEnquadramentoInfracao,

                                NumeroInfracao = numeroInfracao
                            });
                        }
                    }
                }
            }

            if (GrvPersistencia.ListagemLacre?.Count > 0)
            {
                // var identificadoresEntrada = GrvPersistencia.ListagemLacre
                //     .Where(x => x.IdentificadorLacre.HasValue)
                //     .Select(x => x.IdentificadorLacre.Value)
                //     .ToList();

                // var lacresParaRemover = grv.ListagemLacre
                //     .Where(l => !identificadoresEntrada.Contains(l.LacreId) && l.LacreId > 0)
                //     .ToList();
                //
                // foreach (var lacre in lacresParaRemover)
                // {
                //     grv.ListagemLacre.Remove(lacre);
                // }

                foreach (var item in GrvPersistencia.ListagemLacre)
                {
                    string lacreValue = item.Lacre.ToUpperTrim().ToNullIfEmpty();

                    if (string.IsNullOrWhiteSpace(lacreValue))
                    {
                        continue;
                    }

                    if (item.IdentificadorLacre.HasValue)
                    {
                        LacreModel lacreExistente = grv.ListagemLacre
                            .FirstOrDefault(l => l.LacreId == item.IdentificadorLacre.Value);

                        if (lacreExistente != null)
                        {
                            if (lacreExistente.Lacre != lacreValue)
                            {
                                lacreExistente.LacreAnterior = lacreExistente.Lacre;

                                lacreExistente.Lacre = lacreValue;

                                lacreExistente.UsuarioAlteracaoId = GrvPersistencia.IdentificadorUsuario;

                                lacreExistente.DataAlteracao = DateTime.Now;
                            }
                        }
                    }
                    else
                    {
                        if (grv.ListagemLacre.All(l => l.Lacre != lacreValue))
                        {
                            grv.ListagemLacre.Add(new LacreModel
                            {
                                GrvId = grv.GrvId,

                                UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario,

                                Lacre = lacreValue,

                                DataCadastro = DateTime.Now
                            });
                        }
                    }
                }
            }

            if (GrvPersistencia.ListagemEquipamentoOpcional?.Count > 0)
            {
                // Remover equipamentos que não estão na entrada
                var equipamentosRemover = grv.ListagemCondutorEquipamentoOpcional
                    .Where(e => GrvPersistencia.ListagemEquipamentoOpcional.All(i =>
                        i.IdentificadorEquipamentoOpcional != e.EquipamentoOpcionalId))
                    .ToList();

                foreach (var remover in equipamentosRemover)
                {
                    grv.ListagemCondutorEquipamentoOpcional.Remove(remover);
                }

                foreach (var item in GrvPersistencia.ListagemEquipamentoOpcional)
                {
                    var equipamentoExistente = grv.ListagemCondutorEquipamentoOpcional
                        .FirstOrDefault(e => e.EquipamentoOpcionalId == item.IdentificadorEquipamentoOpcional);

                    if (equipamentoExistente != null)
                    {
                        equipamentoExistente.FlagPossuiEquipamento = item.FlagPossuiEquipamento;
                        equipamentoExistente.UsuarioAlteracaoId = GrvPersistencia.IdentificadorUsuario;
                        equipamentoExistente.DataAtualizacao = DateTime.Now;

                        if (item.FlagPossuiEquipamento == "S")
                        {
                            equipamentoExistente.FlagEquipamentoAvariado = item.FlagEquipamentoAvariado;
                            equipamentoExistente.CodigoAvaria = item.IdentificadorTipoAvaria;
                        }
                        else
                        {
                            equipamentoExistente.FlagEquipamentoAvariado = "N";
                            equipamentoExistente.CodigoAvaria = null;
                        }
                    }
                    else
                    {
                        var novoEquipamento = new CondutorEquipamentoOpcionalModel
                        {
                            GrvId = grv.GrvId,
                            EquipamentoOpcionalId = item.IdentificadorEquipamentoOpcional,
                            FlagPossuiEquipamento = item.FlagPossuiEquipamento,
                            UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario,
                            DataCadastro = DateTime.Now
                        };

                        if (item.FlagPossuiEquipamento == "S")
                        {
                            novoEquipamento.FlagEquipamentoAvariado = item.FlagEquipamentoAvariado;
                            novoEquipamento.CodigoAvaria = item.IdentificadorTipoAvaria;
                        }

                        grv.ListagemCondutorEquipamentoOpcional.Add(novoEquipamento);
                    }
                }
            }

            ClienteDepositoModel ClienteDeposito = _context.ClienteDeposito
                .Include(x => x.Cliente)
                .AsNoTracking()
                .FirstOrDefault(x => x.ClienteId == GrvPersistencia.IdentificadorCliente
                                     && x.DepositoId == GrvPersistencia.IdentificadorDeposito);

            if (ClienteDeposito.FlagCadastrarGrvComStatusOperacaoBloqueado == "S")
            {
                grv.StatusOperacaoId = "B";
            }
            else if (isObjeto && grv.StatusOperacaoId == "G")
            {
                grv.StatusOperacaoId = "O";
            }

            if (isObjeto)
            {
                grv.DescricaoObjeto = GrvPersistencia.DescricaoObjeto.ToUpperTrim().ToNullIfEmpty();
            }
            else
            {
                grv.DescricaoObjeto = null;
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    _context.SetUserContextInfo(GrvPersistencia.IdentificadorUsuario);

                    if (GrvPersistencia.IdentificadorMotivoApreensao == 4 && GrvPersistencia.DRFA != null)
                    {
                        var result = await _provider
                            .GetService<DRFAService>()
                            .UpdateDRFAGrv(GrvPersistencia);
                        if (result.Erros?.Count > 0)
                        {
                            await transaction.RollbackAsync(ct);
                            ResultView = result;
                            return ResultView;
                        }
                    }

                    _context.Grv.Update(grv);

                    if (GrvPersistencia.IdentificadorCliente == 61 ||
                        ClienteDeposito?.Cliente?.FlagClientePossuiCodigoIdentificacao == "S")
                    {
                        var codigoExistente = grv.ClienteCodigoIdentificacao ??
                                              await _context.ClienteCodigoIdentificacao
                                                  .FirstOrDefaultAsync(x => x.GrvId == grv.GrvId, ct);

                        if (!string.IsNullOrWhiteSpace(GrvPersistencia.CodigoIdentificacaoCliente))
                        {
                            string codigoFormatado = GrvPersistencia.CodigoIdentificacaoCliente.ToUpperTrim();
                            if (codigoExistente != null)
                            {
                                codigoExistente.CodigoIdentificacao = codigoFormatado;
                                codigoExistente.UsuarioAlteracaoId = GrvPersistencia.IdentificadorUsuario;
                                codigoExistente.DataAlteracao = DateTime.Now;
                                _context.ClienteCodigoIdentificacao.Update(codigoExistente);
                            }
                            else
                            {
                                _context.ClienteCodigoIdentificacao.Add(new ClienteCodigoIdentificacaoModel
                                {
                                    GrvId = grv.GrvId,
                                    UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario,
                                    CodigoIdentificacao = codigoFormatado,
                                    DataCadastro = DateTime.Now
                                });
                            }
                        }
                    }

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            }

            if (GrvPersistencia.ListagemDocumentoCondutor?.Count > 0)
            {
                CreateDocumentosCondutor(grv.GrvId, grv.UsuarioCadastroId, GrvPersistencia.ListagemDocumentoCondutor);
            }

            if (GrvPersistencia.ListagemFoto?.Count > 0)
            {
                await new BucketService(_context, _httpClientFactory)
                    .SendFilesAsync(BucketNomeTabelaOrigemEnum.FotoVeiculoGRV, grv.GrvId, grv.UsuarioCadastroId,
                        GrvPersistencia.ListagemFoto, ct: ct);
            }

            if (GrvPersistencia.DRFA?.ArquivoDoRegistroDoRouboFurto is not null)
            {
                await new BucketService(_context, _httpClientFactory)
                    .SendFileAsync(BucketNomeTabelaOrigemEnum.DRFAArquivoDeRouboFurto, grv.GrvId, grv.UsuarioCadastroId,
                        GrvPersistencia.DRFA?.ArquivoDoRegistroDoRouboFurto, ct: ct);
            }

            if (GrvPersistencia.DRFA?.RegistroRecuperacao?.ArquivoDeRecuperacao is not null)
            {
                await new BucketService(_context, _httpClientFactory)
                    .SendFileAsync(BucketNomeTabelaOrigemEnum.DRFAArquivoRegistroRecuperacao, grv.GrvId,
                        grv.UsuarioCadastroId, GrvPersistencia.DRFA.RegistroRecuperacao.ArquivoDeRecuperacao, ct: ct);
            }

            if (GrvPersistencia.ImagemAssinaturaAgente != null)
            {
                await new BucketService(_context, _httpClientFactory)
                    .SendFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaAgente, grv.GrvId, grv.UsuarioCadastroId,
                        GrvPersistencia.ImagemAssinaturaAgente, ct: ct);
            }

            if (GrvPersistencia.ImagemAssinaturaCondutor != null)
            {
                await new BucketService(_context, _httpClientFactory)
                    .SendFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaCondutor, grv.GrvId, grv.UsuarioCadastroId,
                        GrvPersistencia.ImagemAssinaturaCondutor, ct: ct);
            }

            ResultView = MensagemViewHelper.SetUpdateSuccess();
            return ResultView;
            }
            catch (Exception ex)
            {
                ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
                if (errorLogger != null)
                {
                    await errorLogger.LogExceptionAsync(
                        $"{nameof(GrvService)}.{nameof(UpdateGrvAsync)}",
                        grv?.NumeroFormularioGrv ?? GrvPersistencia.IdentificadorGrv.ToString(),
                        ex);
                }

                return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
            }
        }

        public async Task<MensagemDTO> UpdateStatusParaLiberacaoEspecialAsync(int grvId, int usuarioId,
            CancellationToken ct)
        {
            MensagemDTO ResultView = ValidateInputGrv(grvId, usuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .AsTracking()
                .FirstOrDefaultAsync(x => x.GrvId == grvId, cancellationToken: ct);

            if (grv == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
            }

            if (grv.StatusOperacaoId == "U")
            {
                return MensagemViewHelper.SetBadRequest("O GRV já está com o status U.");
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    _context.SetUserContextInfo(usuarioId);

                    grv.StatusOperacaoId = "U";
                    grv.UsuarioAlteracaoId = usuarioId;
                    grv.DataAlteracao = DateTime.UtcNow;

                    _context.Grv.Update(grv);

                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync(ct);

                    return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                }
            }

            return MensagemViewHelper.SetUpdateSuccess();
        }

        public async Task<ResultadoCadastroGrvDTO> CreateGrvAsync(GrvParameters GrvPersistencia, CancellationToken ct)
        {
            try
            {
                var isObjeto = GrvPersistencia.FlagRecolhimentoDeObjeto == "S" ||
                               GrvPersistencia.IdentificadorMotivoApreensao == 8;

                GrvModel grv = new()
                {
                    ClienteId = GrvPersistencia.IdentificadorCliente,

                    DepositoId = GrvPersistencia.IdentificadorDeposito,

                    TipoVeiculoId = GrvPersistencia.IdentificadorTipoVeiculo,

                    ReboquistaId = GrvPersistencia.IdentificadorReboquista,

                    ReboqueId = GrvPersistencia.IdentificadorReboque,

                    AutoridadeResponsavelId = GrvPersistencia.IdentificadorAutoridadeResponsavel,

                    CorId = isObjeto
                        ? null
                        : (GrvPersistencia.IdentificadorCor > 0 ? GrvPersistencia.IdentificadorCor : null),

                    MarcaModeloId = isObjeto
                        ? null
                        : (GrvPersistencia.IdentificadorMarcaModelo > 0 ? GrvPersistencia.IdentificadorMarcaModelo : null),

                    MotivoApreensaoId = GrvPersistencia.IdentificadorMotivoApreensao,

                    UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario,

                    NumeroFormularioGrv = GrvPersistencia.NumeroProcesso,

                    FaturamentoProdutoId = GrvPersistencia.CodigoProduto,

                    MatriculaAutoridadeResponsavel =
                        GrvPersistencia.MatriculaAutoridadeResponsavel.ToUpperTrim().ToNullIfEmpty(),

                    NomeAutoridadeResponsavel = GrvPersistencia.NomeAutoridadeResponsavel.ToUpperTrim().ToNullIfEmpty(),

                    Placa = isObjeto ? null : GrvPersistencia.Placa.ToUpperTrim().ToNullIfEmpty(),

                    Chassi = isObjeto ? null : GrvPersistencia.Chassi.ToUpperTrim().ToNullIfEmpty(),

                    Renavam = isObjeto ? null : GrvPersistencia.Renavam.ToUpperTrim().ToNullIfEmpty(),

                    Rfid = isObjeto ? null : GrvPersistencia.Rfid.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoLogradouro =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoLogradouro.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoNumero =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoNumero.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoComplemento = GrvPersistencia.EnderecoLocalizacaoVeiculoComplemento
                        .ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoBairro =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoBairro.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoMunicipio =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoMunicipio.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoUF =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoUF.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoReferencia =
                        GrvPersistencia.EnderecoLocalizacaoVeiculoReferencia.ToUpperTrim().ToNullIfEmpty(),

                    EnderecoLocalizacaoVeiculoPontoReferencia = GrvPersistencia.EnderecoLocalizacaoVeiculoPontoReferencia
                        .ToUpperTrim().ToNullIfEmpty(),

                    NumeroChave = isObjeto ? null : GrvPersistencia.NumeroChave.ToUpperTrim().ToNullIfEmpty(),

                    EstacionamentoSetor = GrvPersistencia.EstacionamentoSetor.ToUpperTrim().ToNullIfEmpty(),

                    EstacionamentoNumeroVaga = GrvPersistencia.EstacionamentoNumeroVaga.ToUpperTrim().ToNullIfEmpty(),

                    Latitude = GrvPersistencia.Latitude.ToUpperTrim().ToNullIfEmpty(),

                    Longitude = GrvPersistencia.Longitude.ToUpperTrim().ToNullIfEmpty(),

                    VeiculoUF = isObjeto ? null : GrvPersistencia.VeiculoUF.ToUpperTrim().ToNullIfEmpty(),

                    DataHoraRemocao = GrvPersistencia.DataHoraRemocao,

                    LatitudeAcautelamento = GrvPersistencia.LatitudeAcautelamento.ToUpperTrim().ToNullIfEmpty(),

                    LongitudeAcautelamento = GrvPersistencia.LongitudeAcautelamento.ToUpperTrim().ToNullIfEmpty(),

                    FlagComboio = GrvPersistencia.FlagVeiculoNaoUsouReboque,

                    FlagVeiculoNaoIdentificado = isObjeto ? "N" : GrvPersistencia.FlagVeiculoNaoIdentificado,

                    FlagVeiculoSemRegistro = isObjeto ? "N" : GrvPersistencia.FlagVeiculoSemRegistro,

                    FlagVeiculoRoubadoFurtado = isObjeto ? "N" : GrvPersistencia.FlagVeiculoRoubadoFurtado,

                    FlagEstadoLacre = GrvPersistencia.FlagEstadoLacre,

                    FlagVeiculoNaoOstentaPlaca = isObjeto ? "N" : GrvPersistencia.FlagVeiculoNaoOstentaPlaca,

                    Condutor = _mapper.Map<CondutorModel>(GrvPersistencia.Condutor)
                };

                grv.Condutor.Email = grv.Condutor.Email
                    .ToLowerTrim()
                    .ToNullIfEmpty();

                TabelaGenericaModel AssinaturaCondutor = await new TabelaGenericaService(_context)
                    .GetByIdAsync(GrvPersistencia.Condutor.IdentificadorAssinaturaCondutor);

                grv.Condutor.StatusAssinaturaCondutor = AssinaturaCondutor.ValorCadastro;

                if (isObjeto)
                {
                    grv.Condutor.FlagChaveVeiculo = "N";
                    grv.Condutor.NumeroChaveVeiculo = null;
                    grv.StatusOperacaoId = "O";
                    grv.DescricaoObjeto = GrvPersistencia.DescricaoObjeto.ToUpperTrim().ToNullIfEmpty();
                }

                var (numeroFormulario, mensagem) =
                    CreateNumeroProcesso(GrvPersistencia.IdentificadorCliente, GrvPersistencia.NumeroProcesso);

                if (!string.IsNullOrWhiteSpace(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP))
                {
                    EnderecoDTO Endereco = new EnderecoService(_context, _mapper)
                        .GetByCEP(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP
                            .Replace("-", ""));

                    if (Endereco.Mensagem.Erros.Count < 0 && Endereco != null)
                    {
                        grv.EnderecoLocalizacaoVeiculoCEPId = Endereco.IdentificadorCEP;

                        grv.EnderecoLocalizacaoVeiculoLogradouro = Endereco.Logradouro;

                        grv.EnderecoLocalizacaoVeiculoBairro = Endereco.Bairro;

                        grv.EnderecoLocalizacaoVeiculoMunicipio = Endereco.MunicipioPtbr;

                        grv.EnderecoLocalizacaoVeiculoUF = Endereco.UF;
                    }
                }

                if (GrvPersistencia.ListagemEnquadramentoInfracao?.Count > 0)
                {
                    GrvPersistencia.ListagemEnquadramentoInfracao = GrvPersistencia.ListagemEnquadramentoInfracao
                        .OrderBy(x => x.NumeroInfracao)
                        .ToList();

                    GrvPersistencia.ListagemEnquadramentoInfracao
                        .ForEach(x => x.NumeroInfracao = x.NumeroInfracao.ToUpperTrim().ToNullIfEmpty());

                    grv.ListagemEnquadramentoInfracao = _mapper
                        .Map<List<EnquadramentoInfracaoGrvModel>>(GrvPersistencia.ListagemEnquadramentoInfracao);
                }

                if (GrvPersistencia.ListagemLacre?.Count > 0)
                {
                    GrvPersistencia.ListagemLacre = GrvPersistencia.ListagemLacre
                        .ConvertAll(x => x.ToUpperTrim().ToNullIfEmpty())
                        .OrderBy(x => x)
                        .ToList();

                    grv.ListagemLacre = new List<LacreModel>();

                    foreach (string item in GrvPersistencia.ListagemLacre)
                    {
                        grv.ListagemLacre.Add(new LacreModel
                        { UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario, Lacre = item });
                    }
                }

                if (GrvPersistencia.ListagemEquipamentoOpcional?.Count > 0 &&
                    GrvPersistencia.ListagemEquipamentoOpcional is not null)
                {
                    grv.ListagemCondutorEquipamentoOpcional = new List<CondutorEquipamentoOpcionalModel>();

                    CondutorEquipamentoOpcionalModel CondutorEquipamentoOpcional = new();

                    foreach (EquipamentoOpcionalParameters item in GrvPersistencia.ListagemEquipamentoOpcional)
                    {
                        CondutorEquipamentoOpcional = new()
                        {
                            EquipamentoOpcionalId = item.IdentificadorEquipamentoOpcional,

                            FlagPossuiEquipamento = item.FlagPossuiEquipamento,

                            UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario
                        };

                        if (item.FlagPossuiEquipamento == "S")
                        {
                            CondutorEquipamentoOpcional.FlagEquipamentoAvariado = item.FlagEquipamentoAvariado;

                            CondutorEquipamentoOpcional.CodigoAvaria = item.IdentificadorTipoAvaria;
                        }

                        grv.ListagemCondutorEquipamentoOpcional.Add(CondutorEquipamentoOpcional);
                    }
                }

                ClienteDepositoModel ClienteDeposito = _context.ClienteDeposito
                    .Include(x => x.Cliente)
                    .AsNoTracking()
                    .FirstOrDefault(x => x.ClienteId == GrvPersistencia.IdentificadorCliente
                                         && x.DepositoId == GrvPersistencia.IdentificadorDeposito);

                if (ClienteDeposito.FlagCadastrarGrvComStatusOperacaoBloqueado == "S")
                {
                    grv.StatusOperacaoId = "B";
                }

                ResultadoCadastroGrvDTO ResultView = new();

                await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
                {
                    _context.SetUserContextInfo(GrvPersistencia.IdentificadorUsuario);
                    try
                    {
                        if (mensagem != null)
                        {
                            await transaction.RollbackAsync(ct);
                            ResultView.Mensagem = mensagem;
                            return ResultView;
                        }

                        grv.NumeroFormularioGrv = numeroFormulario;

                        await _context.Grv.AddAsync(grv, ct);

                        await _context.SaveChangesAsync(ct);

                        if (GrvPersistencia.IdentificadorMotivoApreensao == 4 && GrvPersistencia.DRFA != null)
                        {
                            var result = await _provider
                                .GetService<DRFAService>()
                                .CreateDRFAGrv(grv.GrvId, GrvPersistencia);
                            if (result.Erros?.Count > 0)
                            {
                                await transaction.RollbackAsync(ct);
                                ResultView.Mensagem = result;
                                return ResultView;
                            }
                        }

                        if ((GrvPersistencia.IdentificadorCliente == 61 ||
                             ClienteDeposito?.Cliente?.FlagClientePossuiCodigoIdentificacao == "S") &&
                            !string.IsNullOrWhiteSpace(GrvPersistencia.CodigoIdentificacaoCliente))
                        {
                            ClienteCodigoIdentificacaoModel ClienteCodigoIdentificacao = new()
                            {
                                GrvId = grv.GrvId,

                                UsuarioCadastroId = GrvPersistencia.IdentificadorUsuario,

                                CodigoIdentificacao = GrvPersistencia.CodigoIdentificacaoCliente.ToUpperTrim()
                            };

                            _context.ClienteCodigoIdentificacao.Add(ClienteCodigoIdentificacao);

                            await _context.SaveChangesAsync(ct);
                        }

                        ResultView.IdentificadorProcesso = grv.GrvId;
                        ResultView.NumeroFormularioProcesso = grv.NumeroFormularioGrv;

                        await transaction.CommitAsync(ct);
                    }
                    catch (Exception)
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                        throw;
                    }
                }

                if (GrvPersistencia.ListagemDocumentoCondutor?.Count > 0)
                {
                    CreateDocumentosCondutor(grv.GrvId, grv.UsuarioCadastroId, GrvPersistencia.ListagemDocumentoCondutor);
                }

                if (GrvPersistencia.ListagemFoto?.Count > 0)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFilesAsync(BucketNomeTabelaOrigemEnum.FotoVeiculoGRV, grv.GrvId, grv.UsuarioCadastroId,
                            GrvPersistencia.ListagemFoto, ct: ct);
                }

                if (GrvPersistencia.DRFA?.ArquivoDoRegistroDoRouboFurto is not null)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFileAsync(BucketNomeTabelaOrigemEnum.DRFAArquivoDeRouboFurto, grv.GrvId, grv.UsuarioCadastroId,
                            GrvPersistencia.DRFA?.ArquivoDoRegistroDoRouboFurto, ct: ct);
                }

                if (GrvPersistencia.DRFA?.RegistroRecuperacao?.ArquivoDeRecuperacao is not null)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFileAsync(BucketNomeTabelaOrigemEnum.DRFAArquivoRegistroRecuperacao, grv.GrvId,
                            grv.UsuarioCadastroId, GrvPersistencia.DRFA.RegistroRecuperacao.ArquivoDeRecuperacao, ct: ct);
                }

                if (GrvPersistencia.ImagemAssinaturaAgente != null)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaAgente, grv.GrvId, grv.UsuarioCadastroId,
                            GrvPersistencia.ImagemAssinaturaAgente, ct: ct);
                }

                if (GrvPersistencia.ImagemAssinaturaCondutor != null)
                {
                    await new BucketService(_context, _httpClientFactory)
                        .SendFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaCondutor, grv.GrvId, grv.UsuarioCadastroId,
                            GrvPersistencia.ImagemAssinaturaCondutor, ct: ct);
                }

                ResultView.Mensagem = MensagemViewHelper.SetCreateSuccess();

                return ResultView;
            }
            catch (Exception ex)
            {
                ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
                if (errorLogger != null)
                {
                    await errorLogger.LogExceptionAsync(
                        $"{nameof(GrvService)}.{nameof(CreateGrvAsync)}",
                        null,
                        ex);
                }

                return new ResultadoCadastroGrvDTO
                {
                    Mensagem = MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao)
                };
            }
        }

        private (string numeroProcesso, MensagemDTO Mensagem) CreateNumeroProcesso(int ClienteId, string NumeroProcesso)
        {
            const int maxLength = 14;

            if (!string.IsNullOrWhiteSpace(NumeroProcesso))
            {
                string numero = NumeroProcesso.Trim().Replace("-", "");

                if (numero.Length > maxLength)
                    return (null, MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NumeroProcessoInvalido));
                if (!numero.IsNumber() || Convert.ToInt64(numero) <= 0)
                    return (null, MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NumeroProcessoInvalido));

                bool exists = _context.Grv.Any(x => x.NumeroFormularioGrv == numero);
                if (exists)
                    return (null, MensagemViewHelper.SetBadRequest("Número do processo já utilizado anteriormente."));
                var partes = NumeroProcesso.Trim().Split('-');

                if (partes.Length == 3 && int.TryParse(partes[1], out int idUsuario))
                {
                    var user = _context.Usuario.AsTracking()
                        .FirstOrDefault(x => x.UsuarioId == idUsuario);

                    if (user is null)
                        return (null, MensagemViewHelper.SetNotFound("Este usuario não existe."));

                    user.NumeroFormularioGrvSequencia += 1;
                }

                return (numero, null);
            }

            ClienteModel client = _context.Cliente.AsTracking().FirstOrDefault(x => x.ClienteId == ClienteId);
            if (client == null)
                return (null, MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.NaoEncontradoCliente));

            client.NumeroFormularioGrvSequencia += 1;
            string numeroFormulario = ClienteId.ToString().ToString()
                                      + DateTime.Now.Year.ToString().Substring(2)
                                      + StringHelper.AddCharToLeft(client.NumeroFormularioGrvSequencia.ToString(), '0',
                                          5);

            if (numeroFormulario.Length > maxLength)
                return (null,
                    MensagemViewHelper.SetInternalServerError(
                        new InvalidOperationException("Número do formulário excedeu o tamanho máximo.")));

            return (numeroFormulario, null);
        }

        private void CreateDocumentosCondutor(int GrvId, int UsuarioId,
            List<CondutorDocumentoParameters> ListagemDocumentoCondutor)
        {
            List<BucketListaCadastroModel> Files = new();

            CondutorDocumentoModel CondutorDocumento;

            foreach (CondutorDocumentoParameters item in ListagemDocumentoCondutor)
            {
                CondutorDocumento = new()
                {
                    GrvId = GrvId,

                    UsuarioCadastroId = UsuarioId,

                    TipoDocumentoIdentificacaoId = item.IdentificadorTipoDocumentoIdentificacao,
                };

                _context.CondutorDocumento.Add(CondutorDocumento);

                _context.SaveChanges();

                Files.Add(new()
                {
                    Id = CondutorDocumento.CondutorDocumentoId,

                    File = item.Imagem
                });
            }

            new BucketService(_context, _httpClientFactory)
                .SendFiles("GRV_DOCCONDUTOR", UsuarioId, Files);
        }

        public MensagemDTO CreateDocumentosCondutor(CondutorDocumentoParametersList ListagemDocumentoCondutor)
        {
            MensagemDTO ResultView = ValidateInputGrv(ListagemDocumentoCondutor.IdentificadorProcesso,
                ListagemDocumentoCondutor.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (ListagemDocumentoCondutor.ListagemDocumentoCondutor?.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Nenhuma imagem enviada para a API");
            }

            GrvModel Grv = GetById(ListagemDocumentoCondutor.IdentificadorProcesso);

            if (!new[] { "G", "V", "L", "U", "T", "R", "E", "B", "D", "1", "2", "3", "4" }.Contains(Grv.StatusOperacao
                    .StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite o envio de Fotos. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            CreateDocumentosCondutor(ListagemDocumentoCondutor.IdentificadorProcesso,
                ListagemDocumentoCondutor.IdentificadorUsuario, ListagemDocumentoCondutor.ListagemDocumentoCondutor);

            return MensagemViewHelper.SetCreateSuccess(ListagemDocumentoCondutor.ListagemDocumentoCondutor.Count);
        }

        public MensagemDTO CreateFotos(FotoGrvParameters Fotos)
        {
            MensagemDTO ResultView = ValidateInputGrv(Fotos.IdentificadorProcesso, Fotos.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (Fotos.Fotos.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Nenhuma imagem enviada para a API");
            }

            GrvModel Grv = GetById(Fotos.IdentificadorProcesso);

            if (new[] { "C" }.Contains(Grv.StatusOperacao.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite o envio de Fotos. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            new BucketService(_context, _httpClientFactory)
                .SendFiles("GRVFOTOSVEICCAD", Fotos.IdentificadorProcesso, Fotos.IdentificadorUsuario, Fotos.Fotos);

            return MensagemViewHelper.SetCreateSuccess(Fotos.Fotos.Count);
        }

        public async Task<MensagemDTO> CreateLacresAsync(int GrvId, int UsuarioId, List<string> ListagemLacre,
            CancellationToken ct)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (ListagemLacre.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Informe os Lacres");
            }

            ListagemLacre = LinqHelper
                .GetList(ListagemLacre,
                    LinqHelper.LinqListFlags.Distinct | LinqHelper.LinqListFlags.ToUpper |
                    LinqHelper.LinqListFlags.OrderBy);

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (!new[] { "E", "G", "L", "R", "T", "U", "V" }.Contains(Grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite o cadastro de Lacres. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            List<LacreModel> Lacres = await _context.Lacre
                .Where(x => x.GrvId == GrvId
                            && ListagemLacre.Contains(x.Lacre))
                .AsNoTracking()
                .ToListAsync();

            if (Lacres?.Count > 0)
            {
                List<string> erros = new()
                {
                    $"O(s) seguinte(s) Lacre(s) já estão cadastrados:"
                };

                foreach (LacreModel item in Lacres)
                {
                    erros.Add(item.Lacre);
                }

                return MensagemViewHelper.SetBadRequest(erros);
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    foreach (string Lacre in ListagemLacre)
                    {
                        _context.Lacre.Add(new()
                        {
                            GrvId = GrvId,

                            UsuarioCadastroId = UsuarioId,

                            Lacre = Lacre
                        });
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

            return MensagemViewHelper.SetCreateSuccess(ListagemLacre.Count, "Lacre(s) cadastrado(s) com sucesso");
        }

        public async Task<MensagemDTO> DeleteAssinaturaAgenteAsync(int GrvId, int UsuarioId,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (Grv.StatusOperacao.StatusOperacaoId != "G")
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a exclusão da Imagem da Assinatura do Agente. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TabelaOrigemId == GrvId
                                          && x.BucketNomeTabelaOrigem.Codigo ==
                                          BucketNomeTabelaOrigemEnum.AssinaturaAgente, ct);

            if (BucketArquivo == null)
            {
                return MensagemViewHelper.SetBadRequest("Registro da Imagem da Assinatura do Agente inexistente");
            }

            new BucketService(_context, _httpClientFactory)
                .DeleteFile(BucketArquivo.RepositorioArquivoId);

            return MensagemViewHelper.SetDeleteSuccess();
        }

        public async Task<MensagemDTO> DeleteAssinaturaCondutorAsync(int GrvId, int UsuarioId,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (Grv.StatusOperacao.StatusOperacaoId != "G")
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a exclusão da Imagem da Assinatura do Condutor. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TabelaOrigemId == GrvId
                                          && x.BucketNomeTabelaOrigem.Codigo ==
                                          BucketNomeTabelaOrigemEnum.AssinaturaCondutor, ct);

            if (BucketArquivo == null)
            {
                return MensagemViewHelper.SetBadRequest("Registro da Imagem da Assinatura do Condutor inexistente");
            }

            new BucketService(_context, _httpClientFactory)
                .DeleteFile(BucketArquivo.RepositorioArquivoId);

            return MensagemViewHelper.SetDeleteSuccess();
        }

        public async Task<MensagemDTO> DeleteFotosAsync(int GrvId, int UsuarioId, List<int> ListagemTabelaOrigemId,
            string Tipo = "G", CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (ListagemTabelaOrigemId == null || ListagemTabelaOrigemId.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Informe os Identificadores das Fotos");
            }

            string tipoNormalizado = (Tipo ?? "G").Trim().ToUpperInvariant();
            string codigoTabelaOrigem;
            string[] statusPermitidos;
            int tabelaOrigemId = GrvId;

            switch (tipoNormalizado)
            {
                case "G":
                    codigoTabelaOrigem = BucketNomeTabelaOrigemEnum.FotoVeiculoGRV;
                    statusPermitidos = new[] { "E", "G", "L", "R", "T", "U", "V" };
                    break;

                case "V":
                    bool encontrouEmGgv = await _context.BucketArquivo
                        .AsNoTracking()
                        .AnyAsync(x => ListagemTabelaOrigemId.Contains(x.RepositorioArquivoId)
                                       && x.BucketNomeTabelaOrigem.Codigo == BucketNomeTabelaOrigemEnum.FotoVeiculoGGV, ct);

                    codigoTabelaOrigem = encontrouEmGgv
                        ? BucketNomeTabelaOrigemEnum.FotoVeiculoGGV
                        : BucketNomeTabelaOrigemEnum.FotoVeiculoGRV;
                    statusPermitidos = new[] { "E", "B", "D", "G", "L", "R", "T", "U", "V" };
                    break;

                case "A":
                    codigoTabelaOrigem = BucketNomeTabelaOrigemEnum.AtendimentoFotoResponsavel;
                    statusPermitidos = new[] { "E", "B", "D", "G", "L", "R", "T", "U", "V" };

                    int? atendimentoId = await _context.Atendimento
                        .AsNoTracking()
                        .Where(x => x.GrvId == GrvId)
                        .Select(x => (int?)x.AtendimentoId)
                        .FirstOrDefaultAsync(ct);

                    if (!atendimentoId.HasValue)
                    {
                        return MensagemViewHelper.SetBadRequest("Este Processo não possui um Atendimento cadastrado.");
                    }

                    tabelaOrigemId = atendimentoId.Value;
                    break;

                default:
                    return MensagemViewHelper.SetBadRequest(
                        "Tipo de foto inválido. Informe 'G' (GRV), 'V' (GGV) ou 'A' (Atendimento).");
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (!statusPermitidos.Contains(Grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a exclusão de Fotos. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            List<BucketArquivoModel> BucketArquivos = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .Where(x => x.TabelaOrigemId != tabelaOrigemId
                            && ListagemTabelaOrigemId.Contains(x.RepositorioArquivoId)
                            && x.BucketNomeTabelaOrigem.Codigo == codigoTabelaOrigem)
                .AsNoTracking()
                .ToListAsync(ct);

            if (BucketArquivos?.Count > 0)
            {
                List<string> erros = new()
                {
                    $"A(s) seguinte(s) Fotos não pertencem ao Processo {GrvId}:"
                };

                foreach (BucketArquivoModel BucketArquivo in BucketArquivos)
                {
                    erros.Add(BucketArquivo.RepositorioArquivoId.ToString());
                }

                return MensagemViewHelper.SetBadRequest(erros);
            }

            int totalExcluido = new BucketService(_context, _httpClientFactory)
                .DeleteFiles(codigoTabelaOrigem, ListagemTabelaOrigemId, true);

            return MensagemViewHelper.SetFound(totalExcluido, "Foto(s) excluída(s) com sucesso");
        }

        public async Task<MensagemDTO> DeleteGrvAsync(string NumeroFormularioGrv, string FaturamentoProdutoId,
            int ClienteId, int DepositoId, string Login, string Senha, CancellationToken ct = default)
        {
            UsuarioDTO Usuario = await new UsuarioService(_context, _mapper)
                .GetByCredentialsAsync(Login, Senha);

            if (Usuario.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return Usuario.Mensagem;
            }

            MensagemDTO ResultView = ValidateInputGrv(NumeroFormularioGrv, FaturamentoProdutoId, ClienteId, DepositoId,
                Usuario.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaturamentoProdutoId == FaturamentoProdutoId
                                          && x.ClienteId == ClienteId
                                          && x.DepositoId == DepositoId
                                          && x.NumeroFormularioGrv == NumeroFormularioGrv, cancellationToken: ct);

            return await DeleteGrvAsync(Grv.GrvId, Usuario.IdentificadorUsuario, ct);
        }

        public async Task<MensagemDTO> DeleteInfracaoAsync(int grvId, int infracaoId, CancellationToken ct = default)
        {
            if (grvId <= 0)
                return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorGrvInvalido);
            if (infracaoId <= 0)
                return MensagemViewHelper.SetBadRequest("Identificador da infração inválido.");
            EnquadramentoInfracaoGrvModel infracao = await _context.EnquadramentoInfracaoGrv
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.EnquadramentoInfracaoId == infracaoId && x.GrvId == grvId, ct);
            if (infracao == null)
                return MensagemViewHelper.SetBadRequest("Infração não encontrada ou não pertence a este processo.");
            GrvModel grv = await GetStatusByIdAsync(grvId, ct);
            if (grv == null)
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);

            if (!new[] { "E", "G", "L", "R", "T", "U", "V" }.Contains(grv.StatusOperacaoId))
                return MensagemViewHelper.SetBadRequest(
                    $"O status atual deste processo não permite a exclusão de infração. Status atual: {grv.StatusOperacao?.Descricao}");

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    _context.EnquadramentoInfracaoGrv.Remove(infracao);
                    await _context.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync(ct);
                    return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                }
            }

            return MensagemViewHelper.SetDeleteSuccess(1, "Infração excluída com sucesso.");
        }

        public async Task<MensagemDTO> DeleteGrvAsync(int GrvId, string Login, string Senha,
            CancellationToken ct = default)
        {
            UsuarioDTO Usuario = await _provider.GetService<UsuarioService>()
                .GetByCredentialsAsync(Login, Senha);
            // UsuarioDTO Usuario = await new UsuarioService(_context, _mapper)
            // .GetByCredentialsAsync(Login, Senha);

            if (Usuario.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return Usuario.Mensagem;
            }
            else if (GrvId <= 0)
            {
                return MensagemViewHelper.SetBadRequest(MensagemPadraoEnum.IdentificadorGrvInvalido);
            }

            MensagemDTO ResultView = ValidateInputGrv(GrvId, Usuario.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            return await DeleteGrvAsync(GrvId, Usuario.IdentificadorUsuario, ct);
        }

        private async Task<MensagemDTO> DeleteGrvAsync(int GrvId, int UsuarioId, CancellationToken ct)
        {
            MensagemDTO ResultView = new();

            UsuarioPermissaoModel UsuarioPermissao = await _context.UsuarioPermissao
                .Include(x => x.TipoPermissao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UsuarioId == UsuarioId
                                          && x.TipoPermissao.Codigo == "EXCLUSAOGRV", cancellationToken: ct);

            if (UsuarioPermissao == null)
            {
                return MensagemViewHelper.SetUnauthorized("Usuário não possui permissão para excluir Processos");
            }

            GrvModel Grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.ListagemCondutorDocumento)
                .Include(x => x.Atendimento)
                .Include(x => x.Liberacao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId, cancellationToken: ct);

            if (Grv == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
            }
            else if (!new[] { "M", "P", "G", "V" }.Contains(Grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a exclusão. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            List<FaturamentoModel> Faturamentos = null;

            if (Grv.Atendimento != null)
            {
                Faturamentos = _context.Faturamento
                    .Include(x => x.ListagemBoleto)
                    .Where(x => x.AtendimentoId == Grv.Atendimento.AtendimentoId)
                    .AsNoTracking()
                    .ToList();
            }

            await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct);

            try
            {
                _context.SetUserContextInfo(UsuarioId);

                if (Grv.Liberacao != null)
                {
                    await _context.Liberacao
                        .Where(x => x.LiberacaoId == Grv.LiberacaoId)
                        .DeleteAsync(ct);
                }

                new ExclusaoHierarquicaService(_context).Iniciar("tb_dep_grv", "id_grv", GrvId);

                await _context.SaveChangesAsync(ct);

                await transaction.CommitAsync(ct);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(ct);

                return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
            }

            new BucketService(_context, _httpClientFactory)
                .DeleteFiles(BucketNomeTabelaOrigemEnum.FotoVeiculoGRV, GrvId);

            new BucketService(_context, _httpClientFactory)
                .DeleteFiles(BucketNomeTabelaOrigemEnum.FotoVeiculoGGV, GrvId);

            if (Grv.ListagemCondutorDocumento?.Count > 0)
            {
                new BucketService(_context, _httpClientFactory)
                    .DeleteFiles(BucketNomeTabelaOrigemEnum.DocumentoCondutor, Grv.ListagemCondutorDocumento
                        .Select(x => x.CondutorDocumentoId)
                        .ToList());
            }

            if (Grv.Atendimento != null)
            {
                new BucketService(_context, _httpClientFactory)
                    .DeleteFiles(BucketNomeTabelaOrigemEnum.AtendimentoFotoResponsavel, Grv.Atendimento.AtendimentoId);

                if (Faturamentos?.Count > 0)
                {
                    foreach (FaturamentoModel Faturamento in Faturamentos)
                    {
                        if (Faturamento.ListagemBoleto?.Count > 0)
                        {
                            foreach (BoletoModel FaturamentoBoleto in Faturamento.ListagemBoleto)
                            {
                                new BucketService(_context, _httpClientFactory)
                                    .DeleteFiles(BucketNomeTabelaOrigemEnum.Boleto,
                                        FaturamentoBoleto.FaturamentoBoletoId);
                            }
                        }
                    }
                }
            }

            return MensagemViewHelper.SetOk("Processo excluído com sucesso");
        }



        public async Task<MensagemDTO> AtualizarSituacaoAsync(AtualizarSituacaoParameters parameters, CancellationToken ct = default)
        {
            if (parameters == null)
            {
                return MensagemViewHelper.SetBadRequest("Informe os dados para atualização da situação");
            }

            MensagemDTO ResultView = ValidateInputGrv(parameters.IdentificadorProcesso, parameters.IdentificadorUsuario);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            string statusDestino = parameters.StatusId?.ToUpperTrim();

            if (!new[] { "B", "C", "D" }.Contains(statusDestino))
            {
                return MensagemViewHelper.SetBadRequest("Status de destino inválido. Informe 'B' (Bloqueado) ou 'C' (Cancelado), ou 'D' (Bloqueado Parcialmente)");
            }

            if (string.IsNullOrWhiteSpace(parameters.DescricaoDoMotivo))
            {
                return MensagemViewHelper.SetBadRequest("Informe a descrição do motivo");
            }

            GrvModel grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.GrvBloqueio)
                .FirstOrDefaultAsync(x => x.GrvId == parameters.IdentificadorProcesso, ct);

            if (grv == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
            }

            string[] statusPermitidos = new[] { "V", "G", "L", "B", "C", "D" };

            if (!statusPermitidos.Contains(grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite bloqueio/cancelamento. Status atual: {grv.StatusOperacao?.Descricao}");
            }

            bool motivoExiste = await _context.GrvBloqueioMotivos
                .AsNoTracking()
                .AnyAsync(x => x.IdGrvBloqueioMotivo == parameters.MotivoId, ct);

            if (!motivoExiste)
            {
                return MensagemViewHelper.SetNotFound("Motivo de bloqueio não encontrado");
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    DateTime agora = DateTime.Now;

                    if (grv.GrvBloqueio != null)
                    {
                        grv.GrvBloqueio.IdStatusOperacaoAnterior = grv.StatusOperacaoId[0];
                        grv.GrvBloqueio.IdGrvBloqueioMotivo = parameters.MotivoId;
                        grv.GrvBloqueio.Motivo = parameters.DescricaoDoMotivo.Trim();
                        grv.GrvBloqueio.IdUsuarioAlteracao = parameters.IdentificadorUsuario;
                        grv.GrvBloqueio.DataAlteracao = agora;
                    }
                    else
                    {
                        GrvBloqueioModel bloqueio = new()
                        {
                            IdGrv = grv.GrvId,
                            IdStatusOperacaoAnterior = grv.StatusOperacaoId[0],
                            IdGrvBloqueioMotivo = parameters.MotivoId,
                            Motivo = parameters.DescricaoDoMotivo.Trim(),
                            IdUsuarioCadastro = parameters.IdentificadorUsuario,
                            DataCadastro = agora
                        };

                        await _context.GrvBloqueio.AddAsync(bloqueio, ct);
                    }

                    grv.StatusOperacaoId = statusDestino;
                    grv.UsuarioAlteracaoId = parameters.IdentificadorUsuario;
                    grv.DataAlteracao = agora;

                    await _context.SaveChangesAsync(ct);

                    await transaction.CommitAsync(ct);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(ct);

                    return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                }
            }

            return MensagemViewHelper.SetUpdateSuccess("Situação do processo atualizada com sucesso");
        }

        public async Task<MensagemDTO> ReverterSituacaoAsync(int GrvId, int UsuarioId, CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.GrvBloqueio)
                .FirstOrDefaultAsync(x => x.GrvId == GrvId, ct);

            if (grv == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
            }

            if (!new[] { "B", "C", "D" }.Contains(grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite reversão de bloqueio/cancelamento. Status atual: {grv.StatusOperacao?.Descricao}");
            }

            if (grv.GrvBloqueio == null)
            {
                return MensagemViewHelper.SetNotFound("Registro de bloqueio/cancelamento não encontrado para este Processo");
            }

            string statusAnterior = grv.GrvBloqueio.IdStatusOperacaoAnterior.ToString().ToUpper();
            string[] statusPermitidos = new[] { "V", "G", "L", "B", "C", "D" };

            if (!statusPermitidos.Contains(statusAnterior))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status anterior ({statusAnterior}) não permite retorno. Apenas os status V, G e L são permitidos");
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    grv.StatusOperacaoId = statusAnterior;
                    grv.UsuarioAlteracaoId = UsuarioId;
                    grv.DataAlteracao = DateTime.Now;

                    _context.GrvBloqueio.Remove(grv.GrvBloqueio);

                    await _context.SaveChangesAsync(ct);

                    await transaction.CommitAsync(ct);
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync(ct);

                    return MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                }
            }

            return MensagemViewHelper.SetUpdateSuccess("Situação do processo revertida com sucesso");
        }
        public async Task<MensagemDTO> DeleteLacresAsync(int GrvId, int UsuarioId, List<int> ListagemIdentificadorLacre,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            if (ListagemIdentificadorLacre.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Informe os Lacres");
            }

            GrvModel Grv = await GetStatusByIdAsync(GrvId, ct);

            if (!new[] { "E", "G", "L", "R", "T", "U", "V" }.Contains(Grv.StatusOperacaoId))
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status atual deste Processo não permite a exclusão de Lacres. Status atual: {Grv.StatusOperacao.Descricao}");
            }

            List<LacreModel> Lacres = await _context.Lacre
                .Where(x => x.GrvId != GrvId
                            && ListagemIdentificadorLacre.Contains(x.LacreId))
                .AsNoTracking()
                .ToListAsync(cancellationToken: ct);

            if (Lacres?.Count > 0)
            {
                List<string> erros = new()
                {
                    $"O(s) seguinte(s) Lacre(s) pertencem à outro Processo:"
                };

                foreach (LacreModel item in Lacres)
                {
                    erros.Add($"Identificador {item.LacreId}");
                }

                return MensagemViewHelper.SetBadRequest(erros);
            }

            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(ct))
            {
                try
                {
                    foreach (int Lacre in ListagemIdentificadorLacre)
                    {
                        await _context.Lacre.DeleteByKeyAsync(ct, Lacre);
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

            return MensagemViewHelper.SetDeleteSuccess(ListagemIdentificadorLacre.Count,
                "Lacre(s) excluído(s) com sucesso");
        }

        public GrvModel GetById(int GrvId)
        {
            return _context.Grv
                .Include(x => x.StatusOperacao)
                .Where(x => x.GrvId == GrvId)
                .AsNoTracking()
                .FirstOrDefault();
        }

        public async Task<GrvModel> GetStatusByIdAsync(int grvId, CancellationToken ct = default)
        {
            return await _context.Grv
                .AsNoTracking()
                .Select(x => new GrvModel
                {
                    GrvId = x.GrvId,
                    StatusOperacaoId = x.StatusOperacaoId,
                    StatusOperacao = new StatusOperacaoModel
                    {
                        Descricao = x.StatusOperacao.Descricao
                    }
                })
                .Where(x => x.GrvId == grvId && x.StatusOperacaoId != "B")
                .FirstOrDefaultAsync(cancellationToken: ct);
        }

        private async Task<GrvModel> GetCompletoByIdAsync(int grvId, CancellationToken ct = default)
        {
            return await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.Deposito)
                .ThenInclude(x => x.Endereco)
                .Include(x => x.Cliente)
                .Include(x => x.Reboque)
                .Include(x => x.Reboquista)
                .Include(x => x.MarcaModelo)
                .Include(x => x.Cor)
                .Include(x => x.MotivoApreensao)
                .Include(x => x.TipoVeiculo)
                .Include(x => x.Condutor)
                .Include(x => x.AutoridadeResponsavel)
                .Include(x => x.ListagemEnquadramentoInfracao)
                .ThenInclude(x => x.EnquadramentoInfracao)
                .Include(x => x.ListagemCondutorEquipamentoOpcional)
                .ThenInclude(x => x.EquipamentoOpcional)
                .Include(x => x.ListagemLacre)
                .Include(x => x.Vistoria)
                .ThenInclude(x => x.VistoriaSituacaoChassi)
                .Include(x => x.Vistoria)
                .ThenInclude(x => x.VistoriaStatus)
                .Include(x => x.ClienteCodigoIdentificacao)
                .Include(x => x.GrvBloqueio)
                .Include(x => x.LeilaoVinculado)
                .ThenInclude(x => x.Leilao)
                .Include(x => x.LeilaoVinculado)
                .ThenInclude(x => x.LeilaoLoteStatus)
                .AsSplitQuery()
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == grvId && x.StatusOperacaoId != "B", cancellationToken: ct);
        }

        public async Task<GrvDTO> GetByIdAsync(int GrvId, int UsuarioId, CancellationToken ct = default)
        {
            MensagemDTO mensagemValidacao = ValidateInputGrv(GrvId, UsuarioId);

            if (mensagemValidacao.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return new GrvDTO { Mensagem = mensagemValidacao };
            }

            GrvModel Grv = await GetCompletoByIdAsync(GrvId, ct);

            if (Grv == null)
            {
                return new GrvDTO
                {
                    Mensagem = MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv)
                };
            }

            mensagemValidacao = ValidateInputGrv(Grv, UsuarioId);

            if (mensagemValidacao.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return new GrvDTO { Mensagem = mensagemValidacao };
            }

            GrvDTO grvDTO = _mapper.Map<GrvDTO>(Grv);

            if (Grv.EnderecoLocalizacaoVeiculoCEPId.HasValue)
            {
                grvDTO.EnderecoLocalizacaoVeiculoCEP = await _context.CEP
                    .AsNoTracking()
                    .Where(c => c.CEPId == Grv.EnderecoLocalizacaoVeiculoCEPId)
                    .Select(c => c.CEP)
                    .FirstOrDefaultAsync(cancellationToken: ct);
            }

            grvDTO.ListagemServicoGgv = (await _provider
                .GetService<FaturamentoService>()
                .ListServicoAssociadoGrvAsync(Grv.GrvId, UsuarioId, ct)).Listagem;

            grvDTO.Mensagem = MensagemViewHelper.SetFound();

            return grvDTO;
        }

        public async Task<GrvViewModelList> GetByNumeroFormularioGrvAsync(string NumeroFormularioGrv,
            string FaturamentoProdutoId, int ClienteId, int DepositoId, int UsuarioId, CancellationToken ct = default)
        {
            GrvViewModelList ResultView = new()
            {
                Mensagem = ValidateInputGrv(NumeroFormularioGrv, FaturamentoProdutoId, ClienteId, DepositoId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .AsNoTracking().Include(grvModel => grvModel.ClienteCodigoIdentificacao)
                .FirstOrDefaultAsync(x => x.NumeroFormularioGrv == NumeroFormularioGrv
                                          && x.ClienteId == ClienteId
                                          && x.DepositoId == DepositoId
                                          && x.FaturamentoProdutoId == FaturamentoProdutoId, cancellationToken: ct);

            if (Grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);

                return ResultView;
            }

            Grv = await GetCompletoByIdAsync(Grv.GrvId, ct);

            ResultView.Mensagem = ValidateInputGrv(Grv, UsuarioId);

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            var grvDTO = _mapper.Map<GrvDTO>(Grv);

            grvDTO.NumeroChave = Grv.NumeroChave;
            grvDTO.EstacionamentoSetor = Grv.EstacionamentoSetor;
            grvDTO.EstacionamentoNumeroVaga = Grv.EstacionamentoNumeroVaga;
            grvDTO.FlagChaveDeposito = Grv.FlagChaveDeposito;
            grvDTO.FlagTransbordo = Grv.FlagTransbordo;
            grvDTO.DataTransbordo = Grv.DataTransbordo;
            grvDTO.CodigoIdentificacaoCliente = Grv.ClienteCodigoIdentificacao?.CodigoIdentificacao;

            // grvDTO.ListagemServicoAssociadoVeiculo = (await _provider
            //     .GetService<FaturamentoService>()
            //     .ListServicoAssociadoTipoVeiculoAsync(Grv.GrvId, UsuarioId)).Listagem;

            grvDTO.ListagemServicoGgv = (await _provider
                .GetService<FaturamentoService>()
                .ListServicoAssociadoGrvAsync(Grv.GrvId, UsuarioId, ct)).Listagem;

            ResultView.Listagem.Add(grvDTO);

            ResultView.Mensagem = MensagemViewHelper.SetFound();

            return ResultView;
        }

        public async Task<ImageListDTO> GetAssinaturaAgenteAsync(int GrvId, int UsuarioId,
            CancellationToken ct = default)
        {
            ImageListDTO ResultView = new()
            {
                Mensagem = ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TabelaOrigemId == GrvId
                                          && x.BucketNomeTabelaOrigem.Codigo ==
                                          BucketNomeTabelaOrigemEnum.AssinaturaAgente, ct);

            if (BucketArquivo == null)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest("Registro da Imagem da Assinatura do Agente inexistente");

                return ResultView;
            }

            return await new BucketService(_context, _httpClientFactory)
                .DownloadFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaAgente, GrvId);
        }

        public async Task<ImageListDTO> GetAssinaturaCondutorAsync(int GrvId, int UsuarioId,
            CancellationToken ct = default)
        {
            ImageListDTO ResultView = new()
            {
                Mensagem = ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            BucketArquivoModel BucketArquivo = await _context.BucketArquivo
                .Include(x => x.BucketNomeTabelaOrigem)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TabelaOrigemId == GrvId
                                          && x.BucketNomeTabelaOrigem.Codigo ==
                                          BucketNomeTabelaOrigemEnum.AssinaturaCondutor, ct);

            if (BucketArquivo == null)
            {
                ResultView.Mensagem =
                    MensagemViewHelper.SetBadRequest("Registro da Imagem da Assinatura do Condutor inexistente");

                return ResultView;
            }

            return await new BucketService(_context, _httpClientFactory)
                .DownloadFileAsync(BucketNomeTabelaOrigemEnum.AssinaturaCondutor, GrvId);
        }

        public async Task<StatusOperacaoListDTO> GetStatusOperacaoByIdAsync(string StatusOperacaoId,
            CancellationToken ct = default)
        {
            StatusOperacaoListDTO ResultView = new();

            if (string.IsNullOrWhiteSpace(StatusOperacaoId))
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Identificador do Status da Operação inválido");

                return ResultView;
            }

            StatusOperacaoModel result = await _context.StatusOperacao
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StatusOperacaoId == StatusOperacaoId.ToUpperTrim().ToNullIfEmpty(), ct);

            if (result != null)
            {
                ResultView.Listagem.Add(result);

                ResultView.Mensagem = MensagemViewHelper.SetFound();
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }

        public async Task<AutoridadeResponsavelListDTO> ListAutoridadesResponsaveisUfOuDepositoAsync(int? depositoId,
            string? UF, string? nomeAutoridade, int skip = 0, int take = 300, CancellationToken ct = default)
        {
            AutoridadeResponsavelListDTO ResultView = new();

            if ((depositoId.HasValue && !string.IsNullOrWhiteSpace(UF)) ||
                (!depositoId.HasValue && string.IsNullOrWhiteSpace(UF)))
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(
                    "Informe apenas um dos parâmetros: depositoId OU UF");
                return ResultView;
            }

            string uf;

            if (!string.IsNullOrWhiteSpace(UF))
            {
                if (!LocalizacaoHelper.IsUF(UF))
                {
                    ResultView.Mensagem = MensagemViewHelper.SetBadRequest("Unidade Federativa inválida");
                    return ResultView;
                }

                uf = UF.Trim().ToUpper();
            }
            else
            {
                var deposito = await _context.Deposito
                    .Include(x => x.Endereco)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.DepositoId == depositoId, ct);

                if (deposito?.Endereco?.UF == null)
                {
                    ResultView.Mensagem = MensagemViewHelper.SetNotFound("Depósito sem UF válida");
                    return ResultView;
                }

                uf = deposito.Endereco.UF.Trim().ToUpper();
            }

            return await ListAutoridadesResponsaveisAsync(uf, nomeAutoridade, skip, take, ct);
        }

        private async Task<AutoridadeResponsavelListDTO> ListAutoridadesResponsaveisAsync(string uf,
            string? nomeAutoridade, int skip, int take, CancellationToken ct = default)
        {
            AutoridadeResponsavelListDTO ResultView = new();

            var query = _context.OrgaoEmissor
                .AsNoTracking()
                .Where(x =>
                    x.UF == uf &&
                    x.FlagAutoridadeResponsavel == "S" &&
                    x.FlagAtivo == "S"
                )
                .SelectMany(x => x.AutoridadesResponsaveis)
                .Distinct();

            if (!string.IsNullOrWhiteSpace(nomeAutoridade))
            {
                nomeAutoridade = nomeAutoridade.Trim().ToUpper();
                query = query.Where(x =>
                    EF.Functions.Like(x.Divisao, $"%{nomeAutoridade}%"));
            }

            if (skip > 0)
                query = query.Skip(skip);
            if (take > 0)
                query = query.Take(take);

            var result = await query
                .ToListAsync(ct);

            if (result == null || result.Count == 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
                return ResultView;
            }

            ResultView.Listagem = _mapper.Map<List<AutoridadeResponsavelDTO>>(result);
            ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);

            return ResultView;
        }

        public async Task<ImageListDTO> ListDocumentosCondutorAsync(int GrvId, int UsuarioId,
            CancellationToken ct = default)
        {
            ImageListDTO ResultView = new()
            {
                Mensagem = ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            List<int> DocumentosCondutor = await _context.CondutorDocumento
                .Where(x => x.GrvId == GrvId)
                .AsNoTracking()
                .Select(x => x.CondutorDocumentoId)
                .ToListAsync(ct);

            return await new BucketService(_context, _httpClientFactory)
                .DownloadFilesAsync("GRV_DOCCONDUTOR", DocumentosCondutor);
        }

        public async Task<EnquadramentoInfracaoListDTO> ListEnquadramentoInfracaoAsync(CancellationToken ct = default)
        {
            EnquadramentoInfracaoListDTO ResultView = new();

            List<EnquadramentoInfracaoModel> result = await _context.EnquadramentoInfracao
                .AsNoTracking()
                .ToListAsync(ct);

            if (result?.Count > 0)
            {
                ResultView.Listagem = _mapper.Map<List<EnquadramentoInfracaoDTO>>(result
                    .OrderBy(x => x.Descricao.Trim())
                    .ToList());

                ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }

        public async Task<TipoRegistroListDTO> ListTipoRegistroAsync(CancellationToken ct = default)
        {
            TipoRegistroListDTO ResultView = new();

            List<TipoRegistroModel> result = await _context.TipoRegistro
                .AsNoTracking()
                .ToListAsync(ct);

            if (result?.Count > 0)
            {
                ResultView.Listagem = _mapper.Map<List<TipoRegistroDTO>>(result
                    .OrderBy(x => x.Descricao.Trim())
                    .ToList());

                ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }

        public async Task<ImageListDTO> ListFotoAsync(int GrvId, int UsuarioId, CancellationToken ct = default)
        {
            ImageListDTO ResultView = new()
            {
                Mensagem = ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            return await new BucketService(_context, _httpClientFactory)
                .DownloadFileAsync(BucketNomeTabelaOrigemEnum.FotoVeiculoGRV, GrvId);
        }

        public async Task<GrvPesquisaDadosMestresDTO> ListItemPesquisaAsync(int UsuarioId,
            CancellationToken ct = default)
        {
            return new()
            {
                ListagemProduto = await _provider
                    .GetService<FaturamentoService>()
                    .ListProdutosAsync(),

                ListagemCliente = await _provider
                    .GetService<ClienteService>()
                    .ListResumeAsync(UsuarioId),

                ListagemDeposito = await _provider
                    .GetService<DepositoService>()
                    .ListResumeAsync(UsuarioId),

                ListagemStatusOperacao = await _provider
                    .GetService<GrvService>()
                    .ListStatusOperacaoAsync(ct),

                //ListagemReboque = await _provider
                //    .GetService<UsuarioService>()
                //    .ListarUsuarioClienteDepositoReboqueSimplificada(UsuarioId),

                //ListagemReboquista = await _provider
                //    .GetService<UsuarioService>()
                //    .ListarUsuarioClienteDepositoReboquistaSimplificada(UsuarioId)
            };
        }

        public async Task<LacreViewModelList> ListLacreAsync(int GrvId, int UsuarioId, CancellationToken ct = default)
        {
            LacreViewModelList ResultView = new()
            {
                Mensagem = ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            List<LacreModel> result = await _context.Lacre
                .Where(x => x.GrvId == GrvId)
                .AsNoTracking()
                .ToListAsync(ct);

            if (result?.Count > 0)
            {
                ResultView.Listagem = _mapper.Map<List<LacreDTO>>(result
                    .OrderBy(x => x.Lacre)
                    .ToList());

                ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }

        public async Task<MotivoApreensaoListDTO> ListMotivoApreensaoAsync(CancellationToken ct = default)
        {
            MotivoApreensaoListDTO ResultView = new();

            List<MotivoApreensaoModel> result = await _context.MotivoApreensao
                .AsNoTracking()
                .ToListAsync(ct);

            if (result?.Count > 0)
            {
                ResultView.Listagem = _mapper.Map<List<MotivoApreensaoDTO>>(result
                    .OrderBy(x => x.Descricao)
                    .ToList());

                ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }


        public async Task<GrvBloqueioMotivosListDTO> ListagemBloqueioMotivosAsync(CancellationToken ct = default)
        {
            var result = await _context.GrvBloqueioMotivos
                .Select (x => new GrvBloqueioMotivosDTO
                {
                    IdGrvBloqueioMotivos = x.IdGrvBloqueioMotivo,
                    Descricao = x.Descricao
                })
                .OrderBy(x => x.Descricao)
                .AsNoTracking()
                .ToListAsync(ct);

            return new GrvBloqueioMotivosListDTO
            {
                Listagem = result,
                Mensagem = result?.Count > 0
                    ? MensagemViewHelper.SetFound(result.Count)
                    : MensagemViewHelper.SetNotFound()
            };
        }


        public async Task<StatusOperacaoListDTO> ListStatusOperacaoAsync(CancellationToken ct)
        {
            StatusOperacaoListDTO ResultView = new();

            List<StatusOperacaoModel> result = await _context.StatusOperacao
                .AsNoTracking()
                .ToListAsync(ct);

            if (result?.Count > 0)
            {
                result = result
                    .OrderBy(x => x.Descricao)
                    .ToList();

                ResultView.Listagem = result;

                ResultView.Mensagem = MensagemViewHelper.SetFound(result.Count);
            }
            else
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound();
            }

            return ResultView;
        }

        public async Task<GrvPesquisaResultListDTO> SearchAsync(GrvPesquisaParameters GrvPesquisa,
            CancellationToken ct = default)
        {
            List<string> erros = new();

            // if (GrvPesquisa.ListagemCodigoProduto?.Count == 0)
            // {
            //     erros.Add("Informe ao menos um Código do Produto");
            // }
            // else
            // {
            // if (GrvPesquisa.ListagemCodigoProduto.Where(string.IsNullOrWhiteSpace).ToList().Count > 0)
            // {
            // erros.Add("Na listagem do Código do Produto, existem itens vazios");
            // }
            // else
            // {
            if (GrvPesquisa.ListagemCodigoProduto != null &&
                GrvPesquisa.ListagemCodigoProduto.Where(string.IsNullOrWhiteSpace).ToList().Count > 0)
            {
                List<string> Produtos = await _context.FaturamentoProduto
                    .Select(x => x.FaturamentoProdutoId)
                    .AsNoTracking()
                    .ToListAsync(ct);

                foreach (string Codigo in GrvPesquisa.ListagemCodigoProduto)
                {
                    if (Produtos.FirstOrDefault(x => x == Codigo.ToUpperTrim().ToNullIfEmpty()) == null)
                    {
                        erros.Add($"{MensagemPadraoEnum.NaoEncontradoFaturamentoProduto}: {Codigo}");
                    }
                }
            }

            // }
            // }
            if (GrvPesquisa.ListagemStatusOperacao?.Any() == true)
            {
                List<string> StatusOperacoes = await _context.StatusOperacao
                    .Select(x => x.StatusOperacaoId)
                    .AsNoTracking()
                    .ToListAsync(ct);

                foreach (string StatusOperacao in GrvPesquisa.ListagemStatusOperacao)
                {
                    if (string.IsNullOrWhiteSpace(StatusOperacao))
                    {
                        continue;
                    }

                    if (StatusOperacoes.FirstOrDefault(x => x == StatusOperacao.ToUpperTrim().ToNullIfEmpty()) == null)
                    {
                        erros.Add($"Status Operação inexistente: {StatusOperacao}");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(GrvPesquisa.NumeroProcesso) &&
                (!NumberHelper.IsNumber(GrvPesquisa.NumeroProcesso) ||
                 Convert.ToInt64(GrvPesquisa.NumeroProcesso) <= 0))
            {
                erros.Add(MensagemPadraoEnum.NumeroProcessoInvalido);
            }

            if (!string.IsNullOrWhiteSpace(GrvPesquisa.FlagVeiculoNaoIdentificado))
            {
                // if (!string.IsNullOrWhiteSpace(GrvPesquisa.PlacaVeiculo))
                // {
                //     erros.Add("Ao informar que o Veículo não possui identificação, não informe a Placa");
                // }

                // if (!string.IsNullOrWhiteSpace(GrvPesquisa.Chassi))
                // {
                //     erros.Add("Ao informar que o Veículo não possui identificação, não informe o Chassi");
                // }
            }
            else
            {
                // if (!string.IsNullOrWhiteSpace(GrvPesquisa.PlacaVeiculo) && !GrvPesquisa.PlacaVeiculo.IsPlaca())
                // {
                //     erros.Add("Placa inválida");
                // }
            }

            if (GrvPesquisa.IdentificadorUsuario <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            //if (!GrvPesquisa.DataInicialRemocao.HasValue)
            //{
            //    var baseDate = GrvPesquisa.DataFinalRemocao ?? DateTime.Now;
            //    GrvPesquisa.DataInicialRemocao = baseDate.AddDays(-180);
            //}

            //if (!GrvPesquisa.DataFinalRemocao.HasValue)
            //{
            //    GrvPesquisa.DataFinalRemocao = DateTime.Now;
            //}

            if (GrvPesquisa.DataInicialRemocao.HasValue && GrvPesquisa.DataFinalRemocao.HasValue)
            {
                if (GrvPesquisa.DataInicialRemocao.Value.Date > GrvPesquisa.DataFinalRemocao.Value.Date)
                {
                    erros.Add("A Data Inicial não pode ser maior do que a Data Final");
                }
                else if ((GrvPesquisa.DataFinalRemocao.Value.Date - GrvPesquisa.DataInicialRemocao.Value.Date).Days >
                         180)
                {
                    erros.Add("O período de pesquisa não pode superar 180 dias");
                }
            }

            GrvPesquisaResultListDTO ResultView = new();

            if (erros.Count > 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetBadRequest(erros);

                return ResultView;
            }

            var query = _context.Grv
                .Where(x =>
                    x.Cliente.UsuariosClientes.Any(uc => uc.UsuarioId == GrvPesquisa.IdentificadorUsuario) &&
                    x.FaturamentoProdutoId == x.FaturamentoProdutoId)
                .AsQueryable();

            #region Filtros

            if (GrvPesquisa.ListagemCodigoProduto?.Any() == true)
                query = query.Where(x => GrvPesquisa.ListagemCodigoProduto.Contains(x.FaturamentoProdutoId));
            if (GrvPesquisa.ListagemStatusOperacao?.Any() == true)
                query = query.Where(x => GrvPesquisa.ListagemStatusOperacao.Contains(x.StatusOperacaoId));
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.NumeroProcesso))
                query = query.Where(x => x.NumeroFormularioGrv == GrvPesquisa.NumeroProcesso);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.CodigoIdentificacaoCliente))
            {
                string codigoIdentificacao = GrvPesquisa.CodigoIdentificacaoCliente.Trim();
                query = query.Where(x =>
                    x.ClienteCodigoIdentificacao != null &&
                    x.ClienteCodigoIdentificacao.CodigoIdentificacao == codigoIdentificacao);
            }

            if (!string.IsNullOrWhiteSpace(GrvPesquisa.PlacaVeiculo))
                query = query.Where(x => x.Placa == GrvPesquisa.PlacaVeiculo);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.Chassi))
                query = query.Where(x => x.Chassi == GrvPesquisa.Chassi);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.FlagVeiculoNaoIdentificado))
                query = query.Where(x => x.FlagVeiculoNaoIdentificado == GrvPesquisa.FlagVeiculoNaoIdentificado);
            if (GrvPesquisa.IdentificadorCliente > 0)
                query = query.Where(x => x.ClienteId == GrvPesquisa.IdentificadorCliente);
            if (GrvPesquisa.IdentificadorDeposito > 0)
                query = query.Where(x => x.DepositoId == GrvPesquisa.IdentificadorDeposito);
            if (GrvPesquisa.DataInicialRemocao.HasValue)
                query = query.Where(x => x.DataHoraRemocao >= GrvPesquisa.DataInicialRemocao.Value);
            if (GrvPesquisa.DataFinalRemocao.HasValue)
                query = query.Where(x => x.DataHoraRemocao <= GrvPesquisa.DataFinalRemocao.Value);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.NomeReboquista))
                query = query.Where(x => x.Reboquista.Nome == GrvPesquisa.NomeReboquista);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.PlacaReboque))
                query = query.Where(x => x.Reboque.Placa == GrvPesquisa.PlacaReboque);
            if (!string.IsNullOrWhiteSpace(GrvPesquisa.Lacre))
                query = query.Where(x => x.ListagemLacre.Any(l => l.Lacre == GrvPesquisa.Lacre));

            #endregion

            var totalCount = await query.CountAsync(ct);

            if (totalCount == 0)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("A pesquisa não retornou registro");

                return ResultView;
            }

            IQueryable<GrvModel> queryPaginada = query.OrderByDescending(x => x.DataCadastro);

            if (GrvPesquisa.Skip is > 0)
                queryPaginada = queryPaginada.Skip(GrvPesquisa.Skip.Value);
            queryPaginada = queryPaginada.Take(GrvPesquisa.Take is > 0 ? GrvPesquisa.Take.Value : 100);

            ResultView.Listagem = await queryPaginada
                .AsNoTracking()
                .Select(x => new GrvPesquisaResultDTO
                {
                    IdentificadorProcesso = x.GrvId,
                    IdentificadorCliente = x.ClienteId,
                    IdentificadorDeposito = x.DepositoId,
                    IdentificadorAtendimento = x.Atendimento != null ? (int?)x.Atendimento.AtendimentoId : null,
                    IdentificadorFaturamento = x.Atendimento != null
                        ? x.Atendimento.ListagemFaturamento.Select(f => (int?)f.FaturamentoId).FirstOrDefault()
                        : null,
                    NumeroProcesso = x.NumeroFormularioGrv,
                    CodigoIdentificacaoCliente = x.ClienteCodigoIdentificacao != null
                        ? x.ClienteCodigoIdentificacao.CodigoIdentificacao
                        : null,
                    Placa = x.Placa,
                    Chassi = x.Chassi,
                    Renavam = x.Renavam,
                    TipoVeiculo = x.TipoVeiculo != null ? x.TipoVeiculo.Descricao : null,
                    MarcaModelo = x.MarcaModelo.MarcaModelo,
                    StatusOperacaoId = x.StatusOperacaoId,
                    StatusOperacao = x.StatusOperacao.Descricao,
                    DataHoraRemocao = x.DataHoraRemocao,
                    DataHoraGuarda = x.DataHoraGuarda,
                    Cliente = x.Cliente.Nome,
                    Deposito = x.Deposito.Nome,
                    DescricaoObjeto = x.DescricaoObjeto,
                    FlagObjetoApreendido =
                        (!string.IsNullOrWhiteSpace(x.DescricaoObjeto) || x.StatusOperacaoId == "O" ||
                         x.StatusOperacaoId == "H")
                            ? "S"
                            : "N"
                })
                .ToListAsync(ct);

            ResultView.Mensagem = MensagemViewHelper.SetFound(totalCount);

            return ResultView;
        }

        public MensagemDTO ValidateInputGrv(int GrvId, int UsuarioId)
        {
            List<string> erros = new();

            if (GrvId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorGrvInvalido);
            }

            if (UsuarioId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            if (erros.Count > 0)
            {
                return MensagemViewHelper.SetBadRequest(erros);
            }

            return ValidateInputGrv(GrvId, UsuarioId, "", "", 0, 0);
        }

        public MensagemDTO ValidateInputGrv(GrvModel Grv, int UsuarioId)
        {
            return ValidateInputGrv(Grv.GrvId, UsuarioId, Grv.NumeroFormularioGrv, Grv.FaturamentoProdutoId,
                Grv.ClienteId, Grv.DepositoId);
        }

        public MensagemDTO ValidateInputGrv(string NumeroFormularioGrv, string FaturamentoProdutoId, int ClienteId,
            int DepositoId, int UsuarioId)
        {
            return ValidateInputGrv(0, UsuarioId, NumeroFormularioGrv, FaturamentoProdutoId, ClienteId, DepositoId);
        }

        private MensagemDTO ValidateInputGrv(int GrvId, int UsuarioId, string NumeroFormularioGrv,
            string FaturamentoProdutoId, int ClienteId, int DepositoId)
        {
            if (!new UsuarioService(_context).IsUserActive(UsuarioId))
            {
                return MensagemViewHelper.SetUnauthorized();
            }

            List<string> erros = new();

            if (GrvId <= 0 && string.IsNullOrWhiteSpace(NumeroFormularioGrv))
            {
                erros.Add("Informe o Identificador ou o Número do Processo");
            }
            else if (GrvId <= 0)
            {
                if (!NumberHelper.IsNumber(NumeroFormularioGrv) || NumeroFormularioGrv.Length > 14 ||
                    Convert.ToInt64(NumeroFormularioGrv) <= 0)
                {
                    erros.Add(MensagemPadraoEnum.NumeroProcessoInvalido);
                }

                if (string.IsNullOrWhiteSpace(FaturamentoProdutoId))
                {
                    erros.Add(MensagemPadraoEnum.InformeCodigoProduto);
                }

                if (ClienteId <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorClienteInvalido);
                }

                if (DepositoId <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorDepositoInvalido);
                }
            }

            if (UsuarioId <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            if (erros.Count > 0)
            {
                return MensagemViewHelper.SetBadRequest(erros);
            }

            if (GrvId <= 0)
            {
                FaturamentoProdutoModel FaturamentoProduto = _context.FaturamentoProduto
                    .AsNoTracking()
                    .FirstOrDefault(x => x.FaturamentoProdutoId == FaturamentoProdutoId);

                if (FaturamentoProduto == null)
                {
                    return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoFaturamentoProduto);
                }

                ClienteModel Cliente = _context.Cliente
                    .AsNoTracking()
                    .FirstOrDefault(x => x.ClienteId == ClienteId);

                if (Cliente == null)
                {
                    return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoCliente);
                }

                DepositoModel Deposito = _context.Deposito
                    .AsNoTracking()
                    .FirstOrDefault(x => x.DepositoId == DepositoId);

                if (Deposito == null)
                {
                    return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoDeposito);
                }

                ClienteDepositoModel ClienteDeposito = _context.ClienteDeposito
                    .AsNoTracking()
                    .FirstOrDefault(x => x.ClienteId == ClienteId
                                         && x.DepositoId == DepositoId);

                if (ClienteDeposito == null)
                {
                    return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoAssociacaoClienteDeposito);
                }
            }

            ViewUsuarioClienteDepositoGrvModel Grv = new();

            if (GrvId > 0)
            {
                Grv = _context.ViewUsuarioClienteDepositoGrv
                    .AsNoTracking()
                    .FirstOrDefault(x => x.GrvId == GrvId);

                if (Grv == null)
                {
                    return MensagemViewHelper.SetUnauthorized(
                        "Usuário não possui acesso ao Processo ou o Processo não existe");
                }
            }
            else
            {
                Grv = _context.ViewUsuarioClienteDepositoGrv
                    .AsNoTracking()
                    .FirstOrDefault(x => x.FaturamentoProdutoCodigo == FaturamentoProdutoId
                                         && x.ClienteId == ClienteId
                                         && x.DepositoId == DepositoId
                                         && x.NumeroFormularioGrv == NumeroFormularioGrv);

                if (Grv == null)
                {
                    return MensagemViewHelper.SetUnauthorized(
                        "Usuário não possui acesso ao Processo ou o Processo não existe");
                }
            }

            return MensagemViewHelper.SetOk();
        }

        public async Task<MensagemDTO> CheckAlteracaoStatusGrvAsync(int GrvId, string StatusOperacaoId, int UsuarioId,
            CancellationToken ct = default)
        {
            MensagemDTO ResultView = ValidateInputGrv(GrvId, UsuarioId);

            if (ResultView.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            GrvModel Grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == GrvId, ct);

            if (Grv == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoGrv);
            }

            StatusOperacaoModel StatusOperacao = await _context.StatusOperacao
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StatusOperacaoId == StatusOperacaoId, ct);

            if (StatusOperacao == null)
            {
                return MensagemViewHelper.SetNotFound(MensagemPadraoEnum.NaoEncontradoStatusOperacao);
            }
            else if (Grv.StatusOperacao.StatusOperacaoId != StatusOperacaoId)
            {
                return MensagemViewHelper.SetBadRequest(
                    $"O Status da Operação foi alterado de \"{Grv.StatusOperacao.Descricao.ToUpper()}\" para \"{StatusOperacao.Descricao.ToUpper()}\"");
            }

            return MensagemViewHelper.SetOk("O Status da Operação não foi alterado");
        }

        public async Task<MensagemDTO> CheckInformacoesPersistenciaAsync(GrvParameters GrvPersistencia,
            CancellationToken ct = default)
        {
            if (GrvPersistencia == null)
            {
                return MensagemViewHelper.SetBadRequest("O Modelo está nulo");
            }

            bool isObjeto = GrvPersistencia.FlagRecolhimentoDeObjeto == "S" ||
                            GrvPersistencia.IdentificadorMotivoApreensao == 8;

            #region Validações de IDs

            List<string> erros = new();

            if (GrvPersistencia.IdentificadorUsuario <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            if (GrvPersistencia.IdentificadorCliente <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorClienteInvalido);
            }

            if (GrvPersistencia.IdentificadorDeposito <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorDepositoInvalido);
            }

            if (GrvPersistencia.IdentificadorTipoVeiculo <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorTipoVeiculoInvalido);
            }

            if (GrvPersistencia.FlagVeiculoNaoUsouReboque == "N")
            {
                if (GrvPersistencia.IdentificadorReboquista <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorReboquistaInvalido);
                }

                if (GrvPersistencia.IdentificadorReboque <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorReboqueInvalido);
                }
            }
            else
            {
                if (GrvPersistencia.IdentificadorReboquista > 0)
                {
                    erros.Add("Ao informar que o Veículo não usou Reboque, não informe o Identificador do Reboquista");
                }

                if (GrvPersistencia.IdentificadorReboque > 0)
                {
                    erros.Add("Ao informar que o Veículo não usou Reboque, não informe o Identificador do Reboque");
                }
            }

            if (GrvPersistencia.IdentificadorAutoridadeResponsavel <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorAutoridadeResponsavelInvalido);
            }

            if (string.IsNullOrWhiteSpace(GrvPersistencia.MatriculaAutoridadeResponsavel))
            {
                erros.Add("Informe a Matrícula da Autoridade Responsável");
            }

            if (GrvPersistencia.FlagRecolhimentoDeObjeto == "N")
            {
                if (GrvPersistencia.IdentificadorCor <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorCorInvalido);
                }

                if (GrvPersistencia.IdentificadorMarcaModelo <= 0)
                {
                    erros.Add(MensagemPadraoEnum.IdentificadorMarcaModeloInvalido);
                }
            }
            else if (GrvPersistencia.FlagRecolhimentoDeObjeto == "S")
            {
                if (string.IsNullOrWhiteSpace(GrvPersistencia.DescricaoObjeto))
                {
                    erros.Add("Informe a Descrição do Objeto");
                }
            }

            if (GrvPersistencia.IdentificadorMotivoApreensao <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorMotivoApreensaoInvalido);
            }

            if (GrvPersistencia.IdentificadorUsuario <= 0)
            {
                erros.Add(MensagemPadraoEnum.IdentificadorUsuarioInvalido);
            }

            if (string.IsNullOrWhiteSpace(GrvPersistencia.CodigoProduto))
            {
                erros.Add("Informe o Código de Produto");
            }

            //if (string.IsNullOrWhiteSpace(GrvPersistencia.NumeroProcesso))
            //{
            //    erros.Add(MensagemPadraoEnum.InformeNumeroProcesso);
            //}
            //else if (!NumberHelper.IsNumber(GrvPersistencia.NumeroProcesso) || Convert.ToInt64(GrvPersistencia.NumeroProcesso) <= 0)
            //{
            //    erros.Add(MensagemPadraoEnum.NumeroProcessoInvalido);
            //}
            if (GrvPersistencia.FlagVeiculoNaoIdentificado == "S")
            {
                // if (!string.IsNullOrWhiteSpace(GrvPersistencia.Placa) ||
                //     !string.IsNullOrWhiteSpace(GrvPersistencia.Chassi))
                // {
                //     erros.Add(
                //         "Ao informar que o Veículo não foi identificado, não se deve informar a Placa nem o Chassi");
                // }
            }
            else if (GrvPersistencia.FlagVeiculoSemRegistro == "S")
            {
                // if (!string.IsNullOrWhiteSpace(GrvPersistencia.Placa))
                // {
                //     erros.Add("Ao informar que o Veículo não possui registro, não se deve informar a Placa");
                // }

                // if (string.IsNullOrWhiteSpace(GrvPersistencia.Chassi))
                // {
                //     erros.Add("Informe o Chassi");
                // } //(GrvPersistencia.Chassi.Length == 17 && !GrvPersistencia.Chassi.IsChassi()
                // else if (GrvPersistencia.Chassi.Length < 6 || GrvPersistencia.Chassi.Length > 24)
                // {
                //     erros.Add("Chassi inválido");
                // }
            }
            else
            {
                // if (!string.IsNullOrWhiteSpace(GrvPersistencia.Placa))
                // {
                //     // if (!GrvPersistencia.Placa.IsPlaca())
                //     // {
                //     //     erros.Add("Placa inválida");
                //     // }
                // }

                // if (!string.IsNullOrWhiteSpace(GrvPersistencia.Chassi))
                // {
                //     if (GrvPersistencia.Chassi.Length < 6 || GrvPersistencia.Chassi.Length > 24)
                //     {
                //         erros.Add("Chassi inválido");
                //     }
                // }
            }

            // if (!string.IsNullOrWhiteSpace(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP))
            // {
            //     if (!LocalizacaoHelper.IsCEP(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP))
            //     {
            //         erros.Add("CEP inválido");
            //     }
            // }

            if (GrvPersistencia.Condutor == null)
            {
                erros.Add("Informe os dados do Condutor");
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.Email)
                    && !EmailHelper.IsEmail(GrvPersistencia.Condutor.Email))
                {
                    erros.Add($"E-mail do Condutor é inválido: {GrvPersistencia.Condutor.Email}");
                }

                if (!string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.Documento))
                {
                    if (!DocumentHelper.IsCPF(GrvPersistencia.Condutor.Documento))
                    {
                        erros.Add("CPF do Condutor inválido");
                    }
                }

                if (GrvPersistencia.Condutor.IdentificadorAssinaturaCondutor < 0)
                {
                    erros.Add("Identificador da Assinatura do Condutor inválido");
                }
                else
                {
                    TabelaGenericaModel AssinaturaCondutor = await new TabelaGenericaService(_context)
                        .GetByIdAsync(GrvPersistencia.Condutor.IdentificadorAssinaturaCondutor);

                    if (AssinaturaCondutor == null)
                    {
                        erros.Add("Identificador da Assinatura do Condutor inválido");
                    }
                }

                if (!string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.TelefoneDDD)
                    && !ContactHelper.IsDDD(GrvPersistencia.Condutor.TelefoneDDD))
                {
                    erros.Add("DDD do Telefone do Condutor inválido");
                }

                if (!string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.Telefone)
                    && !ContactHelper.IsTelephoneOrCellphone(GrvPersistencia.Condutor.Telefone))
                {
                    erros.Add("Telefone do Condutor inválido");
                }

                if (!string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.TelefoneDDD)
                    && string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.Telefone))
                {
                    erros.Add("Ao informar o DDD do Telefone do Condutor é necessário informar o Telefone do Condutor");
                }
                else if (string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.TelefoneDDD)
                         && !string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.Telefone))
                {
                    erros.Add("Ao informar o Telefone do Condutor é necessário informar o DDD do Telefone do Condutor");
                }

                //if (GrvPersistencia.Condutor.FlagChaveVeiculo == "S"
                //    && string.IsNullOrWhiteSpace(GrvPersistencia.Condutor.NumeroChaveVeiculo))
                //{
                //    erros.Add(
                //        "Ao informar que a Chave ficou no Veículo, é necessário informar o Número/Código da Chave");
                //}
            }

            if (GrvPersistencia.ListagemLacre?.Count > 0)
            {
                if (GrvPersistencia.ListagemLacre.ContainsDuplicates())
                {
                    erros.Add("Existem Lacres duplicados");
                }
            }

            if (GrvPersistencia.ListagemEquipamentoOpcional?.Count > 0)
            {
                if (GrvPersistencia.ListagemEquipamentoOpcional.Where(x => x.IdentificadorEquipamentoOpcional <= 0)
                        .ToList().Count > 0)
                {
                    erros.Add("Existe um ou mais Identificador do Equipamento Opcional inválido");
                }

                if (GrvPersistencia.ListagemEquipamentoOpcional.Where(x =>
                        x.FlagEquipamentoAvariado == "S" &&
                        (x.IdentificadorTipoAvaria <= 0 || x.IdentificadorTipoAvaria == null)).ToList().Count > 0)
                {
                    erros.Add("Existe um ou mais Identificador do Tipo de Avaria inválido");
                }
            }

            if (erros.Count > 0)
            {
                return MensagemViewHelper.SetBadRequest(erros);
            }

            #endregion Validações de IDs

            #region Consultas

            if (!await new UsuarioService(_context).IsUserActiveAsync(GrvPersistencia.IdentificadorUsuario))
            {
                return MensagemViewHelper.SetUnauthorized();
            }

            MensagemDTO ResultView = new();


            ClienteModel Cliente = await _context.Cliente
                .Include(x => x.Endereco)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ClienteId == GrvPersistencia.IdentificadorCliente, cancellationToken: ct);

            if (Cliente == null)
            {
                ResultView.AvisosImpeditivos.Add(MensagemPadraoEnum.NaoEncontradoCliente);
            }

            DepositoModel Deposito = await _context.Deposito
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.DepositoId == GrvPersistencia.IdentificadorDeposito, cancellationToken: ct);

            if (Deposito == null)
            {
                ResultView.AvisosImpeditivos.Add(MensagemPadraoEnum.NaoEncontradoDeposito);
            }

            ClienteDepositoModel ClienteDeposito = await _context.ClienteDeposito
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ClienteId == GrvPersistencia.IdentificadorCliente
                                          && x.DepositoId == GrvPersistencia.IdentificadorDeposito,
                    cancellationToken: ct);

            if (ClienteDeposito == null)
            {
                ResultView.AvisosImpeditivos.Add("O Cliente e Depósito informados não são associados");
            }
            else if (ClienteDeposito.FlagCadastrarGrvComStatusOperacaoBloqueado == "S")
            {
                StatusOperacaoModel StatusOperacao = await _context.StatusOperacao
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.StatusOperacaoId == "B", cancellationToken: ct);

                ResultView.AvisosInformativos.Add(
                    $"Esse Processo receberá o Status de Operação {StatusOperacao.Descricao} devido à configuração do Cliente");
            }

            DateTime DataHoraPorDeposito = new DepositoService(_context)
                .GetDataHoraPorDeposito(GrvPersistencia.IdentificadorDeposito);

            if (GrvPersistencia.DataHoraRemocao.Date > DataHoraPorDeposito.Date)
            {
                ResultView.AvisosImpeditivos.Add("A Data da Remoção não pode ser maior do que a Data atual");
            }
            else if (GrvPersistencia.DataHoraRemocao.Hour == 0 && GrvPersistencia.DataHoraRemocao.Minute == 0)
            {
                ResultView.AvisosImpeditivos.Add("A Hora da Remoção não pode ser igual a 00:00");
            }

            TipoVeiculoModel TipoVeiculo = await _context.TipoVeiculo
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TipoVeiculoId == GrvPersistencia.IdentificadorTipoVeiculo,
                    cancellationToken: ct);

            if (TipoVeiculo == null)
            {
                ResultView.AvisosImpeditivos.Add("Tipo do Veículo inexistente");
            }

            if (GrvPersistencia.FlagVeiculoNaoUsouReboque.Equals("N", StringComparison.CurrentCultureIgnoreCase))
            {
                ReboquistaModel Reboquista = await _context.Reboquista
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.ReboquistaId == GrvPersistencia.IdentificadorReboquista,
                        cancellationToken: ct);

                if (Reboquista == null)
                {
                    ResultView.AvisosImpeditivos.Add("Reboquista inexistente");
                }

                ReboqueModel Reboque = await _context.Reboque
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.ReboqueId == GrvPersistencia.IdentificadorReboque,
                        cancellationToken: ct);

                if (Reboque == null)
                {
                    ResultView.AvisosImpeditivos.Add("Reboque inexistente");
                }
            }

            AutoridadeResponsavelModel AutoridadeResponsavel = await _context.AutoridadeResponsavel
                .Include(x => x.OrgaoEmissor)
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                        x.AutoridadeResponsavelId == GrvPersistencia.IdentificadorAutoridadeResponsavel,
                    cancellationToken: ct);

            if (AutoridadeResponsavel == null)
            {
                ResultView.AvisosImpeditivos.Add("Autoridade Responsável não encontrada");
            }
            else if (!string.Equals(
                         AutoridadeResponsavel.OrgaoEmissor.UF?.Trim(),
                         Cliente.Endereco.UF?.Trim(),
                         StringComparison.OrdinalIgnoreCase))
            {
                ResultView.AvisosImpeditivos.Add(
                    $"A Autoridade Responsável ({AutoridadeResponsavel.OrgaoEmissor.UF}) informada não pertence a mesma Unidade Federativa do cadastro do Cliente {Cliente.Nome} ({Cliente.Endereco.UF})");
            }

            if (GrvPersistencia.FlagRecolhimentoDeObjeto == "N")
            {
                CorModel Cor = await _context.Cor
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CorId == GrvPersistencia.IdentificadorCor, cancellationToken: ct);

                if (Cor == null)
                {
                    ResultView.AvisosImpeditivos.Add("Cor não encontrada");
                }

                MarcaModeloModel MarcaModelo = await _context.MarcaModelo
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.MarcaModeloId == GrvPersistencia.IdentificadorMarcaModelo,
                        cancellationToken: ct);

                if (MarcaModelo == null)
                {
                    ResultView.AvisosImpeditivos.Add("Marca/Modelo inexistente");
                }
            }

            MotivoApreensaoModel MotivoApreensao = await _context.MotivoApreensao
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.MotivoApreensaoId == GrvPersistencia.IdentificadorMotivoApreensao,
                    cancellationToken: ct);

            if (MotivoApreensao == null)
            {
                ResultView.AvisosImpeditivos.Add("Motivo de Apreensão inexistente");
            }
            else if (MotivoApreensao.FlagDefault == "S")
            {
                List<IGrouping<string, string>> NumeroInfracao = GrvPersistencia.ListagemEnquadramentoInfracao
                    .Where(x => string.IsNullOrWhiteSpace(x.NumeroInfracao.Trim()))
                    .Select(x => x.NumeroInfracao.Trim())
                    .GroupBy(x => x)
                    .ToList();
                if (GrvPersistencia?.ListagemEnquadramentoInfracao.Count == 0)
                {
                    ResultView.AvisosImpeditivos.Add("Informe o Enquadramento da Infração");
                }
                else
                {
                    if (GrvPersistencia.ListagemEnquadramentoInfracao.ContainsNegativeOrZeroNumbers())
                    {
                        ResultView.AvisosImpeditivos.Add(
                            "Existem Enquadramento da Infração com Identificador inválido");
                    }

                    if (GrvPersistencia.ListagemEnquadramentoInfracao.ContainsDuplicates())
                    {
                        ResultView.AvisosImpeditivos.Add("Existem Enquadramento da Infração duplicados");
                    }
                    else
                    {
                        if (GrvPersistencia.ListagemEnquadramentoInfracao.Exists(x =>
                                x.IdentificadorEnquadramentoInfracao > 0))
                        {
                            List<decimal> ids = GrvPersistencia.ListagemEnquadramentoInfracao
                                .Where(x => x.IdentificadorEnquadramentoInfracao > 0)
                                .Select(x => x.IdentificadorEnquadramentoInfracao)
                                .ToList();

                            int count = _context.EnquadramentoInfracao
                                .Where(x => ids.Contains(x.EnquadramentoInfracaoId))
                                .AsNoTracking()
                                .Count();

                            if (ids.Count != count)
                            {
                                ResultView.AvisosImpeditivos.Add("Existem Enquadramento da Infração inexistentes");
                            }
                        }
                    }

                    if (NumeroInfracao.Count >= 1)
                    {
                        ResultView.AvisosImpeditivos.Add("Existem Número da Infração não informados");
                    }
                }
            }

            FaturamentoProdutoModel Produtos = await _context.FaturamentoProduto
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaturamentoProdutoId == GrvPersistencia.CodigoProduto,
                    cancellationToken: ct);

            if (Produtos == null)
            {
                ResultView.AvisosImpeditivos.Add(MensagemPadraoEnum.NaoEncontradoFaturamentoProduto);
            }

            // if (!string.IsNullOrWhiteSpace(GrvPersistencia.EnderecoLocalizacaoVeiculoCEP))
            // {
            //     if (GrvPersistencia.EnderecoLocalizacaoVeiculoCEP.IsCEP())
            //     {
            //         if (await _context.CEP
            //             .FirstOrDefaultAsync(x => x.CEP == GrvPersistencia.EnderecoLocalizacaoVeiculoCEP.GetNumbers()) == null)
            //         {
            //             ResultView.AvisosImpeditivos.Add("CEP inexistente");
            //         }
            //     }
            // }

            if (GrvPersistencia.ListagemDocumentoCondutor?.Count > 0)
            {
                List<byte> TiposDocumentosIdentificacoes = _context.TipoDocumentoIdentificacao
                    .Where(x => x.FlagPrincipal == "S")
                    .AsNoTracking()
                    .Select(x => x.TipoDocumentoIdentificacaoId)
                    .ToList();

                List<byte> IdentificadorTipoDocumentoIdentificacao = GrvPersistencia.ListagemDocumentoCondutor
                    .Select(x => x.IdentificadorTipoDocumentoIdentificacao)
                    .ToList();

                if (IdentificadorTipoDocumentoIdentificacao.Where(x => TiposDocumentosIdentificacoes.All(y => y != x))
                        .ToList().Count > 0)
                {
                    ResultView.AvisosImpeditivos.Add(
                        "Existem Identificador do Tipo de Documento de Identificação inválido");
                }
            }

            if (!isObjeto && GrvPersistencia.ListagemEquipamentoOpcional?.Count > 0)
            {
                List<decimal> EquipamentoOpcionalIds = GrvPersistencia.ListagemEquipamentoOpcional
                    .Select(x => x.IdentificadorEquipamentoOpcional)
                    .Distinct()
                    .ToList();

                int ListagemEquipamentoOpcionalEncontrada = _context.EquipamentoOpcional
                    .Where(x => EquipamentoOpcionalIds.Contains(x.EquipamentoOpcionalId))
                    .AsNoTracking()
                    .Count();

                if (EquipamentoOpcionalIds.Count != ListagemEquipamentoOpcionalEncontrada)
                {
                    ResultView.AvisosImpeditivos.Add(
                        "A listagem de Equipamento Opcional possui um ou mais Identificador inexistente");
                }
                else if (GrvPersistencia.IdentificadorTipoVeiculo > 0)
                {
                    int CountTipoVeiculoEquipamentoAssociacao = _context.TipoVeiculoEquipamentoAssociacao
                        .Where(x => EquipamentoOpcionalIds.Contains(x.EquipamentoOpcionalId) &&
                                    x.TipoVeiculoId == GrvPersistencia.IdentificadorTipoVeiculo)
                        .AsNoTracking()
                        .Count();

                    if (CountTipoVeiculoEquipamentoAssociacao != ListagemEquipamentoOpcionalEncontrada)
                    {
                        ResultView.AvisosImpeditivos.Add(
                            "A listagem de Equipamento Opcional possui um ou mais Identificador não associado ao Tipo de Veículo");
                    }
                }

                // Verificar duplicidade
                int duplicado = GrvPersistencia.ListagemEquipamentoOpcional
                    .Where(x => x.IdentificadorEquipamentoOpcional > 0)
                    .Select(x => x.IdentificadorEquipamentoOpcional)
                    .GroupBy(x => x)
                    .Where(x => x.Count() > 1)
                    .Count();

                if (duplicado >= 1)
                {
                    ResultView.AvisosImpeditivos.Add("Existe Identificador do Equipamento Opcional duplicado");
                }

                if (GrvPersistencia.ListagemEquipamentoOpcional.Where(x => x.IdentificadorTipoAvaria > 0).ToList()
                        .Count > 0)
                {
                    List<int?> ListagemIdentificadorTipoAvariaIdIds = GrvPersistencia.ListagemEquipamentoOpcional
                        .Where(x => x.IdentificadorTipoAvaria > 0)
                        .Select(x => x.IdentificadorTipoAvaria)
                        .Distinct()
                        .ToList();

                    if (ListagemIdentificadorTipoAvariaIdIds?.Count > 0)
                    {
                        int TipoAvariaIds = _context.TipoAvaria
                            .Where(x => ListagemIdentificadorTipoAvariaIdIds.Contains(x.TipoAvariaId))
                            .AsNoTracking()
                            .Count();

                        if (TipoAvariaIds != ListagemIdentificadorTipoAvariaIdIds?.Count)
                        {
                            ResultView.AvisosImpeditivos.Add(
                                "A listagem de Equipamento Opcional possui um ou mais Identificador de Tipo de Avaria inexistente");
                        }
                    }
                }
            }

            if (!isObjeto)
            {
                var grv = await _context.Grv.AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.ClienteId == GrvPersistencia.IdentificadorCliente &&
                        x.DepositoId == GrvPersistencia.IdentificadorDeposito &&
                        x.FaturamentoProdutoId == GrvPersistencia.CodigoProduto &&
                        x.StatusOperacaoId != "E" &&
                        x.StatusOperacaoId != "7" &&
                        x.StatusOperacaoId != "B" &&
                        x.StatusOperacaoId != "C" &&
                        (
                            (!string.IsNullOrWhiteSpace(GrvPersistencia.Placa) &&
                             x.Placa == GrvPersistencia.Placa)
                            ||
                            (!string.IsNullOrWhiteSpace(GrvPersistencia.Chassi) &&
                             x.Chassi == GrvPersistencia.Chassi)
                        ), cancellationToken: ct);


                if (grv is not null)
                {
                    var isPlacaDuplicada = !string.IsNullOrWhiteSpace(GrvPersistencia.Placa) &&
                                           string.Equals(grv.Placa, GrvPersistencia.Placa,
                                               StringComparison.OrdinalIgnoreCase);
                    var isChassiDuplicado = !string.IsNullOrWhiteSpace(GrvPersistencia.Chassi) &&
                                            string.Equals(grv.Chassi, GrvPersistencia.Chassi,
                                                StringComparison.OrdinalIgnoreCase);

                    switch (isPlacaDuplicada)
                    {
                        case true when isChassiDuplicado:
                            ResultView.AvisosImpeditivos.Add("Esse GRV já existe (Placa e Chassi já cadastrados)");
                            break;
                        case true:
                            ResultView.AvisosImpeditivos.Add("Esse GRV já existe (Placa já cadastrada)");
                            break;
                        default:
                            {
                                ResultView.AvisosImpeditivos.Add(isChassiDuplicado
                                    ? "Esse GRV já existe (Chassi já cadastrado)"
                                    : "Esse GRV já existe");

                                break;
                            }
                    }

                    ResultView.AvisosInformativos.Add($"{grv.GrvId}");
                    ResultView.AvisosInformativos.Add($"{grv.NumeroFormularioGrv}");
                }
            }

            #endregion Consultas

            if (ResultView.AvisosImpeditivos.Count > 0)
            {
                ResultView.HtmlStatusCode = HtmlStatusCodeEnum.BadRequest;
            }
            else
            {
                ResultView.HtmlStatusCode = HtmlStatusCodeEnum.Ok;
            }

            return ResultView;
        }
    }
}