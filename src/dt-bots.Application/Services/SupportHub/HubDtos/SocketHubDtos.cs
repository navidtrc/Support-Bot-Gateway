namespace dt_bots.Application.Services.SupportHub.HubDtos;

public sealed record HubDataDisplayTextDto(string Text, bool FromCustomer);

public sealed record HubDataDisplayFileDto(
    string FileAddress,
    string FileName,
    long Size,
    string ContentType,
    bool FromCustomer
);

public sealed record HubDataDisplayFormSheetDto(bool IsDisable, List<FormSheetDto> Inputs);

public sealed record FormSheetDto(
    long VariableId,
    string Title,
    string ImageAddress,
    string Value,
    SmartFlowVariableType Type,
    bool IsRequired,
    List<string> Suggestions,
    bool HasError,
    string ErrorMessage
);

public sealed record HubDataDisplayFormMessageDto(
    long VariableId, // Should save it and response to 
    string Title,
    string Value,
    SmartFlowVariableType Type,
    List<string> Suggestions,
    bool HasError,
    string ErrorMessage,
    bool IsDisable
);

public enum SmartFlowVariableType
{
    Integer,
    String,
    Boolean,
    DateTime,
    Multiline,
    File,
    Array
}

public class HubMessageDto
{
    public long MessageId { get; set; }
    public HubMessageType MessageType { get; set; }
    public HubMessageDataType DataType { get; set; }
    public DateTimeOffset TimeStamp { get; set; }
    public string Data { get; set; }
}

public enum HubMessageType
{
    MessageInsert = 0,
    MessageUpdate = 1,
    Event = 2,
    DebugEvent = 3
}

public enum HubMessageDataType
{
    // Message
    DisplayText = 0,
    DisplayFile = 1,
    DisplayFormSheet = 2,
    DisplayFormMessage = 3,

    // Client Only Event
    ChatHandlerInfoUpdateEvent = 1000,
    ChatClosedEvent = 1001,
    ShowChatRatingEvent = 1002,
    OperatorIsWritingEvent = 1003,
    OperatorQueueWaitingEvent = 1004,
    ClientHideChatInput = 1005,
    ClientShowChatInput = 1006,

    // Operator Only Event
    UpdateWaitingList = 2000,
    UpdateChattingList = 2001,

    // DebugEvent
    ProcessingSmartFlowStepDebugEvent = 5000,
    ErrorOnProcessingSmartFlowStepDebugEvent = 5001
}

public class HubDeliveryDto
{
    public string ReferenceId { get; set; }
    public bool IsSuccessful { get; set; }
    public string Error { get; set; }
}

public class ClientSendMessageDto
{
    public MessageHeaderDto Header { get; set; }
    public string ReferenceId { get; set; }
    public ChatDataType DataType { get; set; }
    public string? Data { get; set; }
}

public enum ChatDataType
{
    SendText = 0,
    SendFile = 1,
    FillFormSheet = 2,
    SendFromMessage = 3,
    SendChatRating = 4
}

public class MessageHeaderDto
{
    public string APIKey { get; set; }
    public Guid RoomKey { get; set; }
    public Guid CustomerId { get; set; }
    public int ToolType { get; set; }
}

public class ReceiveSupportMessageResponse
{
    public Guid CustomerId { get; set; }
    public long CompanyId { get; set; }
    public int ToolType { get; set; }
    public string AgentName { get; set; }
    public string Message { get; set; }
    public DateTime SentAt { get; set; }
}

public sealed record ClientMessageSendTextDto(string Text);

public sealed record ClientMessageSendFileDto(long AttachmentId);

public sealed record ClientMessageFillFormSheetDto(List<ClientFormSheetDto> Inputs);

public sealed record ClientFormSheetDto(long VariableId, string Value);

public sealed record ClientSendFormMessageDto(long VariableId, string Value);

public sealed record ClientSendChatRatingDto(int Score);

public sealed record HubDataChatHandlerInfoUpdateEventDto(
    ChatRoomHandlerType Type,
    string Title,
    string SubTitle,
    string ImageAddress);

public sealed record HubDataChatRatingEventDto(int? Score, bool IsDisable);

// Debug Events DTOs
public sealed record HubDataProcessingSmartFlowStepDebugEventDto(
    long SmartFlowId,
    long SmartFlowModuleId,
    long SmartFlowModuleSegmentId,
    string SmartFlowTitle);

public sealed record HubDataErrorOnProcessingSmartFlowStepDebugEventDto(
    long SmartFlowId,
    long SmartFlowModuleId,
    long SmartFlowModuleSegmentId,
    string ErrorText);

public class HubIncomingMessage<TData>
{
    public HubMessageType MessageType { get; init; }
    public HubMessageDataType DataType { get; init; }
    public TData Payload { get; init; }
}

public enum ChatRoomHandlerType
{
    SmartFlow = 0,
    Operator = 1,
    SmartOperator = 2
}