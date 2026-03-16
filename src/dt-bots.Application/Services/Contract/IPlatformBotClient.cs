using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace dt_bots.Application.Services.Contract;

public interface IPlatformBotClient
{
    Task<int> SendTextMessageAsync(string chatId, string text,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown, CancellationToken cancellationToken = default);

    Task EditTextMessageWithUrlAsync(string chatId,
        int messageId,
        string newText,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        CancellationToken cancellationToken = default);
    
    Task EditMessageAsync(string chatId, int messageId, string newText,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown,
        CancellationToken cancellationToken = default);

    Task<Stream?> GetFileAsync(string fileId, string token, CancellationToken cancellationToken);

    Task DeleteMessageAsync(string chatId, int messageId,
        CancellationToken cancellationToken = default);
}