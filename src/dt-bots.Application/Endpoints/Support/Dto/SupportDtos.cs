using System.Text.Json.Serialization;
using Utilities.Extensions;

namespace dt_bots.Application.Endpoints.Support.Dto;

public class UploadAttachmentResponseDto
{
    public bool IsSuccessful { get; set; } = true;
    
    [JsonPropertyName("data")]
    public AttachmentDataDto Data { get; set; }
}

public class AttachmentDataDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("fileName")]
    public string FileName { get; set; }

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("contentType")]
    public string ContentType { get; set; }

    [JsonPropertyName("url")]
    public string Url { get; set; }
}
public class RoomStatusResponseDto
{
    public RoomStatusDto Data { get; set; }
}

public class RoomStatusDto
{
    public bool RoomClosed { get; set; }
    public bool ShowChatInput { get; set; }
    public bool IsDebugMode { get; set; }
}

public class StartChatResponseDto
{
    public StartChatDto Data { get; set; }
}

public class StartChatDto
{
    public string RoomKey { get; set; }
}

public class KnowledgeBaseArticleResponseDto
{
    public KnowledgeBaseArticleDto Data { get; set; }
}

public class KnowledgeBaseArticleDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
}

public class KnowledgeBaseDetailResponseDto
{
    public KnowledgeBaseDetailDataDto Data { get; set; }
}

public class KnowledgeBaseDetailDataDto
{
    public List<KnowledgeBaseDetailDto> Details { get; set; }
}

public class KnowledgeBaseDetailDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public int Order { get; set; }
    public string Url { get; set; }
}

public class KnowledgeBaseResponseDto
{
    public KnowledgeBaseDataDto Data { get; set; }
}

public class KnowledgeBaseDataDto
{
    public List<KnowledgeBaseDto> KnowledgeBases { get; set; }
    public int TotalCounts { get; set; }
}

public class KnowledgeBaseDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public int Order { get; set; }
}

public class FaqsResponseDto
{
    public FaqsDataDto Data { get; set; }
}

public class FaqsDataDto
{
    public List<FaqDto> Faqs { get; set; }
    public int TotalCounts { get; set; }
}

public class FaqDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
}

public class ChatSettingsResponseDto
{
    public ChatSettingsDataDto Data { get; set; }
}

public class ChatSettingsDataDto
{
    public LanguageEnum Language { get; set; }
    public int HeaderType { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public string CompanyLogoImageAddress { get; set; }
    public string ToolsLogoImageAddress { get; set; }
    public string ChatBackgroundPatternImageAddress { get; set; }
    public string PrimaryColor { get; set; }
    public string SecondaryColor { get; set; }
    public int Theme { get; set; }
    public string LogoBackgroundColor { get; set; }
    public int ToolPosition { get; set; }
    public int Padding { get; set; }
    public bool ShowInMobile { get; set; }
    public bool ShowFAQ { get; set; }
    public bool ShowKnowledgeBase { get; set; }
    public bool ShowChat { get; set; }
    public bool DisplayUserTyping { get; set; }
    public bool AllowSendingVoice { get; set; }
    public bool AllowSendingImage { get; set; }
    public bool AllowSendingFile { get; set; }
    public int ToolsStatus { get; set; }
    public List<string> ToolsStatusExceptionZone { get; set; } = new();
    public string CompanyName { get; set; }
    public bool IsInWorkingTime { get; set; }
    public string TodayWorkingTimeFrom { get; set; }
    public string TodayWorkingTimeTo { get; set; }
}

public enum LanguageEnum
{
    Persian = 1,
    Arabic = 2,
    English = 3
}