namespace dt_bots.Application.Services.MessageHandler;

public interface IMessageHandlerService
{
    Task ReceiveMessageAsync(ReceivedMessageDto request, IPlatformBotClient botClient, object update, CancellationToken cancellationToken);
    Task HandleSupportAgentMessageAsync<TData>(HubIncomingMessage<TData> incomingMessage, string roomKey);
    Task HandleChatClosedEventAsync(string roomKey);
}