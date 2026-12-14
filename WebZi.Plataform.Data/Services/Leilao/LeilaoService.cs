using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Globalization;
using WebZi.Plataform.CrossCutting.Configuration;
using WebZi.Plataform.CrossCutting.Date;
using WebZi.Plataform.CrossCutting.Documents;
using WebZi.Plataform.CrossCutting.Secutity;
using WebZi.Plataform.CrossCutting.Strings;
using WebZi.Plataform.CrossCutting.Veiculo;
using WebZi.Plataform.CrossCutting.Web;
using WebZi.Plataform.Data.Database;
using WebZi.Plataform.Data.Helper;
using WebZi.Plataform.Data.Mappings.Nfe;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Data.Services.Cliente;
using WebZi.Plataform.Data.Services.Deposito;
using WebZi.Plataform.Data.Services.DetranHub;
using WebZi.Plataform.Data.Services.Faturamento;
using WebZi.Plataform.Data.Services.Localizacao;
using WebZi.Plataform.Data.Services.Report;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Domain.DTO.Generic;
using WebZi.Plataform.Domain.DTO.Leilao;
using WebZi.Plataform.Domain.DTO.Report;
using WebZi.Plataform.Domain.DTO.Sistema;
using WebZi.Plataform.Domain.Enums;
using WebZi.Plataform.Domain.Models.Arrematantes;
using WebZi.Plataform.Domain.Models.GRV;
using WebZi.Plataform.Domain.Models.Leilao;
using WebZi.Plataform.Domain.Options;
using WebZi.Plataform.Domain.Services.GRV;
using WebZi.Plataform.Domain.View.Leilao;
using WebZi.Plataform.Domain.ViewModel.Leilao;
using WebZi.Plataform.Domain.ViewModel.Liberacao;
using WebZi.Plataform.Domain.Views.Usuario;
using WebZi.Plataform.Domain.Views.Veiculos;
using Z.EntityFramework.Plus;

namespace WebZi.Plataform.Data.Services.Leilao
{
    public class LeilaoService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IOptions<DetranHubOptions> _detranHubOptions;
        private readonly IServiceProvider _provider;

        public LeilaoService(AppDbContext context)
        {
            _context = context;
        }

        public LeilaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IOptions<DetranHubOptions> detranHubOptions)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _detranHubOptions = detranHubOptions;
        }

        public LeilaoService(AppDbContext context, IMapper mapper, IHttpClientFactory httpClientFactory,
            IOptions<DetranHubOptions> detranHubOptions, IServiceProvider provider)
        {
            _context = context;
            _mapper = mapper;
            _httpClientFactory = httpClientFactory;
            _detranHubOptions = detranHubOptions;
            _provider = provider;
        }


        public async Task<MensagemDTO> CadastrarArrematanteAsync(CadastrarArrematanteParameters parameters,
            CancellationToken ct)
        {
            MensagemDTO ResultView = new();

            GrvModel Grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.Arrematante)
                .AsTracking()
                .FirstOrDefaultAsync(x => x.GrvId == parameters.IdentificadorProcesso, ct);

            if (parameters.IdentificadorProcesso >= 0 && Grv is null)
            {
                ResultView = MensagemViewHelper.SetBadRequest("Processo não encontrado.");
                return ResultView;
            }

            if (Grv.StatusOperacaoId is not "1" and not "3")
            {
                ResultView = MensagemViewHelper.SetBadRequest(
                    $"Grv não esta no status correto para cadastro de arrematante. Status Atual: {Grv.StatusOperacao.Descricao}, Status Necessário: Pré-Leilão");
                return ResultView;
            }

            if (parameters.DataLeilao < Grv.DataHoraGuarda)
            {
                ResultView =
                    MensagemViewHelper.SetBadRequest(
                        "A data do leilão não pode ser anterior à data de guarda do veículo.");
                return ResultView;
            }

            ArrematantesModel arrematante = new()
            {
                GrvId = parameters.IdentificadorProcesso,
                NumeroProcesso = Grv.NumeroFormularioGrv,
                Nome = parameters.Nome,
                CpfCnpj = parameters.CpfCnpj,
                TelefoneCelular = parameters.TelefoneCelular,
                Email = parameters.Email,
                Logradouro = parameters.Logradouro,
                Numero = parameters.Numero,
                Complemento = parameters.Complemento,
                Bairro = parameters.Bairro,
                Cidade = parameters.Cidade,
                Estado = parameters.Estado,
                Cep = parameters.Cep,
                NomeLeilao = parameters.NomeLeilao,
                NumeroLote = parameters.NumeroLote,
                ValorArrematacao = parameters.ValorArrematacao,
                ValorTaxaAdministrativa = parameters.ValorTaxaAdministrativa,
                ValorOutrasTaxas = parameters.ValorOutrasTaxas,
                ValorComissao = parameters.ValorComissao,
                ValorTotal = parameters.ValorTotal,
                DataLeilao = parameters.DataLeilao,
                DataCadastro = DateTime.Now
            };
            try
            {
                await _context.Arrematantes.AddAsync(arrematante, ct);

                Grv.StatusOperacaoId = "3";
                Grv.DataAlteracao = DateTime.Now;

                await _context.SaveChangesAsync(ct);

                return MensagemViewHelper.SetCreateSuccess("Arrematante cadastrado com sucesso.");
            }
            catch (Exception ex)
            {
                ResultView = MensagemViewHelper.SetInternalServerError(MensagemPadraoEnum.ErroOperacaoPadrao);
                return ResultView;
            }
        }

        public async Task<MensagemDTO> AtualizarArrematanteAsync(AtualizarArrematanteParameters parameters,
            int? usuarioId, CancellationToken ct)
        {
            var arrematante = await _context.Arrematantes
                .Include(x => x.Grv)
                .AsTracking()
                .FirstOrDefaultAsync(x =>
                    (parameters.IdentificadorArrematante > 0 &&
                     x.ArrematanteId == parameters.IdentificadorArrematante) ||
                    (parameters.IdentificadorProcesso.HasValue && parameters.IdentificadorProcesso.Value > 0 &&
                     x.GrvId == parameters.IdentificadorProcesso.Value), ct);

            if (arrematante == null)
            {
                return MensagemViewHelper.SetNotFound("Arrematante não encontrado.");
            }

            arrematante.Nome = parameters.Nome;
            arrematante.CpfCnpj = parameters.CpfCnpj;
            arrematante.TelefoneCelular = parameters.TelefoneCelular;
            arrematante.Email = parameters.Email;
            arrematante.Logradouro = parameters.Logradouro;
            arrematante.Numero = parameters.Numero;
            arrematante.Complemento = parameters.Complemento;
            arrematante.Bairro = parameters.Bairro;
            arrematante.Cidade = parameters.Cidade;
            arrematante.Estado = parameters.Estado;
            arrematante.Cep = parameters.Cep;
            arrematante.NomeLeilao = parameters.NomeLeilao;
            arrematante.NumeroLote = parameters.NumeroLote;
            arrematante.ValorArrematacao = parameters.ValorArrematacao;
            arrematante.ValorTaxaAdministrativa = parameters.ValorTaxaAdministrativa;
            arrematante.ValorOutrasTaxas = parameters.ValorOutrasTaxas;
            arrematante.ValorComissao = parameters.ValorComissao;
            arrematante.ValorTotal = parameters.ValorTotal;
            arrematante.DataLeilao = parameters.DataLeilao;

            try
            {
                await _context.SaveChangesAsync(ct);
                return MensagemViewHelper.SetUpdateSuccess("Arrematante atualizado com sucesso.");
            }
            catch (Exception ex)
            {
                return MensagemViewHelper.SetInternalServerError("Erro ao atualizar arrematante.");
            }
        }

        public async Task<MensagemDTO> DesvincularArrematanteAsync(int identificadorArrematante, int? usuarioId,
            CancellationToken ct)
        {
            var arrematante = await _context.Arrematantes
                .Include(x => x.Grv)
                .AsTracking()
                .FirstOrDefaultAsync(x => x.ArrematanteId == identificadorArrematante, ct);

            if (arrematante == null)
            {
                return MensagemViewHelper.SetNotFound("Arrematante não encontrado.");
            }

            if (arrematante.Grv != null)
            {
                if (arrematante.Grv.StatusOperacaoId == "3" && arrematante.Grv.StatusOperacaoId == "6")
                {
                    arrematante.Grv.StatusOperacaoId = "1";
                }

                arrematante.Grv.UsuarioAlteracaoId = usuarioId;
                arrematante.Grv.DataAlteracao = DateTime.Now;
            }

            _context.Arrematantes.Remove(arrematante);

            try
            {
                if (arrematante != null && arrematante.Grv.StatusOperacaoId == "3" &&
                    arrematante.Grv.StatusOperacaoId == "6" && arrematante.Grv.StatusOperacaoId == "7")
                    await _provider.GetService<AtendimentoService>()
                        .DeleteAtendimentoAsync(arrematante.Grv.NumeroFormularioGrv, usuarioId.Value,
                            arrematante.Grv.ClienteId);

                await _context.SaveChangesAsync(ct);
                return MensagemViewHelper.SetDeleteSuccess("Arrematante desvinculado e excluído com sucesso.");
            }
            catch (Exception ex)
            {
                return MensagemViewHelper.SetInternalServerError("Erro ao atualizar arrematante.");
            }
        }

        public async Task<DesvincularLeilaoResponseDTO> DesvincularLeilaoAsync(int identificadorProcesso, int leilaoId,
            int? usuarioId, CancellationToken ct)
        {
            var grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.LeilaoVinculado)
                .AsTracking()
                .FirstOrDefaultAsync(x => x.GrvId == identificadorProcesso, ct);

            if (grv == null)
            {
                return new DesvincularLeilaoResponseDTO
                {
                    Mensagem = MensagemViewHelper.SetNotFound("Processo não encontrado.")
                };
            }

            if (!new[] { "V", "1"}.Contains(grv.StatusOperacaoId))
            {
                return new DesvincularLeilaoResponseDTO
                {
                    Mensagem = MensagemViewHelper.SetBadRequest("Processo precisa estar em Pré Leilão."),
                    IdentificadorStatusOperacao = grv.StatusOperacaoId,
                    StatusOperacao = grv.StatusOperacao?.Descricao
                };
            }

            LeilaoLoteModel leilaoLote = grv.LeilaoVinculado?
                .FirstOrDefault(x => x.LeilaoId == leilaoId);

            if (leilaoLote == null)
            {
                return new DesvincularLeilaoResponseDTO
                {
                    Mensagem = MensagemViewHelper.SetNotFound("Vínculo do processo com o leilão informado não encontrado."),
                    IdentificadorStatusOperacao = grv.StatusOperacaoId,
                    StatusOperacao = grv.StatusOperacao?.Descricao
                };
            }

            var arrematante = await _context.Arrematantes
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == identificadorProcesso, ct);

            try
            {
                if (arrematante != null)
                {
                    _context.Arrematantes.Remove(arrematante);
                }

                leilaoLote.LeilaoLoteStatusId = 59;
                leilaoLote.UsuarioAlteracaoId = usuarioId;
                leilaoLote.DataHoraAlteracao = DateTime.Now;

                if(grv.StatusOperacaoId is not "V")
                    grv.StatusOperacaoId = "V";

                grv.UsuarioAlteracaoId = usuarioId;
                grv.DataAlteracao = DateTime.Now;

                await _context.SaveChangesAsync(ct);

                string statusOperacaoDescricao = await _context.StatusOperacao
                    .AsNoTracking()
                    .Where(x => x.StatusOperacaoId == grv.StatusOperacaoId)
                    .Select(x => x.Descricao)
                    .FirstOrDefaultAsync(ct);

                return new DesvincularLeilaoResponseDTO
                {
                    Mensagem = MensagemViewHelper.SetUpdateSuccess("Processo desvinculado do leilão com sucesso."),
                    IdentificadorStatusOperacao = grv.StatusOperacaoId,
                    StatusOperacao = statusOperacaoDescricao
                };
            }
            catch (Exception ex)
            {
                ErrorFileLoggerService errorLogger = _provider?.GetService<ErrorFileLoggerService>();
                if (errorLogger != null)
                {
                    await errorLogger.LogExceptionAsync(
                        $"{nameof(LeilaoService)}.{nameof(DesvincularLeilaoAsync)}",
                        $"identificadorProcesso={identificadorProcesso}, leilaoId={leilaoId}, usuarioId={usuarioId}",
                        ex);
                }

                return new DesvincularLeilaoResponseDTO
                {
                    Mensagem = MensagemViewHelper.SetInternalServerError("Erro ao desvincular processo do leilão.")
                };
            }
        }

        public async Task<SelecionarArrematanteDTO> GetArrematantePorProcessoAsync(int identificadorProcesso,
            CancellationToken ct)
        {
            if (identificadorProcesso <= 0)
            {
                return new SelecionarArrematanteDTO
                {
                    Mensagem = MensagemViewHelper.SetBadRequest("Identificador do processo inválido.")
                };
            }

            var grv = await _context.Grv
                .Include(x => x.StatusOperacao)
                .Include(x => x.Cor)
                .Include(x => x.MarcaModelo)
                .Include(x => x.TipoVeiculo)
                .Include(x => x.Cliente)
                .Include(x => x.Deposito)
                .Include(x => x.Arrematante)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == identificadorProcesso, ct);

            if (grv == null)
            {
                return new SelecionarArrematanteDTO
                {
                    Mensagem = MensagemViewHelper.SetNotFound("Processo não encontrado.")
                };
            }

            var statusPermitidos = new[] { "1", "3", "7", "6" };
            if (string.IsNullOrEmpty(grv.StatusOperacaoId) || !statusPermitidos.Contains(grv.StatusOperacaoId))
            {
                return new SelecionarArrematanteDTO
                {
                    Mensagem = MensagemViewHelper.SetBadRequest(
                        $"O processo não está em status válido para consulta de arrematante (Status permitidos: 1, 3, 6 ou 7). Status atual: {grv.StatusOperacao?.Descricao}")
                };
            }

            var resultView = new SelecionarArrematanteDTO
            {
                Processo = MapProcesso(grv),
                Veiculo = MapVeiculo(grv),
                Mensagem = MensagemViewHelper.SetFound()
            };

            if (grv.Arrematante != null)
            {
                resultView.Arrematante = MapArrematante(grv.Arrematante, null);
            }
            else
            {
                var leilaoArrematante = await _context.LeilaoLotesArrematantes
                    .Where(x => x.GrvId == identificadorProcesso)
                    .Select(x => new LeilaoLotesArrematantesModel
                    {
                        NomeArrematante = x.NomeArrematante,
                        Cpf = x.Cpf,
                        Cnpj = x.Cnpj,
                        Fone1 = x.Fone1,
                        Email = x.Email,
                        Logradouro = x.Logradouro,
                        Numero = x.Numero,
                        Complemento = x.Complemento,
                        Bairro = x.Bairro,
                        Cidade = x.Cidade,
                        Estado = x.Estado,
                        Cep = x.Cep,
                        DataHoraCadastro = x.DataHoraCadastro,
                        Leilao = x.Leilao,
                        Lote = x.Lote,
                        Arrematacao = x.Arrematacao,
                        TaxaAdministrativa = x.TaxaAdministrativa,
                        OutrasTaxas = x.OutrasTaxas,
                        Comissao = x.Comissao,
                        ValorTotal = x.ValorTotal,
                        LoteModel = new LeilaoLoteModel
                        {
                            Leilao = new LeilaoModel
                            {
                                DataLeilao = x.LoteModel.Leilao.DataLeilao,
                            },
                        }
                    })
                    .AsNoTracking()
                    .FirstOrDefaultAsync(ct);

                if (leilaoArrematante != null)
                {
                    resultView.Arrematante = MapArrematante(null,leilaoArrematante);
                }
            }

            var atendimento = await _context.Atendimento
                .Include(x => x.UsuarioCadastro)
                .ThenInclude(x => x.Pessoa)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.GrvId == identificadorProcesso, ct);

            if (atendimento != null)
            {
                var usuario = atendimento.UsuarioCadastro;
                string nomeUsuario = null;
                if (usuario?.Pessoa != null)
                {
                    nomeUsuario = $"{usuario.Pessoa.Nome} {usuario.Pessoa.NomeMeio} {usuario.Pessoa.Sobrenome}"
                        .Replace("  ", " ").Trim();
                }

                if (string.IsNullOrWhiteSpace(nomeUsuario))
                {
                    nomeUsuario = usuario?.Login ?? atendimento.ResponsavelNome;
                }

                resultView.Atendimento = new AtendimentoLeilaoDTO
                {
                    ResponsavelAtendimento = nomeUsuario,
                    DataAtendimento = atendimento.DataCadastro
                };
            }

            await ConsultaVeiculoDetranHubAsync(resultView.Veiculo);

            return resultView;
        }

        private static ArrematanteProcessoDTO MapProcesso(GrvModel grv) => new()
        {
            IdentificadorProcesso = grv.GrvId,
            NumeroProcesso = grv.NumeroFormularioGrv,
            StatusOperacaoId = grv.StatusOperacaoId,
            StatusOperacaoDescricao = grv.StatusOperacao?.Descricao
        };

        private static ArrematanteVeiculoDTO MapVeiculo(GrvModel grv) => new()
        {
            Placa = grv.Placa,
            PlacaOstentada = grv.PlacaOstentada,
            Chassi = grv.Chassi,
            Renavam = grv.Renavam,
            MarcaModelo = grv.MarcaModelo?.MarcaModelo,
            Cor = grv.Cor?.Cor,
            TipoVeiculo = grv.TipoVeiculo?.Descricao,
            VeiculoUF = grv.VeiculoUF,
            DataHoraGuarda = grv.DataHoraGuarda,
            ClienteNome = grv.Cliente?.Nome,
            DepositoNome = grv.Deposito?.Nome,
            DepositoEndereco = !string.IsNullOrEmpty(grv.Deposito?.EnderecoMob)
                ? grv.Deposito.EnderecoMob
                : (grv.Deposito != null
                    ? $"{grv.Deposito.Logradouro}{(string.IsNullOrEmpty(grv.Deposito.NumeroEndereco) ? "" : $", {grv.Deposito.NumeroEndereco}")}"
                    : null),
            DepositoTelefone = grv.Deposito?.TelefoneMob
        };

        private static ArrematanteDadosDTO MapArrematante(ArrematantesModel? a, LeilaoLotesArrematantesModel? b)
        {
            if(a is not null)
            {
                return new ArrematanteDadosDTO
                {
                    IdentificadorArrematante = a.ArrematanteId,
                    Nome = a.Nome,
                    CpfCnpj = a.CpfCnpj,
                    TelefoneFixo = null,
                    TelefoneCelular = a.TelefoneCelular,
                    Email = a.Email,
                    Logradouro = a.Logradouro,
                    Numero = a.Numero,
                    Complemento = a.Complemento,
                    Bairro = a.Bairro,
                    Cidade = a.Cidade,
                    Estado = a.Estado,
                    Cep = a.Cep,
                    DataCadastro = a.DataCadastro,
                    Leilao = new ArrematanteLeilaoDTO
                    {
                        NomeLeilao = a.NomeLeilao,
                        NumeroLote = a.NumeroLote,
                        ValorArrematacao = a.ValorArrematacao,
                        ValorTaxaAdministrativa = a.ValorTaxaAdministrativa,
                        ValorOutrasTaxas = a.ValorOutrasTaxas,
                        ValorComissao = a.ValorComissao,
                        ValorTotal = a.ValorTotal,
                        DataLeilao = a.DataLeilao
                    }
                };
            }
            else
            {
                return new ArrematanteDadosDTO
                {
                    Nome = b.NomeArrematante,
                    CpfCnpj = string.IsNullOrEmpty(b.Cpf) ? b.Cnpj : b.Cpf,
                    TelefoneCelular = b.Fone1,
                    Email = b.Email,
                    Logradouro = b.Logradouro,
                    Numero = b.Numero,
                    Complemento = b.Complemento,
                    Bairro = b.Bairro,
                    Cidade = b.Cidade,
                    Estado = b.Estado,
                    Cep = b.Cep,
                    DataCadastro = b.DataHoraCadastro,
                    Leilao = new ArrematanteLeilaoDTO
                    {
                        NomeLeilao = b.Leilao,
                        NumeroLote = b.Lote,
                        ValorArrematacao = b.Arrematacao,
                        ValorTaxaAdministrativa = b.TaxaAdministrativa,
                        ValorOutrasTaxas = b.OutrasTaxas,
                        ValorComissao = b.Comissao,
                        ValorTotal = b.ValorTotal,
                        DataLeilao = DateTime.TryParse(
                            b.LoteModel?.Leilao?.DataLeilao,
                            CultureInfo.GetCultureInfo("pt-BR"),
                            DateTimeStyles.None,
                            out var dataLeilao)
                            ? dataLeilao
                            : null
                        }
                };
            }
            
        }

        private static ArrematanteDadosDTO MapArrematante(ViewLeilaoArrematanteModel a) => new()
        {
            Nome = a.ArrematanteNomeArrematante,
            CpfCnpj = a.ArrematanteCpfCnpj,
            TelefoneFixo = a.ArrematanteTelefoneFixo,
            TelefoneCelular = !string.IsNullOrWhiteSpace(a.ArrematanteTelefoneCelular)
                ? a.ArrematanteTelefoneCelular
                : a.ArrematanteTelefoneFixo,
            Email = a.ArrematanteEmail,
            Logradouro = a.ArrematanteLogradouro,
            Numero = a.ArrematanteNumero,
            Complemento = a.ArrematanteComplemento,
            Bairro = a.ArrematanteBairro,
            Cidade = a.ArrematanteCidade,
            Estado = a.ArrematanteEstado,
            Cep = a.ArrematanteCep,
            Leilao = new ArrematanteLeilaoDTO()
        };

        private async Task ConsultaVeiculoDetranHubAsync(ArrematanteVeiculoDTO veiculo)
        {
            if (veiculo == null || (veiculo.Placa.IsNullOrWhiteSpace() && veiculo.Chassi.IsNullOrWhiteSpace()))
                return;

            var detranHubService = _detranHubOptions != null
                ? new DetranHubService(_httpClientFactory, _mapper, _detranHubOptions)
                : (_httpClientFactory != null && _mapper != null
                    ? new DetranHubService(_httpClientFactory, _mapper)
                    : null);

            if (detranHubService == null)
                return;

            string placa = veiculo.Placa.IsPlaca() ? veiculo.Placa : null;
            string chassi = placa == null ? veiculo.Chassi : null;

            var detranHubResult = await detranHubService.SearchToPlateOrChassi(placa, chassi);
            var veiculoHub = detranHubResult?.Veiculo;
            if (veiculoHub == null)
                return;

            veiculo.AnoFabricacao ??= veiculoHub.AnoFabricacao?.ToString();
            veiculo.AnoModelo ??= veiculoHub.AnoModelo?.ToString();

            if (!string.IsNullOrWhiteSpace(veiculoHub.MarcaModelo))
                veiculo.MarcaModelo = veiculoHub.MarcaModelo;

            if (!string.IsNullOrWhiteSpace(veiculoHub.CorPrimaria))
                veiculo.Cor = veiculoHub.CorPrimaria;

            if (!string.IsNullOrWhiteSpace(veiculoHub.Renavam) && string.IsNullOrWhiteSpace(veiculo.Renavam))
                veiculo.Renavam = veiculoHub.Renavam;

            if (!string.IsNullOrWhiteSpace(veiculoHub.Chassi) && string.IsNullOrWhiteSpace(veiculo.Chassi))
                veiculo.Chassi = veiculoHub.Chassi;

            if (!string.IsNullOrWhiteSpace(veiculoHub.TipoVeiculo) && string.IsNullOrWhiteSpace(veiculo.TipoVeiculo))
                veiculo.TipoVeiculo = veiculoHub.TipoVeiculo;

            if (!string.IsNullOrWhiteSpace(veiculoHub.Uf) && string.IsNullOrWhiteSpace(veiculo.VeiculoUF))
                veiculo.VeiculoUF = veiculoHub.Uf;
        }


        public async Task<GuiaDeclaracaoRetiradaLeilaoDTO> CreateDeclaracaoRetiradaAsync(int GrvId, int UsuarioId,
            CancellationToken ct)
        {
            GuiaDeclaracaoRetiradaLeilaoDTO ResultView = new()
            {
                Mensagem = new GrvService(_context)
                    .ValidateInputGrv(GrvId, UsuarioId)
            };

            if (ResultView.Mensagem.HtmlStatusCode != HtmlStatusCodeEnum.Ok)
            {
                return ResultView;
            }

            var grv = await _context.Grv
                .Where(x => x.GrvId == GrvId)
                .Select(x => new
                {
                    x.GrvId,
                    x.NumeroFormularioGrv,
                    x.StatusOperacaoId,
                    StatusOperacaoDescricao = x.StatusOperacao != null ? x.StatusOperacao.Descricao : null,
                    ClienteNome = x.Cliente != null ? x.Cliente.Nome : null,
                    ClienteEndereco = x.Cliente != null ? x.Cliente.Endereco : null,
                    ClienteNumeroEndereco = x.Cliente != null ? x.Cliente.NumeroEndereco : null,
                    ClienteComplementoEndereco = x.Cliente != null ? x.Cliente.ComplementoEndereco : null,
                    DepositoNome = x.Deposito != null ? x.Deposito.Nome : null,
                    DepositoMunicipio = x.Deposito != null && x.Deposito.Endereco != null
                        ? x.Deposito.Endereco.Municipio
                        : null,
                    MarcaModelo = x.MarcaModelo != null ? x.MarcaModelo.MarcaModelo : null,
                    x.Placa,
                    x.Chassi,
                    x.Renavam,
                    Cor = x.Cor != null ? x.Cor.Cor : null,
                    x.EstacionamentoSetor,
                    x.EstacionamentoNumeroVaga,
                    x.NumeroChave,
                    x.DescricaoObjeto,
                    LiberacaoDataCadastro = x.Liberacao != null ? (DateTime?)x.Liberacao.DataCadastro : null,
                    AtendimentoResponsavelNome = x.Atendimento != null ? x.Atendimento.ResponsavelNome : null,
                    AtendimentoResponsavelDocumento = x.Atendimento != null ? x.Atendimento.ResponsavelDocumento : null,
                    Arrematante = x.Arrematante != null
                        ? new
                        {
                            x.Arrematante.Nome,
                            x.Arrematante.CpfCnpj,
                            x.Arrematante.NomeLeilao,
                            x.Arrematante.NumeroLote,
                            x.Arrematante.DataLeilao,
                            x.Arrematante.ValorTotal
                        }
                        : null
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken: ct);

            if (grv == null)
            {
                ResultView.Mensagem = MensagemViewHelper.SetNotFound("Processo não encontrado.");
                return ResultView;
            }

            if (grv.StatusOperacaoId is not "6" and not "7")
            {
                ResultView.Mensagem = MensagemViewHelper
                    .SetBadRequest(
                        $"O Status atual deste Processo não permite a geração do Documento. Status atual: {grv.StatusOperacaoDescricao}");

                return ResultView;
            }

            var culturaPtBr = CultureInfo.GetCultureInfo("pt-BR");
            DateTime dataAtual = DateTime.Now;

            ResultView.IdentificadorProcesso = grv.GrvId;
            ResultView.NumeroProcesso = grv.NumeroFormularioGrv ?? string.Empty;
            ResultView.Titulo = "DECLARAÇÃO DE RETIRADA DE VEÍCULO ARREMATADO";

            ResultView.ClienteNome = grv.ClienteNome ?? string.Empty;
            if (grv.ClienteEndereco != null)
            {
                ResultView.ClienteEndereco = new EnderecoService(_context, _mapper)
                    .FormatarEndereco(grv.ClienteEndereco, grv.ClienteNumeroEndereco, grv.ClienteComplementoEndereco);

                if (!string.IsNullOrWhiteSpace(grv.ClienteEndereco.CEP))
                {
                    ResultView.ClienteEndereco += $". CEP {grv.ClienteEndereco.CEP}";
                }
            }
            else
            {
                ResultView.ClienteEndereco = string.Empty;
            }

            ResultView.DataEmissao = dataAtual.ToString("dd/MM/yyyy");
            ResultView.HoraEmissao = dataAtual.ToString("HH:mm:ss");
            ResultView.DataHoraEmissao = dataAtual.ToString("dd/MM/yyyy HH:mm:ss");


            if (grv.Arrematante != null)
            {
                string respNome = grv.Arrematante.Nome ?? string.Empty;
                string respDoc = !string.IsNullOrWhiteSpace(grv.Arrematante.CpfCnpj)
                    ? (grv.Arrematante.CpfCnpj.Length == 11
                        ? DocumentHelper.FormatCPF(grv.Arrematante.CpfCnpj)
                        : DocumentHelper.FormatCNPJ(grv.Arrematante.CpfCnpj))
                    : string.Empty;
                string depositoNome = grv.DepositoNome?.ToUpper() ?? string.Empty;

                string nomeLeilao = grv.Arrematante.NomeLeilao;

                string numeroLote = grv.Arrematante.NumeroLote ?? string.Empty;

                DateTime dataRetirada = grv.LiberacaoDataCadastro ?? dataAtual;
                string horaRetiradaStr = dataRetirada.ToString("HH\\hmm");
                string dataRetiradaExtenso = dataRetirada.ToString("dd 'DE' MMMM 'DE' yyyy", culturaPtBr).ToUpper();

                string dataLeilaoStr = string.Empty;
                if (grv.Arrematante.DataLeilao != null)
                {
                    dataLeilaoStr = grv.Arrematante.DataLeilao.Value.ToString("dd/MM/yyyy");
                }

                bool isObjeto = !string.IsNullOrWhiteSpace(grv.DescricaoObjeto);
                ResultView.DescricaoObjeto = grv.DescricaoObjeto;
                ResultView.FlagObjeto = isObjeto ? "S" : "N";
                string termoRetirada = isObjeto ? "o objeto" : "o veículo";

                ResultView.NomeLeilao = nomeLeilao;
                ResultView.TextoDeclaracaoRetirada1 =
                    $"Eu {respNome}, portador(a) do CPF {respDoc}, declaro que às {horaRetiradaStr} do dia " +
                    $"{dataRetiradaExtenso} retirei do Depósito {depositoNome} {termoRetirada}, conforme descrito abaixo, referente  " +
                    $"ao Lote nº {numeroLote}, do Leilão realizado no dia {dataLeilaoStr}.";

                ResultView.NumeroLote = numeroLote;

                if (!isObjeto)
                {
                    var detranHubService = _detranHubOptions != null
                        ? new DetranHubService(_httpClientFactory, _mapper, _detranHubOptions)
                        : (_httpClientFactory != null && _mapper != null
                            ? new DetranHubService(_httpClientFactory, _mapper)
                            : null);
                    if (detranHubService != null)
                    {
                        string placa = !string.IsNullOrWhiteSpace(grv.Placa) && grv.Placa.IsPlaca() ? grv.Placa : null;
                        string chassi = placa == null ? grv.Chassi : null;

                        try
                        {
                            var detranHubResult = await detranHubService.SearchToPlateOrChassi(placa, chassi);

                            if (detranHubResult?.Veiculo != null)
                            {
                                var veiculoHub = detranHubResult.Veiculo;

                                if (!string.IsNullOrWhiteSpace(veiculoHub.MarcaModelo))
                                    ResultView.VeiculoMarcaModelo = veiculoHub.MarcaModelo;

                                if (!string.IsNullOrWhiteSpace(veiculoHub.Placa))
                                    ResultView.VeiculoPlaca = VeiculoHelper.FormatPlaca(veiculoHub.Placa);

                                if (!string.IsNullOrWhiteSpace(veiculoHub.Renavam))
                                    ResultView.VeiculoRenavam = veiculoHub.Renavam;

                                if (!string.IsNullOrWhiteSpace(veiculoHub.Chassi))
                                    ResultView.VeiculoChassi = veiculoHub.Chassi;

                                if (!string.IsNullOrWhiteSpace(veiculoHub.CorPrimaria))
                                    ResultView.VeiculoCor = veiculoHub.CorPrimaria;

                                if (veiculoHub.AnoFabricacao.HasValue)
                                    ResultView.VeiculoAnoFabricacao = veiculoHub.AnoFabricacao.Value.ToString();

                                if (veiculoHub.AnoModelo.HasValue)
                                    ResultView.VeiculoAnoModelo = veiculoHub.AnoModelo.Value.ToString();
                            }
                        }
                        catch
                        {
                            // Fallback seguro caso falhe integração externa
                        }
                    }
                }

                ResultView.VeiculoAno = !string.IsNullOrWhiteSpace(ResultView.VeiculoAnoFabricacao) &&
                                        !string.IsNullOrWhiteSpace(ResultView.VeiculoAnoModelo)
                    ? (ResultView.VeiculoAnoFabricacao == ResultView.VeiculoAnoModelo
                        ? ResultView.VeiculoAnoFabricacao
                        : $"{ResultView.VeiculoAnoFabricacao}/{ResultView.VeiculoAnoModelo}")
                    : (!string.IsNullOrWhiteSpace(ResultView.VeiculoAnoFabricacao)
                        ? ResultView.VeiculoAnoFabricacao
                        : ResultView.VeiculoAnoModelo);

                ResultView.VeiculoMarcaModelo ??= grv.MarcaModelo ?? string.Empty;
                ResultView.VeiculoPlaca ??= !string.IsNullOrWhiteSpace(grv.Placa)
                    ? VeiculoHelper.FormatPlaca(grv.Placa)
                    : string.Empty;
                ResultView.VeiculoRenavam ??= grv.Renavam ?? string.Empty;
                ResultView.VeiculoChassi ??= grv.Chassi ?? string.Empty;
                ResultView.VeiculoCor ??= grv.Cor ?? string.Empty;

                ResultView.GrvEstacionamentoSetor = grv.EstacionamentoSetor ?? string.Empty;
                ResultView.GrvEstacionamentoNumeroVaga = grv.EstacionamentoNumeroVaga ?? string.Empty;
                ResultView.GrvNumeroChave = grv.NumeroChave ?? string.Empty;

                string valorArrematacaoStr = grv.Arrematante.ValorTotal ?? string.Empty;
                ResultView.ValorArrematacao = valorArrematacaoStr;

                if (!string.IsNullOrWhiteSpace(valorArrematacaoStr))
                {
                    ResultView.TextoDeclaracaoRetirada2 =
                        $"Declaro ter arrematado o Lote pelo valor de R$ {valorArrematacaoStr}.";
                }
                else
                {
                    ResultView.TextoDeclaracaoRetirada2 = "Declaro ter arrematado o Lote.";
                }

                string termoRetiradaDoc = isObjeto ? "do objeto" : "do veículo";
                ResultView.TextoDeclaracaoRetirada3 =
                    $"Declaro também que, no ato da retirada {termoRetiradaDoc} no Depósito, recebi os seguintes documentos:\n\n" +
                    "- Nota Fiscal,\n\n" +
                    "- Auto de Leilão";

                string cidade = grv.DepositoMunicipio ?? string.Empty;
                ResultView.CidadeData =
                    $"{cidade.ToUpper()}, {dataAtual.ToString("dd 'DE' MMMM 'DE' yyyy", culturaPtBr).ToUpper()}";

                ResultView.ProprietarioProcurador = respNome;
                ResultView.ProprietarioCpf = respDoc;
            }
            else
            {
                var liberacaoLeilao = await _context.ViewLiberacaoLeilao
                    .Where(x => x.IdGrv == GrvId)
                    .Select(x => new
                    {
                        x.Nome,
                        x.EnderecoCompleto,
                        x.Processo,
                        x.Mensagem1,
                        x.CodigoLote,
                        x.MarcaModelo,
                        x.Placa,
                        x.Renavam,
                        x.Chassi,
                        x.Cor,
                        x.Ano,
                        x.GrvEstacionamentoSetor,
                        x.GrvEstacionamentoNumeroVaga,
                        x.GrvNumeroChave,
                        x.Mensagem2,
                        x.Mensagem3,
                        x.Mensagem4,
                        x.Mensagem5,
                        x.Mensagem6,
                        x.ArrematanteNomeArrematante,
                        x.ArrematanteCpfCnpj
                    })
                    .AsNoTracking()
                    .FirstOrDefaultAsync(cancellationToken: ct);

                if (liberacaoLeilao != null)
                {
                    if (!string.IsNullOrWhiteSpace(liberacaoLeilao.Nome))
                        ResultView.ClienteNome = liberacaoLeilao.Nome;

                    if (!string.IsNullOrWhiteSpace(liberacaoLeilao.EnderecoCompleto))
                        ResultView.ClienteEndereco = liberacaoLeilao.EnderecoCompleto;

                    ResultView.NumeroProcesso = !string.IsNullOrWhiteSpace(liberacaoLeilao.Processo)
                        ? liberacaoLeilao.Processo
                        : ResultView.NumeroProcesso;
                    ResultView.TextoDeclaracaoRetirada1 = liberacaoLeilao.Mensagem1 ?? string.Empty;
                    ResultView.NumeroLote = liberacaoLeilao.CodigoLote ?? string.Empty;
                    ResultView.VeiculoMarcaModelo = liberacaoLeilao.MarcaModelo ?? grv.MarcaModelo ?? string.Empty;
                    ResultView.VeiculoPlaca = liberacaoLeilao.Placa ?? (!string.IsNullOrWhiteSpace(grv.Placa)
                        ? VeiculoHelper.FormatPlaca(grv.Placa)
                        : string.Empty);
                    ResultView.VeiculoRenavam = liberacaoLeilao.Renavam ?? grv.Renavam ?? string.Empty;
                    ResultView.VeiculoChassi = liberacaoLeilao.Chassi ?? grv.Chassi ?? string.Empty;
                    ResultView.VeiculoCor = liberacaoLeilao.Cor ?? grv.Cor ?? string.Empty;
                    ResultView.VeiculoAno = liberacaoLeilao.Ano ?? string.Empty;
                    ResultView.GrvEstacionamentoSetor = liberacaoLeilao.GrvEstacionamentoSetor ??
                                                        grv.EstacionamentoSetor ?? string.Empty;
                    ResultView.GrvEstacionamentoNumeroVaga = liberacaoLeilao.GrvEstacionamentoNumeroVaga ??
                                                             grv.EstacionamentoNumeroVaga ?? string.Empty;
                    ResultView.GrvNumeroChave = liberacaoLeilao.GrvNumeroChave ?? grv.NumeroChave ?? string.Empty;
                    ResultView.TextoDeclaracaoRetirada2 = liberacaoLeilao.Mensagem2 ?? string.Empty;

                    var docs = new List<string>();
                    if (!string.IsNullOrWhiteSpace(liberacaoLeilao.Mensagem3)) docs.Add(liberacaoLeilao.Mensagem3);
                    if (!string.IsNullOrWhiteSpace(liberacaoLeilao.Mensagem4)) docs.Add(liberacaoLeilao.Mensagem4);
                    if (!string.IsNullOrWhiteSpace(liberacaoLeilao.Mensagem5)) docs.Add(liberacaoLeilao.Mensagem5);

                    ResultView.TextoDeclaracaoRetirada3 = docs.Count > 0
                        ? string.Join("\n\n", docs)
                        : "Declaro também que, no ato da retirada do veículo no Depósito, recebi os seguintes documentos:\n\n- Nota Fiscal,\n\n- Auto de Leilão";

                    string cidadeDeposito = grv.DepositoMunicipio?.ToUpper() ?? "RIO DE JANEIRO";
                    ResultView.CidadeData = !string.IsNullOrWhiteSpace(liberacaoLeilao.Mensagem6)
                        ? liberacaoLeilao.Mensagem6
                        : $"{cidadeDeposito}, {dataAtual.ToString("dd 'DE' MMMM 'DE' yyyy", culturaPtBr).ToUpper()}";

                    ResultView.ProprietarioProcurador =
                        liberacaoLeilao.ArrematanteNomeArrematante?.Replace("Proprietário/Procurador: ", "").Trim() ??
                        grv.AtendimentoResponsavelNome ?? string.Empty;
                    ResultView.ProprietarioCpf = liberacaoLeilao.ArrematanteCpfCnpj?.Replace("CPF: ", "").Trim() ??
                                                 (!string.IsNullOrWhiteSpace(grv.AtendimentoResponsavelDocumento)
                                                     ? DocumentHelper.FormatCPF(grv.AtendimentoResponsavelDocumento)
                                                     : string.Empty);
                }
                else
                {
                    ResultView.VeiculoMarcaModelo = grv.MarcaModelo ?? string.Empty;
                    ResultView.VeiculoPlaca = !string.IsNullOrWhiteSpace(grv.Placa)
                        ? VeiculoHelper.FormatPlaca(grv.Placa)
                        : string.Empty;
                    ResultView.VeiculoRenavam = grv.Renavam ?? string.Empty;
                    ResultView.VeiculoChassi = grv.Chassi ?? string.Empty;
                    ResultView.VeiculoCor = grv.Cor ?? string.Empty;
                    ResultView.GrvEstacionamentoSetor = grv.EstacionamentoSetor ?? string.Empty;
                    ResultView.GrvEstacionamentoNumeroVaga = grv.EstacionamentoNumeroVaga ?? string.Empty;
                    ResultView.GrvNumeroChave = grv.NumeroChave ?? string.Empty;
                    ResultView.ProprietarioProcurador = grv.AtendimentoResponsavelNome ?? string.Empty;
                    ResultView.ProprietarioCpf = !string.IsNullOrWhiteSpace(grv.AtendimentoResponsavelDocumento)
                        ? DocumentHelper.FormatCPF(grv.AtendimentoResponsavelDocumento)
                        : string.Empty;
                    string cidadeDeposito = grv.DepositoMunicipio?.ToUpper() ?? "RIO DE JANEIRO";
                    ResultView.CidadeData =
                        $"{cidadeDeposito}, {dataAtual.ToString("dd 'DE' MMMM 'DE' yyyy", culturaPtBr).ToUpper()}";
                    ResultView.TextoDeclaracaoRetirada3 =
                        "Declaro também que, no ato da retirada do veículo no Depósito, recebi os seguintes documentos:\n\n- Nota Fiscal,\n\n- Auto de Leilão";
                }
            }

            var usuario = await _context.ViewUsuario
                .Where(x => x.UsuarioId == UsuarioId)
                .Select(x => new
                {
                    x.NomeCompleto,
                    x.Matricula,
                    x.CpfFormatado,
                    x.Cpf
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken: ct);

            if (usuario != null)
            {
                ResultView.UsuarioNome = usuario.NomeCompleto;
                ResultView.UsuarioMatricula = usuario.Matricula;
                ResultView.UsuarioCpf = !string.IsNullOrWhiteSpace(usuario.CpfFormatado)
                    ? usuario.CpfFormatado
                    : (!string.IsNullOrWhiteSpace(usuario.Cpf) && usuario.Cpf.Length == 11
                        ? DocumentHelper.FormatCPF(usuario.Cpf)
                        : usuario.Matricula);
            }

            ResultView.Mensagem = MensagemViewHelper.SetOk(ResultView.Mensagem, "Documento gerado com sucesso");

            return ResultView;
        }


        public async Task<MensagemDTO> ChangeStatusPreLeilaoAsync(IngressarLoteParameters parameters,
            int IdentificadorUsuario, CancellationToken ct)
        {
            var temIds = parameters.IdentificadoresProcesso != null && parameters.IdentificadoresProcesso.Count > 0;
            var temNumeros = parameters.NumerosDeProcesso != null && parameters.NumerosDeProcesso.Count > 0;

            if (!temIds && !temNumeros)
            {
                return MensagemViewHelper.SetBadRequest(
                    "Nenhum processo informado. Forneça IdentificadoresProcesso ou NumerosDeProcesso.");
            }

            var targetGrvIds = new HashSet<int>();

            if (temIds)
            {
                var resultPorId = await _context.Grv
                    .Select(x => new
                    {
                        x.GrvId,
                        x.NumeroFormularioGrv,
                        x.Placa,
                        x.UsuarioAlteracaoId,
                        x.DataAlteracao,
                        x.StatusOperacaoId
                    })
                    .Where(x => parameters.IdentificadoresProcesso.Contains(x.GrvId))
                    .ToListAsync(ct);

                var idsNaoEncontrados = parameters.IdentificadoresProcesso
                    .Where(id => !resultPorId.Select(x => x.GrvId).Contains(id))
                    .ToList();

                if (idsNaoEncontrados.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes IDs de processo não foram encontrados: {string.Join(", ", idsNaoEncontrados)}"
                    );
                }

                var idsJaEmPreLeilao = resultPorId
                    .Where(x => x.StatusOperacaoId == "1")
                    .Select(x => x.GrvId)
                    .ToList();

                if (idsJaEmPreLeilao.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes IDs de processo já estão em pré-leilão: {string.Join(", ", idsJaEmPreLeilao)}"
                    );
                }

                var idsStatusIncorretos = resultPorId
                    .Where(x => x.StatusOperacaoId != "V")
                    .Select(x => x.GrvId)
                    .ToList();

                if (idsStatusIncorretos.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes IDs de processo não estão no status necessário (V) para inserção ao pré leilão: {string.Join(", ", idsStatusIncorretos)}"
                    );
                }

                foreach (var item in resultPorId)
                {
                    targetGrvIds.Add(item.GrvId);
                }
            }

            if (temNumeros)
            {
                var resultPorNumero = await _context.Grv
                    .Select(x => new
                    {
                        x.GrvId,
                        x.NumeroFormularioGrv,
                        x.Placa,
                        x.UsuarioAlteracaoId,
                        x.DataAlteracao,
                        x.StatusOperacaoId
                    })
                    .Where(x => parameters.NumerosDeProcesso.Contains(x.NumeroFormularioGrv))
                    .ToListAsync(ct);

                var gruposDuplicados = resultPorNumero
                    .GroupBy(x => x.NumeroFormularioGrv)
                    .Where(g => g.Count() > 1)
                    .ToList();

                if (gruposDuplicados.Count > 0)
                {
                    var listaDuplicados = gruposDuplicados.Select(g =>
                    {
                        var detalhes = string.Join(", ",
                            g.Select(x =>
                                $"[ID: {x.GrvId}, Placa: {(string.IsNullOrWhiteSpace(x.Placa) ? "Sem Placa" : x.Placa)}]"));
                        return $"Processo nº {g.Key}: {detalhes}";
                    });

                    return MensagemViewHelper.SetBadRequest(
                        $"Foram encontrados múltiplos GRVs com o mesmo número de processo. Para prosseguir, informe os Identificadores de Processo (IDs). Detalhes: {string.Join(" | ", listaDuplicados)}"
                    );
                }

                var processosNaoEncontrados = parameters.NumerosDeProcesso
                    .Where(p => !resultPorNumero.Select(x => x.NumeroFormularioGrv).Contains(p))
                    .ToList();

                if (processosNaoEncontrados.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes processos não foram encontrados: {string.Join(", ", processosNaoEncontrados)}"
                    );
                }

                var processosJaEmPreLeilao = resultPorNumero
                    .Where(x => x.StatusOperacaoId == "1")
                    .Select(x => x.NumeroFormularioGrv)
                    .Distinct()
                    .ToList();

                if (processosJaEmPreLeilao.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes processos já estão em pré-leilão: {string.Join(", ", processosJaEmPreLeilao)}"
                    );
                }

                var processosStatusIncorretos = resultPorNumero
                    .Where(x => x.StatusOperacaoId != "V")
                    .Select(x => x.NumeroFormularioGrv)
                    .Distinct()
                    .ToList();

                if (processosStatusIncorretos.Count > 0)
                {
                    return MensagemViewHelper.SetBadRequest(
                        $"Os seguintes processos não estão no status necessário (V) para inserção ao pré leilão: {string.Join(", ", processosStatusIncorretos)}"
                    );
                }

                foreach (var item in resultPorNumero)
                {
                    targetGrvIds.Add(item.GrvId);
                }
            }

            if (targetGrvIds.Count == 0)
            {
                return MensagemViewHelper.SetBadRequest("Nenhum processo válido encontrado para atualização.");
            }

            try
            {
                var listaIds = targetGrvIds.ToList();

                await _context.Grv
                    .Where(x => listaIds.Contains(x.GrvId))
                    .ExecuteUpdateAsync(setters => setters
                            .SetProperty(o => o.StatusOperacaoId, "1")
                            .SetProperty(o => o.UsuarioAlteracaoId, IdentificadorUsuario)
                            .SetProperty(o => o.DataAlteracao, DateTime.Now),
                        ct);

                return MensagemViewHelper.SetUpdateSuccess(listaIds.Count == 1
                    ? "Lote inserido em Pré Leilão!"
                    : "Lote(s) inserido(s) em Pré Leilão!");
            }
            catch (Exception ex)
            {
                return MensagemViewHelper.SetInternalServerError("Erro ao atualizar arrematante.");
            }
        }

        public async Task<PreLeilaoListDTO> ListPreLeiloesAsync(ProcessosPreLeilaoParameters parameters)
        {
            var resultView = new PreLeilaoListDTO();

            var erros = ValidarParametros(parameters);
            if (erros.Count > 0)
            {
                resultView.Mensagem = MensagemViewHelper.SetBadRequest(erros);
                return resultView;
            }

            if (!DateTime.TryParseExact(parameters.Data, "dd/MM/yyyy", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime dataBase))
            {
                resultView.Mensagem = MensagemViewHelper.SetBadRequest("A Data informada é inválida");
                return resultView;
            }

            var query = BuildEstoqueQuery(parameters, dataBase);

            var listagem = await query
                .Select(v => new PreLeilaoDTO
                {
                    NumeroFormularioGrv = v.NumeroFormularioGrv,
                    Placa = v.Placa,
                    Chassi = v.Chassi,
                    Renavam = v.Renavam,
                    MarcaModelo = v.MarcaModelo,
                    TipoVeiculo = v.TipoVeiculo,
                    Cor = v.Cor,
                    FlagComboio = v.FlagComboio,
                    DataHoraRemocao = v.DataHoraRemocao,
                    DataHoraGuarda = v.DataHoraGuarda,
                    IdStatusOperacao = v.Status,
                    IdGrv = v.IdGrv,
                    IdTarifaTipoVeiculo = v.IdTarifaTipoVeiculo,
                    IdCliente = v.IdCliente,
                    IdDeposito = v.IdDeposito,
                    IdReboquista = v.IdReboquista,
                    IdReboque = v.IdReboque,
                    IdAutoridadeResponsavel = v.IdAutoridadeResponsavel,
                    IdCor = v.IdCor,
                    IdDetranMarcaModelo = v.IdDetranMarcaModelo,
                    DataCadastro = v.DataCadastro,
                    Municipio = v.Municipio,
                    Uf = v.Uf
                })
                .ToListAsync();

            if (listagem.Count == 0)
            {
                resultView.Mensagem =
                    MensagemViewHelper.SetNotFound("Nenhum processo encontrado para os filtros informados");
                resultView.Listagem = listagem;
                return resultView;
            }

            await EnriquecerComLeilaoAnterior(listagem, parameters.IdLeilao ?? 0);

            resultView.Listagem = listagem;
            resultView.Mensagem = MensagemViewHelper.SetFound(listagem.Count);

            return resultView;
        }


        private static List<string> ValidarParametros(ProcessosPreLeilaoParameters parameters)
        {
            var erros = new List<string>();

            if (parameters.ClienteId <= 0)
                erros.Add("O Identificador do Cliente é obrigatório");

            if (string.IsNullOrWhiteSpace(parameters.Data))
                erros.Add("A Data é obrigatória");

            if (parameters.Sobra == 1)
            {
                if (parameters.Leiloes == null || !parameters.Leiloes.Any(x => !string.IsNullOrWhiteSpace(x)))
                    erros.Add("Ao menos um Leilão deve ser informado quando Sobra for 1");

                if (parameters.Leiloes?.Any(x => !string.IsNullOrWhiteSpace(x)) == true)
                {
                    if (parameters.StatusLote == null || !parameters.StatusLote.Any(s => !string.IsNullOrWhiteSpace(s)))
                        erros.Add("Ao menos um Status de Lote deve ser informado quando Leilões forem informados");
                }
            }

            return erros;
        }

        private static readonly string[] StatusPermitidos = { "V" };

        private IQueryable<ViewEstoqueVeiculosModel> BuildEstoqueQuery(
            ProcessosPreLeilaoParameters parameters,
            DateTime dataBase)
        {
            var query = _context.Set<ViewEstoqueVeiculosModel>()
                .AsNoTracking()
                .Where(x => x.IdCliente == parameters.ClienteId &&
                            StatusPermitidos.Contains(x.Status));

            if (parameters.DepositosIds?.Any() == true)
                query = query.Where(x => parameters.DepositosIds.Contains(x.IdDeposito));

            if (!string.IsNullOrWhiteSpace(parameters.NumeroProcesso))
                query = query.Where(x => x.NumeroFormularioGrv == parameters.NumeroProcesso);

            var diasLimite = Math.Max(parameters.NumDiasPatio, parameters.NumDiasLeilao);
            if (diasLimite > 0)
            {
                // Comparação SARGable (< dia seguinte à meia-noite) para permitir uso de índice em DataHoraGuarda
                var dataLimiteExclusiva = dataBase.Date.AddDays(-diasLimite + 1);
                query = query.Where(x => x.DataHoraGuarda != null &&
                                         x.DataHoraGuarda < dataLimiteExclusiva);
            }

            if (parameters.Sobra == 1)
                query = AplicarFiltroSobra(query, parameters);

            query = query.OrderBy(x => x.NumeroFormularioGrv);

            if (parameters.NumLotes > 0)
                query = query.Take(parameters.NumLotes);

            return query;
        }

        private IQueryable<ViewEstoqueVeiculosModel> AplicarFiltroSobra(
            IQueryable<ViewEstoqueVeiculosModel> query,
            ProcessosPreLeilaoParameters parameters)
        {
            var lotQuery = _context.LeilaoLote
                .Where(l => l.LeilaoLoteStatus.FlagReaproveitavel == "S");

            if (parameters.Leiloes?.Any() == true)
            {
                var validLeiloes = parameters.Leiloes
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .ToList();

                lotQuery = lotQuery.Where(l => validLeiloes.Contains(l.Leilao.Descricao));
            }

            var validStatus = parameters.StatusLote?
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            if (validStatus?.Any() == true)
                lotQuery = lotQuery.Where(l => validStatus.Contains(l.LeilaoLoteStatus.Descricao));

            return query.Where(v => lotQuery.Any(l => l.GrvId == v.IdGrv));
        }

        private async Task EnriquecerComLeilaoAnterior(List<PreLeilaoDTO> listagem, int idLeilaoAtual)
        {
            var grvIds = listagem
                .Select(x => (int?)x.IdGrv)
                .Distinct()
                .ToList();

            var allLots = new List<(int GrvId, int LeilaoId, int LeilaoLoteId, string DescricaoLeilao, string DataLeilao, string DescricaoStatus)>();

            foreach (var chunk in grvIds.Chunk(500))
            {
                var lotsQuery = _context.LeilaoLote
                    .AsNoTracking()
                    .Where(l => chunk.Contains(l.GrvId));

                if (idLeilaoAtual > 0)
                    lotsQuery = lotsQuery.Where(l => l.LeilaoId != idLeilaoAtual);

                var chunkLots = await lotsQuery
                    .Select(l => new
                    {
                        GrvId = l.GrvId!.Value,
                        l.LeilaoId,
                        l.LeilaoLoteId,
                        DescricaoLeilao = l.Leilao.Descricao,
                        DataLeilao = l.Leilao.DataLeilao,
                        DescricaoStatus = l.LeilaoLoteStatus.Descricao
                    })
                    .ToListAsync();

                foreach (var lot in chunkLots)
                {
                    allLots.Add((lot.GrvId, lot.LeilaoId, lot.LeilaoLoteId, lot.DescricaoLeilao, lot.DataLeilao, lot.DescricaoStatus));
                }
            }

            if (allLots.Count == 0)
                return;

            var lastLotsByGrv = allLots
                .GroupBy(l => l.GrvId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(l =>
                            DateTime.TryParseExact(l.DataLeilao, "dd/MM/yyyy",
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                                ? d
                                : DateTime.MinValue)
                        .ThenByDescending(l => l.LeilaoLoteId)
                        .First()
                );

            foreach (var dto in listagem)
            {
                if (!lastLotsByGrv.TryGetValue(dto.IdGrv, out var lastLot))
                    continue;

                dto.IdLeilaoAnterior = lastLot.LeilaoId;
                dto.IdLoteAnterior = lastLot.LeilaoLoteId;
                dto.DescLeilaoAnterior = lastLot.DescricaoLeilao;
                dto.DescStatusLoteAnterior = lastLot.DescricaoStatus;

                if (DateTime.TryParseExact(lastLot.DataLeilao, "dd/MM/yyyy",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataLeilao))
                {
                    dto.DataLeilaoAnterior = dataLeilao;
                }
            }
        }

        public async Task<MensagemDTO> GetAvisosLeilaoAsync(int GrvId, string StatusOperacaoId)
        {
            if (!new[] { "V", "L", "T", "1", "2", "4" }.Contains(StatusOperacaoId))
            {
                return null;
            }

            LeilaoLoteModel LeilaoLote = await _context.LeilaoLote
                .Include(x => x.LeilaoLoteStatus)
                .Include(x => x.Leilao)
                .Include(x => x.Leilao.LeilaoStatus)
                .Include(x => x.Grv)
                .OrderByDescending(x => x.Leilao.DataLeilao.Substring(6, 4) +
                                        x.Leilao.DataLeilao.Substring(3, 2) +
                                        x.Leilao.DataLeilao.Substring(0, 2))
                .ThenByDescending(x => x.LeilaoLoteId)
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.GrvId == GrvId);

            MensagemDTO mensagem = new();

            if (LeilaoLote != null)
            {
                DateTime DataHoraPorDeposito = new DepositoService(_context)
                    .GetDataHoraPorDeposito(LeilaoLote.Grv.DepositoId);

                DateTime dataLeilao = DateTime.ParseExact(LeilaoLote.Leilao.DataLeilao, "dd/MM/yyyy",
                    CultureInfo.InvariantCulture);

                if (DataHoraPorDeposito.Date > dataLeilao.Date &&
                    LeilaoLote.Leilao.LeilaoStatus.Ativo != "I" &&
                    LeilaoLote.LeilaoLoteStatus.ValidaLote == "S")
                {
                    mensagem.AvisosImpeditivos.Add(
                        $"Este Processo está associado ao Leilão {LeilaoLote.Leilao.Descricao}, Data {dataLeilao:dd/MM/yyyy}, Lote {LeilaoLote.NumeroLote}");
                    mensagem.AvisosImpeditivos.Add("CANCELAR");
                }
                else if (LeilaoLote.Leilao.LeilaoStatus.Ativo != "I"
                         && LeilaoLote.LeilaoLoteStatus.ValidaLote == "S")
                {
                    if (new[] { "V", "1" }.Contains(StatusOperacaoId))
                    {
                        mensagem.AvisosImpeditivos.Add(
                            $"Este Processo está associado ao Leilão {LeilaoLote.Leilao.Descricao}, Data {dataLeilao:dd/MM/yyyy}, Lote {LeilaoLote.NumeroLote}, o veículo não pode ser atendido");
                        mensagem.AvisosImpeditivos.Add("CANCELAR_E_ENVIAR_EMAIL");
                    }
                    else if (new[] { "L", "T", "2", "4" }.Contains(StatusOperacaoId)
                             && (dataLeilao.Date - DataHoraPorDeposito.Date).TotalDays <= 1)
                    {
                        mensagem.AvisosImpeditivos.Add(
                            $"Este Processo está associado ao Leilão {LeilaoLote.Leilao.Descricao}, Data {dataLeilao:dd/MM/yyyy}, Lote {LeilaoLote.NumeroLote}, para dar prosseguimento a esta Liberação é necessário acionar a equipe do Leilões");
                        mensagem.AvisosImpeditivos.Add("CANCELAR");
                    }
                }

                if (mensagem.AvisosImpeditivos.Count > 0)
                {
                    return mensagem;
                }
            }

            mensagem.AvisosInformativos.Add("NAO_LEILAO");

            return mensagem;
        }
    }
}