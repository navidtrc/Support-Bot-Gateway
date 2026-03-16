using dt_bots.Application.Endpoints.Support;
using dt_bots.Application.Services.Contract;
using dt_bots.Application.Services.MessageHandler;
using dt_bots.Domain.Aggregates.Company;
using Framework.Core.Contracts.Data.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace dt_bots.Application.Services.Telegram;

public interface ITelegramBotRuntimeManager : IBotRuntimeManager;

public class TelegramBotRuntimeManager : BackgroundService, ITelegramBotRuntimeManager
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AppSettings _appSettings;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TelegramBotRuntimeManager> _logger;

    private record RunningBot(
        TelegramBotClient Client,
        CancellationTokenSource CancellationTokenSource,
        Task PollingTask
    );
    private readonly Dictionary<long, RunningBot> _runningBots = new();

    public TelegramBotRuntimeManager(IServiceScopeFactory scopeFactory,
        IOptions<AppSettings> appSettings,
        IHttpClientFactory httpClientFactory,
        ILogger<TelegramBotRuntimeManager> logger)
    {
        _scopeFactory = scopeFactory;
        _appSettings = appSettings.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task StartBotAsync(long companyId, string token, CancellationToken cancellationToken = default)
    {
        if (_runningBots.ContainsKey(companyId))
            return;

        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        TelegramBotClient client = _appSettings.Proxy.Enabled
            ? new TelegramBotClient(token, _httpClientFactory.CreateClient("TelegramBotClient"))
            : new TelegramBotClient(token);
        
        var pollingTask = Task.Run(async () =>
        {
            try
            {
                var receiverOptions = new ReceiverOptions
                {
                    AllowedUpdates = Array.Empty<UpdateType>()
                };

                var scope = _scopeFactory.CreateScope();
                var handler = scope.ServiceProvider.GetRequiredService<IMessageHandlerService>();

                await client.GetMeAsync(cts.Token); // Optional pre-check

                client.StartReceiving(
                    async (botClient, update, token) => await HandleUpdateAsync(botClient, update, companyId, token),
                    async (botClient, exception, token) => await HandleErrorAsync(botClient, exception, token),
                    receiverOptions,
                    cancellationToken: cts.Token
                );

                _logger.LogInformation($"Started Telegram bot for company {companyId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting Telegram bot");
            }
        }, cts.Token);
        _runningBots[companyId] = new RunningBot(client, cts, pollingTask);
    }

    public async Task StopBotAsync(long companyId)
    {
        if (_runningBots.TryGetValue(companyId, out var runningBot))
        {
            runningBot.CancellationTokenSource.Cancel();

            try
            {
                await runningBot.PollingTask; // wait until task exits gracefully
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Polling task cancelled as expected.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while stopping polling task.");
            }

            runningBot.CancellationTokenSource.Dispose();
            _runningBots.Remove(companyId);

            _logger.LogInformation($"Stopped Telegram bot for company {companyId}");
        }
    }

    public async Task RestartBotAsync(long companyId, string token, CancellationToken cancellationToken = default)
    {
        await StopBotAsync(companyId);
        await StartBotAsync(companyId, token, cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQueryRepository<Company>>();

        var activeCompanies = await repository.GetAsNoTracking
            .Where(f => f.IsTelegramActive && f.TelegramToken!.Value != null)
            .ToListAsync(stoppingToken);

        foreach (var company in activeCompanies)
        {
            await StartBotAsync(company.CompanyId, company.TelegramToken!.Value, stoppingToken);
        }
    }

    private async Task HandleUpdateAsync(ITelegramBotClient botClient,
        Update update,
        long companyId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (update.Type != UpdateType.Message && update.Type != UpdateType.CallbackQuery)
                return;

            var message = update.Type == UpdateType.CallbackQuery ? update.CallbackQuery.Message : update.Message;
            var chatId = message.Chat.Id;

            string? text = null;
            string? fileId = null;
            string? fileName = null;
            long? fileSize = null;
            string? mimeType = null;
            string? deepLink = null;

            if (update.Type == UpdateType.CallbackQuery)
            {
                text = update.CallbackQuery.Data;
            }
            else if (update.Message!.Type == MessageType.Text)
            {
                text = message.Text;
                if (text != null && text.StartsWith("/start") && text.Length > 6)
                {
                    deepLink = text.Length > 6 ? text.Substring(7).Trim() : null;
                }
            }
            else if (update.Message.Type is MessageType.Document)
            {
                var file = update.Message.Document;
                fileId = file?.FileId;
                fileName = file?.FileName;
                fileSize = file?.FileSize;
                mimeType = file?.MimeType;
                text = message.Caption;
            }
            else if (update.Message.Type is MessageType.Photo)
            {
                var photos = update.Message.Photo;

                if (photos != null && photos.Length > 0)
                {
                    var largestPhoto = photos.OrderByDescending(p => p.FileSize).First();
                    fileId = largestPhoto.FileId;
                    fileName = "photo.jpg";
                    fileSize = largestPhoto.FileSize;
                    mimeType = "image/jpeg";
                    text = message.Caption;
                }
            }
            else if (update.Message.Type is MessageType.Voice)
            {
                var file = update.Message.Voice;
                fileId = file?.FileId;
                fileName = $"{chatId}.{file?.MimeType.Split('/')[1]}";
                fileSize = file?.FileSize;
                mimeType = file?.MimeType;
                text = message.Caption;
            }
            else
            {
                _logger.LogInformation("Unhandled message type: {MessageType}", update.Message.Type);
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var messageHandlerService = scope.ServiceProvider.GetRequiredService<IMessageHandlerService>();

            await messageHandlerService.ReceiveMessageAsync(
                new ReceivedMessageDto
                {
                    CompanyId = companyId,
                    ChatId = chatId.ToString(),
                    Text = text ?? string.Empty,
                    DeepLink = deepLink,
                    MessageId = message.MessageId,
                    FileId = fileId,
                    FileName = fileName,
                    FileSize = fileSize,
                    MimeType = mimeType,
                    MessageType = message.Type,
                    ToolType = SupportApiClient.ToolType.Telegram
                },
                new TelegramPlatformBotClient(botClient),
                update,
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine("Telegram HandleUpdateAsync occurred error");
            _logger.LogError(ex, "Telegram HandleUpdateAsync occurred error");
        }
    }

    private Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken token)
    {
        Console.WriteLine($"Bot Error: {exception.Message}");
        _logger.LogError("Bot Error", exception);
        return Task.CompletedTask;
    }
}