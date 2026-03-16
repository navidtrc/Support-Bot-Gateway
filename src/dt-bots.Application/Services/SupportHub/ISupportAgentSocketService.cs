using dt_bots.Application.Services.MessageHandler;
using System.Text.Json;
using dt_bots.Application.Services.SupportAgent;
using dt_bots.Application.Services.SupportHub.HubDtos;
using dt_bots.Application.Services.Telegram;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace dt_bots.Application.Services.SupportHub;

public interface ISupportAgentSocketService
{
    Task ConnectAsync(Guid customerId, string apiKey, Guid roomKey, int toolType, CancellationToken cancellationToken);

    Task SendSupportMessageAsync(SendSupportMessageRequest messageRequest, Guid roomKey, int toolType,
        ChatDataType chatDataType,
        CancellationToken cancellationToken);

    Task OnDisconnectedAsync(Guid roomKey);
    event Func<ReceiveSupportMessageResponse, Task> OnSupportAgentResponseReceived;
}

public class SupportAgentSocketService : ISupportAgentSocketService
{
    private readonly Dictionary<Guid, HubConnection> _connections = new();
    private readonly IMessageHandlerService _messageHandlerService;
    private readonly HubConnection _hubConnection;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SupportAgentSocketService> _logger;
    private readonly string _socketUrl;
    private bool _isConnected;

    public event Func<ReceiveSupportMessageResponse, Task> OnSupportAgentResponseReceived;


    public SupportAgentSocketService(IServiceProvider serviceProvider,
        IOptions<AppSettings> options,
        ILogger<SupportAgentSocketService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _socketUrl = options.Value.SocketUrl;
    }


    public async Task ConnectAsync(Guid customerId, string apiKey, Guid roomKey, int toolType,
        CancellationToken cancellationToken)
    {
        if (_connections.TryGetValue(roomKey, out var existingConnection))
        {
            await SafeDisposeConnectionAsync(existingConnection);
            _connections.Remove(roomKey);
        }

        var connection = BuildConnection();


        var newHubConnection = new HubConnectionBuilder()
            .WithUrl(_socketUrl)
            .WithAutomaticReconnect()
            .Build();

        _connections[roomKey] = newHubConnection;

        RegisterHubHandlers(connection, roomKey, cancellationToken);

        _connections[roomKey] = connection;

        await connection.StartAsync(cancellationToken);
        await AuthenticateAsync(connection, customerId, apiKey, roomKey, toolType, cancellationToken);
    }

    public async Task SendSupportMessageAsync(SendSupportMessageRequest request, Guid roomKey, int toolType,
        ChatDataType chatDataType,
        CancellationToken cancellationToken)
    {
        if (!_connections.TryGetValue(roomKey, out var connection))
            throw new InvalidOperationException("No active connection for the room.");


        var messageDto = new ClientSendMessageDto
        {
            Header = new MessageHeaderDto
            {
                APIKey = request.ApiKey,
                RoomKey = roomKey,
                CustomerId = request.CustomerId,
                ToolType = toolType
            },
            DataType = chatDataType,
            ReferenceId = request.MessageId.ToString(),
            Data = chatDataType switch
            {
                ChatDataType.SendFromMessage => JsonSerializer.Serialize(
                    new ClientSendFormMessageDto(request.FormVariableId.Value, request.Message)),
                ChatDataType.SendChatRating => JsonSerializer.Serialize(
                    new ClientSendChatRatingDto(int.Parse(request.Message))),
                ChatDataType.SendText => JsonSerializer.Serialize(new ClientMessageSendTextDto(request.Message)),
                ChatDataType.SendFile => JsonSerializer.Serialize(
                    new ClientMessageSendFileDto(long.Parse(request.Message))),
                _ => null
            }
        };

        await connection.InvokeAsync("ClientSendMessage", messageDto, cancellationToken);
    }

    public async Task OnDisconnectedAsync(Guid roomKey)
    {
        if (_connections.TryGetValue(roomKey, out var connection))
        {
            await SafeDisposeConnectionAsync(connection);
            _connections.Remove(roomKey);
            _logger.LogInformation("Disconnected from roomKey: {RoomKey}", roomKey);
        }
    }

    private HubConnection BuildConnection() =>
        new HubConnectionBuilder()
            .WithUrl(_socketUrl)
            .WithAutomaticReconnect()
            .Build();

    private void RegisterHubHandlers(HubConnection connection, Guid roomKey, CancellationToken cancellationToken)
    {
        connection.On<HubMessageDto>("ChatHubMessage",
            async messageObj => { await HandleChatHubMessageAsync(messageObj, roomKey, cancellationToken); });

        connection.On<HubDeliveryDto>("ChatHubDelivery",
            async deliveryObj => { _logger.LogInformation("Message delivered: {@Delivery}", deliveryObj); });
    }

    private async Task HandleChatHubMessageAsync(HubMessageDto hubMessage, Guid roomKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var messageHandlerService = _serviceProvider.GetRequiredService<IMessageHandlerService>();

            switch (hubMessage.DataType)
            {
                case HubMessageDataType.DisplayText:
                    var textMessage = DeserializeHubMessage<HubDataDisplayTextDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(textMessage, roomKey.ToString());
                    break;

                case HubMessageDataType.DisplayFile:
                    var fileMessage = DeserializeHubMessage<HubDataDisplayFileDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(fileMessage, roomKey.ToString());
                    break;

                case HubMessageDataType.DisplayFormSheet:
                    var formSheetMessage = DeserializeHubMessage<HubDataDisplayFormSheetDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(formSheetMessage, roomKey.ToString());
                    break;

                case HubMessageDataType.DisplayFormMessage:
                    var formMessage = DeserializeHubMessage<HubDataDisplayFormMessageDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(formMessage, roomKey.ToString());
                    break;

                case HubMessageDataType.ChatHandlerInfoUpdateEvent:
                    var chatInfoUpdate = DeserializeHubMessage<HubDataChatHandlerInfoUpdateEventDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(chatInfoUpdate, roomKey.ToString());
                    break;

                case HubMessageDataType.ChatClosedEvent:
                    await messageHandlerService.HandleChatClosedEventAsync(roomKey.ToString());
                    // TODO
                    await this.OnDisconnectedAsync(roomKey);
                    break;

                case HubMessageDataType.ShowChatRatingEvent:
                    var chatRatingEvent = DeserializeHubMessage<HubDataChatRatingEventDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(chatRatingEvent, roomKey.ToString());
                    break;

                case HubMessageDataType.OperatorIsWritingEvent:
                    break;
                case HubMessageDataType.OperatorQueueWaitingEvent:
                    break;
                case HubMessageDataType.ClientHideChatInput:
                    break;
                case HubMessageDataType.ClientShowChatInput:
                    _logger.LogInformation("Received client-only event: {DataType}, no action taken.",
                        hubMessage.DataType);
                    break;

                case HubMessageDataType.UpdateWaitingList:
                    break;
                case HubMessageDataType.UpdateChattingList:
                    _logger.LogInformation("Received operator-only event: {DataType}, no action taken.",
                        hubMessage.DataType);
                    break;

                case HubMessageDataType.ProcessingSmartFlowStepDebugEvent:
                    var flowStepDebug = DeserializeHubMessage<HubDataProcessingSmartFlowStepDebugEventDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(flowStepDebug, roomKey.ToString());
                    break;
                case HubMessageDataType.ErrorOnProcessingSmartFlowStepDebugEvent:
                    var errorMessage =
                        DeserializeHubMessage<HubDataErrorOnProcessingSmartFlowStepDebugEventDto>(hubMessage);
                    await messageHandlerService.HandleSupportAgentMessageAsync(errorMessage, roomKey.ToString());
                    break;
                default:
                    _logger.LogWarning("Unhandled DataType: {DataType}", hubMessage.DataType);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling incoming message. RoomKey: {RoomKey}", roomKey);
        }
    }

    private HubIncomingMessage<TData> DeserializeHubMessage<TData>(HubMessageDto hubMessage)
    {
        if (string.IsNullOrWhiteSpace(hubMessage.Data))
            throw new InvalidOperationException("Data field is empty.");

        var payload = JsonSerializer.Deserialize<TData>(hubMessage.Data)
                      ?? throw new InvalidOperationException("Failed to deserialize payload.");

        return new HubIncomingMessage<TData>
        {
            MessageType = hubMessage.MessageType,
            DataType = hubMessage.DataType,
            Payload = payload
        };
    }

    private async Task AuthenticateAsync(HubConnection connection, Guid customerId, string apiKey, Guid roomKey,
        int toolType, CancellationToken cancellationToken)
    {
        var header = new MessageHeaderDto
        {
            APIKey = apiKey,
            RoomKey = roomKey,
            CustomerId = customerId,
            ToolType = toolType
        };

        await connection.InvokeAsync("ClientConnect", header, cancellationToken);
    }


    private async Task SafeDisposeConnectionAsync(HubConnection connection)
    {
        try
        {
            await connection.DisposeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error while disposing SignalR connection.");
        }
    }
}