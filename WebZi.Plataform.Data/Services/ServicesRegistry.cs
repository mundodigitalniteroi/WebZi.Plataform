using Microsoft.Extensions.DependencyInjection;
using WebZi.Plataform.Data.Services.Atendimento;
using WebZi.Plataform.Data.Services.AutoridadeDivisoes;
using WebZi.Plataform.Data.Services.Banco;
using WebZi.Plataform.Data.Services.Banco.DAT;
using WebZi.Plataform.Data.Services.Banco.PIX;
using WebZi.Plataform.Data.Services.Cliente;
using WebZi.Plataform.Data.Services.ClienteDeposito;
using WebZi.Plataform.Data.Services.Deposito;
using WebZi.Plataform.Data.Services.DetranHub;
using WebZi.Plataform.Data.Services.Documento;
using WebZi.Plataform.Data.Services.DRFA;
using WebZi.Plataform.Data.Services.Empresa;
using WebZi.Plataform.Data.Services.Faturamento;
using WebZi.Plataform.Data.Services.GGV;
using WebZi.Plataform.Data.Services.Leilao;
using WebZi.Plataform.Data.Services.Liberacao;
using WebZi.Plataform.Data.Services.LiberacaoEspecial;
using WebZi.Plataform.Data.Services.Localizacao;
using WebZi.Plataform.Data.Services.Pessoa;
using WebZi.Plataform.Data.Services.Report;
using WebZi.Plataform.Data.Services.Servico;
using WebZi.Plataform.Data.Services.Sistema;
using WebZi.Plataform.Data.Services.SolicitacaoReboque;
using WebZi.Plataform.Data.Services.Transalvador;
using WebZi.Plataform.Data.Services.Usuario;
using WebZi.Plataform.Data.Services.Veiculo;
using WebZi.Plataform.Data.Services.Vistorias;
using WebZi.Plataform.Data.Services.WebServices;
using WebZi.Plataform.Domain.Services.GRV;

namespace WebZi.Plataform.Data.Services
{
    public static class ServicesRegistry
    {
        public static void RegisterServices(this IServiceCollection services)
        {
            services.AddAutoMapper(typeof(AutoMapperService));

            services.AddHttpClient();

            services.AddSingleton<ErrorFileLoggerService>();

            services.AddScoped<AgenciaBancariaService>();

            services.AddScoped<AtendimentoService>();

            services.AddScoped<BancoService>();

            services.AddScoped<BucketService>();

            services.AddScoped<CalculoDiariasService>();

            services.AddScoped<DocumentoService>();

            services.AddScoped<EmpresaService>();

            services.AddScoped<EnderecoService>();

            services.AddScoped<ExclusaoHierarquicaService>();

            services.AddScoped<ClienteService>();

            services.AddScoped<DepositoService>();

            services.AddScoped<BoletoService>();

            services.AddScoped<GuiaPagamentoReboqueEstadiaService>();

            services.AddScoped<FaturamentoService>();

            services.AddScoped<FeriadoService>();

            services.AddScoped<GgvService>();

            services.AddScoped<GrvService>();

            services.AddScoped<LeilaoService>();

            services.AddScoped<LiberacaoService>();

            services.AddScoped<PessoaService>();

            services.AddScoped<PixDinamicoService>();

            services.AddScoped<PixEstaticoService>();

            services.AddScoped<ServicoService>();

            services.AddScoped<SistemaService>();

            services.AddScoped<TabelaGenericaService>();

            services.AddScoped<TipoAvariaService>();

            services.AddScoped<TipoMeioCobrancaService>();

            services.AddScoped<UsuarioService>();

            services.AddScoped<VeiculoService>();

            services.AddScoped<VistoriaService>();
            services.AddScoped<ClienteDepositoService>();
            services.AddScoped<AutoridadeDivisoesService>();
            services.AddScoped<DRFAService>();
            services.AddScoped<WhatsAppService>();
            services.AddScoped<DetranHubService>();
            services.AddScoped<LiberacaoEspecialService>();
            services.AddScoped<TransalvadorService>();
            services.AddScoped<DATService>();
            services.AddScoped<SolicitacaoReboqueService>();

            #region WebServices

            services.AddScoped<DetranAlagoasService>();

            services.AddScoped<DetranRioService>();
            services.AddScoped<WSNfseService>();

            #endregion
        }
    }
}