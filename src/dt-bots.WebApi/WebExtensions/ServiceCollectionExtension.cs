using System.Net;
using System.Reflection;
using Asp.Versioning;
using dt_bots.Application;
using dt_bots.Application.Commands.Company.AddOrUpdate;
using dt_bots.Application.Endpoints.Support;
using dt_bots.Application.Services.Bale;
using dt_bots.Application.Services.FormMessage;
using dt_bots.Application.Services.MessageHandler;
using dt_bots.Application.Services.Navigation;
using dt_bots.Application.Services.SupportAgent;
using dt_bots.Application.Services.SupportHub;
using dt_bots.Application.Services.Telegram;
using dt_bots.Domain.Aggregates.Company;
using dt_bots.Infrastructure.EF.Persistence;
using dt_bots.Infrastructure.EF.Persistence.Repositories;
using FluentValidation;
using Framework.Core.ApplicationServices.Events;
using Framework.Core.Contracts.ApplicationServices.Events;
using Framework.Core.Contracts.Cache;
using Framework.Core.Contracts.Data.Commands;
using Framework.Core.Contracts.Data.Queries;
using Framework.EndPoints.Web.Extensions.Services;
using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Utilities.Extensions;

namespace dt_bots.WebApi.WebExtensions;

public static class ServiceCollectionExtension
{
    private static WebApplicationBuilder _builder;
    private static AppSettings _appSettings;

    public static AppSettings AddMicroservice(this WebApplicationBuilder builder)
    {
        _builder = builder;
        ConfigureAppSetting();
        ConfigureSerilog();
        ConfigureServices();
        ConfigureDbContext();
        ConfigureRedis();
        ConfigureRepositories();
        ConfigureCors();
        // ConfigureAuthentication();
        ConfigureMediatR();
        //ConfigureMassTransit();
        ConfigureAutoMapper();
        ConfigureEndpointsService();
        ConfigureSwaggerGen();
        ConfigureHealthChecks();
        ConfigureTelegramBotService();
        ConfigureBaleBotService();
        ConfigureSignalR();
        ConfigureCors();
        return _appSettings;
    }

    private static void ConfigureAppSetting()
    {
        _builder.Services.Configure<AppSettings>(_builder.Configuration);
        _appSettings = new AppSettings
        {
            MicroserviceInfo = ("dt-bots", "dt-bots"),
            ConnectionStrings = new ConnectionStrings
            {
                DefaultConnection = _builder.Configuration.GetConnectionString("DefaultConnection"),
                ReadOnlyConnection = _builder.Configuration.GetConnectionString("ReadOnlyConnection"),
                Redis = _builder.Configuration.GetConnectionString("Redis")
            },
            AllowOrigins = _builder.Configuration.GetSection(nameof(AppSettings.AllowOrigins)).Get<string[]>()!,
            RabbitMq = _builder.Configuration.GetSection($"{nameof(AppSettings.RabbitMq)}").Get<RabbitMqOptions>()!,
            Microservices = new MicroservicesSettings
            {
                SupportApiClient = _builder.Configuration
                    .GetSection("Microservices:SupportApiClient")
                    .Get<SupportApiClientSettings>()
            },
            Proxy = _builder.Configuration.GetSection($"{nameof(AppSettings.Proxy)}").Get<ProxySettings>()!,
            SocketUrl = _builder.Configuration.GetSection($"{nameof(AppSettings.SocketUrl)}").Get<string>()!,
            DebugMode = _builder.Configuration.GetSection($"{nameof(AppSettings.DebugMode)}").Get<bool>()!
        };

        _builder.Services.AddSingleton(resolver =>
        {
            var appSettings = resolver.GetRequiredService<IOptions<AppSettings>>().Value;
            appSettings = _appSettings;
            return appSettings;
        });
    }

    private static void ConfigureServices()
    {
        _builder.Services.AddHttpContextAccessor();
        _builder.Services.AddControllers().AddNewtonsoftJson();
        _builder.Services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
        });


        _builder.Services.AddScoped<ApplicationDbContextInitializer>();

        _builder.Services.AddGrpc();

        _builder.Services.AddScoped<ISupportApiClientFactory, SupportApiClientFactory>();
        _builder.Services.AddScoped<IMenuNavigationFactory, MenuNavigationFactory>();
        _builder.Services.AddScoped<IMessageHandlerService, MessageHandlerService>();
        _builder.Services.AddScoped<ICompanyAddOrUpdateCommand, CompanyAddOrUpdateCommand>();
        _builder.Services.AddScoped<ISupportAgentService, SupportAgentService>();
        _builder.Services.AddScoped<IFormMessageFlowFactory, FormMessageFlowFactory>();

        
        _builder.Services.AddHttpClient();
    }

    private static void ConfigureTelegramBotService()
    {
        if (_appSettings.Proxy.Enabled)
        {
            Console.WriteLine("Telegram Proxy is enabled");
            _builder.Services.AddHttpClient("TelegramBotClient")
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    Proxy = new WebProxy($"http://{_appSettings.Proxy.Url}:{_appSettings.Proxy.Port}"),
                    UseProxy = true,
                });
        }
        Console.WriteLine("Telegram Proxy is disabled");
        _builder.Services.AddSingleton<ITelegramBotRuntimeManager, TelegramBotRuntimeManager>();
        _builder.Services.AddHostedService(provider => (TelegramBotRuntimeManager)provider.GetRequiredService<ITelegramBotRuntimeManager>());

    }

    private static void ConfigureBaleBotService()
    {
        _builder.Services.AddSingleton<IBaleBotRuntimeManager, BaleBotRuntimeManager>();
        _builder.Services.AddHostedService(provider => (BaleBotRuntimeManager)provider.GetRequiredService<IBaleBotRuntimeManager>());
    }

    private static void ConfigureSignalR()
    {
        _builder.Services.AddSingleton<ISupportAgentSocketService, SupportAgentSocketService>();
        _builder.Services.AddTransient<ISupportAgentService, SupportAgentService>();
    }

    private static void ConfigureRepositories()
    {
        _builder.Services.AddScoped(typeof(ICommandRepository<>), typeof(CommandRepository<>));
        _builder.Services.AddScoped(typeof(IQueryRepository<>), typeof(QueryRepository<>));
    }

    private static void ConfigureDbContext()
    {
        _builder.Services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseSqlServer(_appSettings.ConnectionStrings.DefaultConnection, db =>
            {
                db.MigrationsHistoryTable(ApplicationDbContextSchema.EF_MIGRATION_TABLE_NAME,
                    _appSettings.MicroserviceInfo.Abbr);
                db.CommandTimeout((int)TimeSpan.FromMinutes(3).TotalSeconds);
                db.EnableRetryOnFailure();
                db.MigrationsAssembly(typeof(ApplicationDbContextSchema).Assembly.FullName);
            });
        });


        _builder.Services.AddDbContext<ApplicationDbContextReadOnly>(options =>
        {
            options.UseSqlServer(_appSettings.ConnectionStrings.ReadOnlyConnection, db =>
            {
                db.MigrationsHistoryTable(ApplicationDbContextSchema.EF_MIGRATION_TABLE_NAME,
                    _appSettings.MicroserviceInfo.Abbr);
                db.CommandTimeout((int)TimeSpan.FromMinutes(3).TotalSeconds);
                db.EnableRetryOnFailure();
                db.MigrationsAssembly(typeof(ApplicationDbContextSchema).Assembly.FullName);
            }).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        });
    }

    private static void ConfigureRedis()
    {
        var redisConnectionString = _appSettings.ConnectionStrings.Redis;

        Assert.NotNull(redisConnectionString, "redisConnectionString",
            message: "Connection string 'redisConnectionString' not found.");
        
        try
        {
            var connection = ConnectionMultiplexer.Connect(redisConnectionString);

            if (!connection.IsConnected)
            {
                throw new Exception("Could not connect to Redis. Please check your Redis server.");
            }

            _builder.Services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
            });

            _builder.Services.AddScoped<IRedisCacheService, RedisCacheService>();

            Console.WriteLine("✅ Redis connected successfully.");
        }
        catch (RedisConnectionException ex)
        {
            throw new Exception("❌ Failed to connect to Redis. Check your connection string or server availability.", ex);
        }
    }

    private static void ConfigureMassTransit()
    {
        Assert.NotNull(_appSettings.RabbitMq, "rabbitMqOptions",
            message: "Connection string 'rabbitMqOptions' not found.");

        _builder.Services.AddMassTransit(i =>
        {
            i.AddConsumers(ServiceAssemblies.INFRA_ASSEMBLY);
            i.UsingRabbitMq((context, cfg) =>
            {
                cfg.Durable = true;
                cfg.Host(_appSettings.RabbitMq.Host, _builder.Environment.EnvironmentName, h =>
                {
                    h.Username(_appSettings.RabbitMq.Username);
                    h.Password(_appSettings.RabbitMq.Password);
                });
                cfg.ConfigureEndpoints(context);
            });

            i.SetEndpointNameFormatter(
                new KebabCaseEndpointNameFormatter(prefix: $"{_appSettings.MicroserviceInfo.Abbr}-",
                    includeNamespace: false));
        });
    }

    private static void ConfigureMediatR()
    {
        _builder.Services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblies(Assembly.GetExecutingAssembly(), ServiceAssemblies.WEB_ASSEMBLY);
        });
        _builder.Services.AddScoped<IEventDispatcher, EventDispatcher>();
    }

    private static void ConfigureAutoMapper()
    {
        _builder.Services.InitializeAutoMapper(ServiceAssemblies.APPLICATION_ASSEMBLY,
            ServiceAssemblies.WEB_ASSEMBLY,
            ServiceAssemblies.INFRA_ASSEMBLY,
            ServiceAssemblies.DOMAIN_ASSEMBLY);
    }

    private static void ConfigureEndpointsService()
    {
        _builder.Services.AddEndpointsApiExplorer();
    }

    private static void ConfigureSerilog()
    {
        _builder.AddSerilog(_appSettings.MicroserviceInfo.AppName, _appSettings.MicroserviceInfo.Abbr);
    }

    private static void ConfigureHealthChecks()
    {
        _builder.Services.AddHealthChecks();
    }

    private static void ConfigureCors()
    {
        _builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(builder => builder
                .SetIsOriginAllowedToAllowWildcardSubdomains()
                .WithOrigins(_appSettings.AllowOrigins)
                .AllowAnyMethod()
                .AllowAnyHeader()
                .AllowCredentials()
                .WithExposedHeaders("Access-Control-Allow-Origin", "Access-Control-Allow-Credentials", "X-Pagination")
            );
        });
    }

    private static void ConfigureSwaggerGen()
    {
        _builder.AddSwaggerGen(_appSettings.MicroserviceInfo.AppName, _appSettings.MicroserviceInfo.Abbr);
    }
}

public static class ServiceAssemblies
{
    public static readonly Assembly WEB_ASSEMBLY = typeof(Program).Assembly;
    public static readonly Assembly APPLICATION_ASSEMBLY = typeof(AppSettings).Assembly;
    public static readonly Assembly INFRA_ASSEMBLY = typeof(CommandRepository<,>).Assembly;
    public static readonly Assembly DOMAIN_ASSEMBLY = typeof(Company).Assembly;
}