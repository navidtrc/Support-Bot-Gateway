using System.Text;
using System.Text.Json;

namespace dt_bots.Application.Services.Bale;

public class BaleBotClient
{
    private readonly HttpClient _httpClient;
    private readonly string _token;

    public BaleBotClient(string token)
    {
        _token = token;
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri($"https://tapi.bale.ai/bot{token}/")
        };
        _httpClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    }
    public BaleBotClient(string token, HttpClient httpClient)
    {
        _token = token;
        _httpClient = httpClient;

        _httpClient.BaseAddress = new Uri($"https://tapi.bale.ai/bot{token}/");
        _httpClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<List<BaleUpdate>> GetUpdatesAsync(long? offset = null)
    {
        var url = "getUpdates?timeout=30";
        if (offset != null)
            url += $"&offset={offset}";

        var response = await _httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<BaleUpdateResponse>(json);
        return result?.Result ?? new();
    }


    public async Task<int> SendTextMessageAsync(
        string chatId,
        string text,
        BaleInlineReplyMarkup? inlineKeyboard = null,
        CancellationToken cancellationToken = default)
    {
        var payload = new BaleSendMessageRequest
        {
            ChatId = chatId,
            Text = text,
            ReplyMarkup = inlineKeyboard
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8,
            "application/json");

        var response = await _httpClient.PostAsync("sendMessage", content, cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<BaleSendMessageResponse>(json);

        if (result?.Result?.MessageId != null)
            return result.Result.MessageId;
        throw new InvalidOperationException("Failed to retrieve message_id from Bale response.");
    }

    public async Task EditMessageAsync(string chatId, int messageId, string newText,
        BaleInlineReplyMarkup? inlineKeyboard = null,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            chat_id = chatId,
            message_id = messageId,
            text = newText,
            reply_markup = inlineKeyboard
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("editMessageText", content, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<Stream?> GetFileAsync(string fileId, CancellationToken cancellationToken = default)
    {
        var getFileResponse = await _httpClient.GetAsync($"getFile?file_id={fileId}", cancellationToken);
        getFileResponse.EnsureSuccessStatusCode();

        var json = await getFileResponse.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<BaleFileResponse>(json);
        var filePath = result?.Result?.FilePath;

        if (string.IsNullOrEmpty(filePath)) return null;

        var fileUrl = $"https://tapi.bale.ai/file/bot{_token}/{filePath}";
        return await _httpClient.GetStreamAsync(fileUrl, cancellationToken);
    }

    public async Task DeleteMessageAsync(string chatId, int messageId, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            chat_id = chatId,
            message_id = messageId
        };

        var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("deleteMessage", content, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
    
    public async Task<BaleUser?> GetMeAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("getMe", cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<BaleGetMeResponse>(json);

        return result?.Result;
    }
}