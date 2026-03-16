using dt_bots.Application.Endpoints.Support;
using dt_bots.Application.Services.Contract;
using dt_bots.Application.Services.MessageHandler;
using dt_bots.Application.Services.Telegram;
using dt_bots.Domain.Aggregates.Company;
using Framework.Core.Contracts.Data.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json.Serialization;
using Telegram.Bot.Types.Enums;

namespace dt_bots.Application.Services.Bale;

public interface IBaleBotRuntimeManager : IBotRuntimeManager;
public class BaleBotRuntimeManager :  BackgroundService,IBaleBotRuntimeManager
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BaleBotRuntimeManager> _logger;
    private record RunningBot(
        BaleBotClient Client,
        CancellationTokenSource CancellationTokenSource,
        Task PollingTask
    );
    private readonly Dictionary<long, RunningBot> _runningBots = new();

    public BaleBotRuntimeManager(IServiceScopeFactory scopeFactory, ILogger<BaleBotRuntimeManager> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task StartBotAsync(long companyId, string token, CancellationToken cancellationToken = default)
    {
        if (_runningBots.ContainsKey(companyId))
            return;

        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        
        BaleBotClient client = new BaleBotClient(token);
        
        var pollingTask = Task.Run(async () =>
        {
            var client = new BaleBotClient(token);
            long? offset = -1;
            var processedUpdateIds = new HashSet<long>();

            _logger.LogInformation($"Starting Bale bot for company {companyId}");

            while (!cts.Token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(1000, cts.Token);

                    var updates = await client.GetUpdatesAsync(offset);
                    if (updates.Any())
                    {
                        foreach (var update in updates)
                        {
                            if (processedUpdateIds.Contains(update.UpdateId))
                                continue;

                            processedUpdateIds.Add(update.UpdateId);

                            var message = update.Message ?? update.CallbackQuery?.Message;
                            if (message == null)
                                continue;

                            string? text = update.CallbackQuery?.Data ?? message.Text ?? message.Caption;
                            string? fileId = null;
                            string? fileName = null;
                            long? fileSize = null;
                            string? mimeType = null;
                            int? messageId = message.MessageId;
                            MessageType messageType = MessageType.Unknown;

                            if (message.Document != null)
                            {
                                fileId = message.Document.FileId;
                                fileName = message.Document.FileName;
                                fileSize = message.Document.FileSize;
                                mimeType = message.Document.MimeType;
                                messageType = MessageType.Document;
                            }
                            else if (message.Photo != null && message.Photo.Any())
                            {
                                var largest = message.Photo.OrderByDescending(p => p.FileSize).First();
                                fileId = largest.FileId;
                                fileSize = largest.FileSize;
                                mimeType = message.Document?.MimeType ?? "image/jpeg";
                                fileName = $"photo_{companyId}.jpg";
                                messageType = MessageType.Photo;
                            }
                            else if (message.Voice != null)
                            {
                                fileId = message.Voice.FileId;
                                fileSize = message.Voice.FileSize;
                                mimeType = message.Voice.MimeType;
                                fileName = $"voice_{companyId}.ogg";
                                messageType = MessageType.Voice;
                            }
                            else
                            {
                                messageType = MessageType.Text;
                            }

                            using var scope = _scopeFactory.CreateScope();
                            var messageHandler = scope.ServiceProvider.GetRequiredService<IMessageHandlerService>();

                            await messageHandler.ReceiveMessageAsync(
                                new ReceivedMessageDto
                                {
                                    CompanyId = companyId,
                                    ChatId = message.Chat.Id.ToString(),
                                    Text = text ?? string.Empty,
                                    MessageId = messageId,
                                    FileId = fileId,
                                    FileName = fileName,
                                    FileSize = fileSize,
                                    MimeType = mimeType,
                                    MessageType = messageType,
                                    ToolType = SupportApiClient.ToolType.Bale
                                },
                                new BalePlatformBotClient(client),
                                update,
                                cts.Token
                            );
                        }

                        offset = updates.Max(u => u.UpdateId) + 1;
                    }
                }
                catch (OperationCanceledException)
                {
                    // Graceful stop
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Bale polling error for company {companyId}");
                }
            }

            _logger.LogInformation($"Stopped Bale bot for company {companyId}");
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
    protected async override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQueryRepository<Company>>();

        var activeCompanies = await repository.GetAsNoTracking
            .Where(f => f.IsBaleActive && f.BaleToken!.Value != null)
            .ToListAsync(stoppingToken);

        foreach (var company in activeCompanies)
        {
            await StartBotAsync(company.CompanyId, company.TelegramToken!.Value, stoppingToken);

        }
    }
    
    
}
public class BaleSendMessageResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }

    [JsonPropertyName("result")] public BaleMessage? Result { get; set; }
}

public class BaleFileResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }

    [JsonPropertyName("result")] public BaleFile? Result { get; set; }
}

public class BaleFile
{
    [JsonPropertyName("file_id")] public string FileId { get; set; } = null!;

    [JsonPropertyName("file_name")] public string? FileName { get; set; }

    [JsonPropertyName("file_path")] public string? FilePath { get; set; }

    [JsonPropertyName("file_size")] public int? FileSize { get; set; }

    [JsonPropertyName("mime_type")] public string? MimeType { get; set; }
}

public class BaleSendMessageRequest
{
    [JsonPropertyName("chat_id")] public string ChatId { get; set; }

    [JsonPropertyName("text")] public string Text { get; set; } = null!;

    [JsonPropertyName("reply_markup")] public BaleInlineReplyMarkup? ReplyMarkup { get; set; }
}

public class BaleInlineReplyMarkup
{
    [JsonPropertyName("inline_keyboard")]
    public List<List<BaleInlineKeyboardButton>> InlineKeyboard { get; set; } = new();
}

public class BaleInlineKeyboardButton
{
    [JsonPropertyName("text")] public string Text { get; set; } = null!;

    [JsonPropertyName("callback_data")] public string? CallbackData { get; set; }
    [JsonPropertyName("url")] public string? Url { get; set; }
}

public class BaleUpdateResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }

    [JsonPropertyName("result")] public List<BaleUpdate> Result { get; set; } = new();
}

public class BaleUpdate
{
    [JsonPropertyName("update_id")] public long UpdateId { get; set; }

    [JsonPropertyName("message")] public BaleMessage? Message { get; set; }

    [JsonPropertyName("callback_query")] public BaleCallbackQuery? CallbackQuery { get; set; }
}

public class BaleCallbackQuery
{
    [JsonPropertyName("id")] public string Id { get; set; } = null!;

    [JsonPropertyName("chat_instance")] public string ChatInstance { get; set; } = null!;

    [JsonPropertyName("data")] public string Data { get; set; } = null!;

    [JsonPropertyName("from")] public BaleUser From { get; set; } = null!;

    [JsonPropertyName("message")] public BaleMessage Message { get; set; } = null!;
}

public class BaleMessage
{
    [JsonPropertyName("message_id")] public int MessageId { get; set; }

    [JsonPropertyName("from")] public BaleUser From { get; set; } = null!;

    [JsonPropertyName("chat")] public BaleChat Chat { get; set; } = null!;

    [JsonPropertyName("date")] public int Date { get; set; }

    [JsonPropertyName("text")] public string? Text { get; set; }

    [JsonPropertyName("entities")] public List<BaleEntity>? Entities { get; set; }

    [JsonPropertyName("forward_from")] public BaleUser? ForwardFrom { get; set; }

    [JsonPropertyName("forward_from_message_id")]
    public int? ForwardFromMessageId { get; set; }

    [JsonPropertyName("caption")] public string? Caption { get; set; }

    [JsonPropertyName("document")] public BaleFile? Document { get; set; }

    [JsonPropertyName("photo")] public List<BaleFile>? Photo { get; set; }

    [JsonPropertyName("voice")] public BaleFile? Voice { get; set; }
}

public class BaleEntity
{
    [JsonPropertyName("type")] public string Type { get; set; } = null!;

    [JsonPropertyName("offset")] public int Offset { get; set; }

    [JsonPropertyName("length")] public int Length { get; set; }
}

public class BaleUser
{
    [JsonPropertyName("id")] public long Id { get; set; }

    [JsonPropertyName("first_name")] public string FirstName { get; set; } = null!;

    [JsonPropertyName("last_name")] public string? LastName { get; set; }

    [JsonPropertyName("username")] public string? Username { get; set; }

    [JsonPropertyName("is_bot")] public bool? IsBot { get; set; }
}

public class BaleChat
{
    [JsonPropertyName("id")] public long Id { get; set; }

    [JsonPropertyName("first_name")] public string FirstName { get; set; } = null!;

    [JsonPropertyName("username")] public string? Username { get; set; }

    [JsonPropertyName("type")] public string Type { get; set; } = null!;

    [JsonPropertyName("photo")] public object? Photo { get; set; } // چون null میاد فعلاً object بذار
}

public class CompanyBot
{
    public long CompanyId { get; set; }
    public string Token { get; set; }
    public BaleBotClient Client { get; set; }
}
public class BaleGetMeResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("result")]
    public BaleUser? Result { get; set; }
}