using System.Text.Json.Serialization;
using dt_bots.Application.Endpoints.Support;
using dt_bots.Application.Services.MessageHandler;
using dt_bots.Application.Services.Telegram;
using dt_bots.Domain.Aggregates.Company;
using Framework.Core.Contracts.Data.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Types.Enums;

namespace dt_bots.Application.Services.Bale;

public class BaleBotService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BaleBotService> _logger;
    private readonly List<CompanyBot> _companyBots = new();

    public BaleBotService(IServiceScopeFactory scopeFactory,
        ILogger<BaleBotService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IQueryRepository<Company>>();

        var activeCompanies = await repository.GetAsNoTracking
            .Where(f => f.IsBaleActive && f.BaleToken!.Value != null)
            .ToListAsync(stoppingToken);

        foreach (var company in activeCompanies)
        {
            var client = new BaleBotClient(company.BaleToken!.Value);

            _companyBots.Add(new CompanyBot
            {
                CompanyId = company.CompanyId,
                Token = company.BaleToken.Value,
                Client = client
            });
        }

        var tasks = _companyBots.Select(bot =>
            Task.Run(() => StartPollingAsync(bot.CompanyId, bot.Client, stoppingToken), stoppingToken)
        );

        await Task.WhenAll(tasks);
    }


    private async Task StartPollingAsync(long companyId, BaleBotClient client, CancellationToken stoppingToken)
    {
        long? offset = -1;
        var processedUpdateIds = new HashSet<long>();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1000);
                var updates = await client.GetUpdatesAsync(offset);

                if (updates.Any())
                {
                    foreach (var update in updates)
                    {
                        if (!processedUpdateIds.Contains(update.UpdateId))
                        {
                            processedUpdateIds.Add(update.UpdateId);

                            var message = update.Message ?? update.CallbackQuery?.Message;
                            if (message == null)
                                continue;

                            var chatId = message.Chat.Id;
                            string? text = null;
                            string? fileId = null;
                            string? fileName = null;
                            long? fileSize = null;
                            string? mimeType = null;
                            int? messageId = message.MessageId;
                            MessageType messageType = MessageType.Unknown;

                            if (update.CallbackQuery != null)
                            {
                                text = update.CallbackQuery.Data;
                                messageType = MessageType.Text;
                            }
                            else if (!string.IsNullOrEmpty(message.Text))
                            {
                                text = message.Text;
                                messageType = MessageType.Text;
                            }
                            else if (message.Photo != null && message.Photo.Any())
                            {
                                var largestPhoto = message.Photo.OrderByDescending(p => p.FileSize ?? 0).First();
                                fileId = largestPhoto.FileId;
                                fileName = $"{chatId}.{message.Document?.MimeType.Split('/')[1]}";
                                fileSize = largestPhoto.FileSize;
                                mimeType = message.Document?.MimeType;
                                text = message.Caption;
                                messageType = MessageType.Photo;
                            }
                            // Handle voice
                            else if (message.Voice != null)
                            {
                                fileId = message.Voice.FileId;
                                fileSize = message.Voice.FileSize;
                                mimeType = message.Voice.MimeType;
                                text = message.Caption;
                                messageType = MessageType.Voice;
                            }
                            else if (message.Document != null)
                            {
                                var doc = message.Document;
                                fileId = doc.FileId;
                                fileName = doc.FileName;
                                fileSize = doc.FileSize;
                                mimeType = doc.MimeType;
                                text = message.Caption;
                                messageType = MessageType.Document;
                            }
                            else
                            {
                                _logger.LogInformation("Unhandled Bale message type");
                                continue;
                            }


                            using var scope = _scopeFactory.CreateScope();
                            var messageHandlerService =
                                scope.ServiceProvider.GetRequiredService<IMessageHandlerService>();

                            await messageHandlerService.ReceiveMessageAsync(
                                new ReceivedMessageDto
                                {
                                    CompanyId = companyId,
                                    ChatId = chatId.ToString(),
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
                                stoppingToken
                            );
                        }
                    }

                    var maxUpdateId = updates.Max(u => u.UpdateId);
                    offset = maxUpdateId + 1;
                    await Task.Delay(1500, stoppingToken);
                }
                else
                {
                    await Task.Delay(1500, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Polling error in BaleBotService");
            }
        }
    }
}

