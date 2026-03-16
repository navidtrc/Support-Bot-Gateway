using System.Net;
using dt_bots.Application.Endpoints.Support.Dto;
using dt_bots.Application.Exceptions;
using RestSharp;

namespace dt_bots.Application.Endpoints.Support;

public class SupportApiClient
{
    private readonly string _apiToken;
    private readonly ToolType _toolType;
    private readonly ILogger<SupportApiClient> _logger;
    private readonly AppSettings _appSetting;
    private IRestClient _restClient;

    public enum ToolType
    {
        Telegram = 300,
        Bale = 301
    }

    public SupportApiClient(AppSettings appSetting, string apiToken, ToolType toolType, ILogger<SupportApiClient> logger)
    {
        _apiToken = apiToken;
        _toolType = toolType;
        _logger = logger;
        _appSetting = appSetting;
        _restClient = new RestClient(new RestClientOptions(appSetting.Microservices.SupportApiClient.BaseUrl)
        {
            MaxTimeout = 10000
        });
    }

    public async Task<UploadAttachmentResponseDto> UploadAttachmentAsync(
        Guid customerId,
        string fileName,
        Stream fileStream,
        CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.Attachment.Upload.Path.Replace("{version}", "1");

        var request = new RestRequest(url, Method.Post);

        request.AddHeader("X-API-Key", _apiToken);
        request.AddHeader("X-System-Type", "0");
        request.AddHeader("X-Tool-Type", ((int)_toolType).ToString());

        request.AlwaysMultipartFormData = true;

        request.AddParameter("CustomerId", customerId);

        if (fileStream.CanSeek)
            fileStream.Position = 0;

        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms, cancellationToken);
        var fileBytes = ms.ToArray();
        var mimeType = GetMimeTypeFromFileName(fileName);

        request.AddFile("File", fileBytes, fileName, mimeType);

        var response = await _restClient.ExecuteAsync<UploadAttachmentResponseDto>(request, cancellationToken);

        if (!response.IsSuccessful || response.Data == null)
        {
            _logger.LogError("UploadAttachment failed {@Resp}",
                new {
                    Code = (int)response.StatusCode,
                    response.ResponseStatus,
                    response.ErrorMessage,
                    Error = response.ErrorException?.ToString(),
                    Uri = response.ResponseUri?.ToString(),
                    Headers = response.Headers?.ToDictionary(h => h.Name!, h => h.Value?.ToString()),
                    Content = Truncate(response.Content, 4000)
                });

            static string? Truncate(string? s, int max)
            {
                if (string.IsNullOrEmpty(s)) 
                    return s;

                if (max <= 0) 
                    return string.Empty;

                return s.Length <= max 
                    ? s 
                    : s.Substring(0, max) + "…"; // add ellipsis when cut
            }

            return new UploadAttachmentResponseDto
            {
                IsSuccessful = false
            };
            
        }

        return response.Data;
    }

    private string GetMimeTypeFromFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName)?.ToLowerInvariant();

        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".mp3" => "audio/mpeg",
            ".ogg" => "audio/ogg",
            ".wav" => "audio/wav",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }

    public async Task<StartChatResponseDto> StartChatAsync(string customerId, string zone,
        CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.Chat.CreateRoom.Path.Replace("{version}", "1");
        var request = new RestRequest(url, Method.Post)
            .AddHeader("X-System-Type", "0")
            .AddHeader("X-API-Key", _apiToken)
            .AddHeader("X-Tool-Type", ((int)_toolType).ToString())
            .AddHeader("Content-Type", "application/json")
            .AddJsonBody(new
            {
                customerId = customerId,
                zone = zone,
                debugMode = true,
                smartFlowId = 0
            });

        var response = await _restClient.ExecuteAsync<StartChatResponseDto>(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Forbidden)
            throw new UserBlockedException();
        
        if (!response.IsSuccessful || response.Data == null)
        {
            throw new HttpRequestException(
                $"Customer Service failed to create room key. Message: {response.Content}");
        }

        return response.Data;
    }

    public async Task<RoomStatusResponseDto> GetRoomStatusAsync(string roomKey,
        CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.Chat.GetStatus.Path
            .Replace("{version}", "1")
            .Replace("{roomKey}", roomKey);
        var request = new RestRequest(url);
        request.AddHeader("X-System-Type", "0");
        request.AddHeader("X-API-Key", _apiToken);
        request.AddHeader("X-Tool-Type", ((int)_toolType).ToString());
        var response = await _restClient.ExecuteGetAsync<RoomStatusResponseDto>(request, cancellationToken);
        if (!response.IsSuccessful || response.Data?.Data == null)
        {
            throw new HttpRequestException($"Failed to fetch knowledge articles. Status: {response.StatusCode}");
        }

        return response.Data;
    }

    public async Task<KnowledgeBaseDetailResponseDto> GetKnowledgeBaseArticlesByCategoryAsync(long id,
        CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.KnowledgeBase.GetDetailsByBaseId.Path
            .Replace("{version}", "1")
            .Replace("{id}", id.ToString());
        var request = new RestRequest(url);
        request.AddHeader("X-System-Type", "0");
        request.AddHeader("X-API-Key", _apiToken);
        request.AddHeader("X-Tool-Type", ((int)_toolType).ToString());
        var response = await _restClient.ExecuteGetAsync<KnowledgeBaseDetailResponseDto>(request, cancellationToken);
        if (!response.IsSuccessful || response.Data?.Data == null)
        {
            throw new HttpRequestException($"Failed to fetch knowledge base articles. Status: {response.StatusCode}");
        }

        return response.Data;
    }

    public async Task<KnowledgeBaseResponseDto> GetKnowledgeBaseCategoriesAsync(
        CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.KnowledgeBase.List.Path.Replace("{version}", "1");
        var request = new RestRequest(url, Method.Post)
            .AddHeader("X-System-Type", "0")
            .AddHeader("X-API-Key", _apiToken)
            .AddHeader("X-Tool-Type", ((int)_toolType).ToString())
            .AddHeader("Content-Type", "application/json")
            .AddJsonBody(new
            {
                offset = 0,
                count = 0,
                search = ""
            });

        var response = await _restClient.ExecuteAsync<KnowledgeBaseResponseDto>(request, cancellationToken);

        if (!response.IsSuccessful || response.Data == null)
        {
            throw new HttpRequestException(
                $"Failed to fetch FAQs. Status: {response.StatusCode}, Error: {response.ErrorMessage}");
        }

        return response.Data;
    }

    public async Task<FaqsResponseDto> GetFaqsAsync(CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.Faq.List.Path.Replace("{version}", "1");
        var request = new RestRequest(url, Method.Post)
            .AddHeader("X-System-Type", "0")
            .AddHeader("X-API-Key", _apiToken)
            .AddHeader("X-Tool-Type", ((int)_toolType).ToString())
            .AddHeader("Content-Type", "application/json")
            .AddJsonBody(new
            {
                offset = 0,
                count = 0,
                search = ""
            });

        var response = await _restClient.ExecuteAsync<FaqsResponseDto>(request, cancellationToken);

        if (!response.IsSuccessful || response.Data == null)
        {
            throw new HttpRequestException(
                $"Failed to fetch FAQs. Status: {response.StatusCode}, Error: {response.ErrorMessage}");
        }

        return response.Data;
    }

    public async Task<ChatSettingsResponseDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var url = _appSetting.Microservices.SupportApiClient.Settings.GetSettings.Path.Replace("{version}", "1");
        var request = new RestRequest(url);
        request.AddHeader("X-System-Type", "0");
        request.AddHeader("X-API-Key", _apiToken);
        request.AddHeader("X-Tool-Type", ((int)_toolType).ToString());
        var response = await _restClient.ExecuteGetAsync<ChatSettingsResponseDto>(request, cancellationToken);
        return response.Data;
    }
}

public static class StreamExtensions
{
    public static byte[] CopyToMemory(this Stream input)
    {
        using var ms = new MemoryStream();
        input.CopyTo(ms);
        return ms.ToArray();
    }
}