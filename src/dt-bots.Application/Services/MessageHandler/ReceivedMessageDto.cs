using dt_bots.Application.Endpoints.Support;
using Telegram.Bot.Types.Enums;

namespace dt_bots.Application.Services.MessageHandler;

public class ReceivedMessageDto
{
    public string? ChatId { get; set; }
    public long CompanyId { get; set; }
    public string? Text { get; set; }
    public string? DeepLink { get; set; }
    public int? MessageId { get; set; }
    public string? FileId { get; set; }
    public string? FileName { get; set; }
    public long? FileSize { get; set; }
    public string? MimeType { get; set; }
    public MessageType MessageType { get; set; }
    public SupportApiClient.ToolType ToolType { get; set; }
}

public class CustomerRoomKeyDto
{
    public long Id { get; set; }
    public Guid CustomerId { get; set; }
    public string ChatId { get; set; }
    public string RoomKey { get; set; }
    public string BotToken { get; set; }
    public int? WaitingMessageId { get; set; }
    public SupportApiClient.ToolType ToolType { get; set; }
    public DateTimeOffset ExpireAt { get; set; }
}