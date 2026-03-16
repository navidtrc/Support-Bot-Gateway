using dt_bots.Application.Endpoints.Support;
using dt_bots.Application.Services.SupportHub;
using dt_bots.Application.Services.SupportHub.HubDtos;

namespace dt_bots.Application.Services.SupportAgent;

public class SendSupportMessageRequest
{
    public Guid CustomerId { get; set; }
    public string ApiKey { get; set; }
    public string ChatId { get; set; }
    public string Message { get; set; }
    public int MessageId { get; set; }
    public Guid RoomKey { get; set; }
    public ChatDataType ChatDataType { get; set; }
    public long? FormVariableId { get; set; }
    public SupportApiClient.ToolType ToolType { get; set; }
}

public class ConnectSocketRequest
{
    public Guid CustomerId { get; set; }
    public string ApiKey { get; set; }
    public Guid RoomKey { get; set; }
    public SupportApiClient.ToolType ToolType { get; set; }
}

public interface ISupportAgentService
{
    Task ForwardMessageToSupportAgentAsync(SendSupportMessageRequest supportMessageRequest,
        CancellationToken cancellationToken);
}

public class SupportAgentService : ISupportAgentService
{
    private readonly ISupportAgentSocketService _socketService;

    public SupportAgentService(ISupportAgentSocketService socketService)
    {
        _socketService = socketService;
    }

    public async Task ForwardMessageToSupportAgentAsync(SendSupportMessageRequest supportMessageRequest,
        CancellationToken cancellationToken)
    {
        await _socketService.ConnectAsync(supportMessageRequest.CustomerId
            , supportMessageRequest.ApiKey
            , supportMessageRequest.RoomKey
            , (int)supportMessageRequest.ToolType
            , cancellationToken);

        await _socketService.SendSupportMessageAsync(supportMessageRequest
            , supportMessageRequest.RoomKey
            , (int)supportMessageRequest.ToolType
            , supportMessageRequest.ChatDataType
            , cancellationToken);
    }
}