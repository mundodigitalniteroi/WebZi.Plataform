using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.ResponseCompression;
using Newtonsoft.Json;
using System.IO.Compression;
using System.Text.Json.Serialization;
using System.Text;
using WebZi.Plataform.Data.Services;
using WebZi.Plataform.Domain.Options;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

ConfigureServices(builder);

ConfigureJson(builder);

ConfigureWebApplication(builder.Build());

static void ConfigureServices(WebApplicationBuilder builder)
{
    builder.Services
        .AddControllers();

    // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
    builder.Services
        .AddEndpointsApiExplorer()
        .AddSwaggerGen(options =>
        {
            var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFilename);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath);
            }

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Insira o token JWT no formato: Bearer {token}"
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    new List<string>()
                }
            });
        });

    builder.Services
        .RegisterDependencies(builder.Configuration);

    var jwtSection = builder.Configuration.GetSection("Jwt");
    var issuer = jwtSection["Issuer"];
    var audience = jwtSection["Audience"];
    var secret = jwtSection["Secret"];

    if (string.IsNullOrWhiteSpace(secret))
    {
        throw new InvalidOperationException("Configuração 'Jwt:Secret' não foi informada ou é inválida.");
    }

    IConfiguration config = builder.Configuration;
    builder.Services.Configure<WSNfseOptions>(config.GetSection("WSNFSE"));
    builder.Services.Configure<EvolutionOptions>(config.GetSection("EvolutionApi"));
    builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
    builder.Services.Configure<DetranHubOptions>(config.GetSection("DetranHub"));
    builder.Services.Configure<TransalvadorApiOptions>(config.GetSection("TransalvadorApi"));
    builder.Services.Configure<ErrorLogOptions>(config.GetSection("ErrorLog"));

    IConfigurationSection corsSection = config.GetSection(CorsOptions.SectionName);
    builder.Services.Configure<CorsOptions>(corsSection);

    CorsOptions corsOptions = corsSection.Get<CorsOptions>();
    if (corsOptions is null || corsOptions.Enable is null)
    {
        throw new InvalidOperationException("Configuração 'Cors:Enable' não foi informada.");
    }

    if (corsOptions.Enable.Value &&
        (corsOptions.AllowedOrigins is null ||
         corsOptions.AllowedOrigins.Length == 0 ||
         corsOptions.AllowedOrigins.Any(string.IsNullOrWhiteSpace)))
    {
        throw new InvalidOperationException("Configuração 'Cors:AllowedOrigins' deve conter ao menos uma origem válida quando 'Cors:Enable' estiver ativo.");
    }

    builder.Services.AddCors(options =>
    {
        options.AddPolicy(CorsOptions.PolicyName, policy =>
        {
            if (corsOptions.Enable.Value)
            {
                policy
                    .WithOrigins(corsOptions.AllowedOrigins)
                    .SetIsOriginAllowedToAllowWildcardSubdomains()
                    .AllowAnyMethod()
                    .AllowAnyHeader();
            }
            else
            {
                policy
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowAnyOrigin();
            }
        });
    });
    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret ?? string.Empty)),
                ValidateIssuer = !string.IsNullOrWhiteSpace(issuer),
                ValidIssuer = issuer,
                ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
        });

    builder.Services
        .AddAuthorization();

    // https://www.c-sharpcorner.com/article/response-compression-in-asp-net-core/
    // https://balta.io/blog/aspnet-compressao
    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.Providers.Add<BrotliCompressionProvider>();
        options.Providers.Add<GzipCompressionProvider>();
        options.MimeTypes = ResponseCompressionDefaults.MimeTypes;
    });

    builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    {
        options.Level = CompressionLevel.Optimal;
    });

    builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    {
        options.Level = CompressionLevel.Optimal;
    });
}

static void ConfigureJson(WebApplicationBuilder builder)
{
    // Newtonsoft.Json
    JsonConvert.DefaultSettings = () => new JsonSerializerSettings
    {
        Formatting = Formatting.Indented,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore
    };

    // System.Json
    builder.Services
        .Configure<JsonOptions>(options =>
            options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
}

static void ConfigureWebApplication(WebApplication app)
{
    // Configure the HTTP request pipeline.
    app.UseSwagger();
    app.UseSwaggerUI();

    app.UseCors(CorsOptions.PolicyName);

    app.UseHttpsRedirection();

    app.UseAuthentication();

    app.UseAuthorization();

    app.MapControllers();

    app.Run();
}