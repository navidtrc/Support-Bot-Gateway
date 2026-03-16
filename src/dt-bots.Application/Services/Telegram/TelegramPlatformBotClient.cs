using dt_bots.Application.Services.Contract;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace dt_bots.Application.Services.Telegram;

public class TelegramPlatformBotClient : IPlatformBotClient
{
    private readonly ITelegramBotClient _botClient;

    public TelegramPlatformBotClient(ITelegramBotClient botClient)
    {
        _botClient = botClient;
    }

    public async Task<int> SendTextMessageAsync(string chatId, string text,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown,
        CancellationToken cancellationToken = default)
    {
        InlineKeyboardMarkup? markup = null;
        if (inlineKeyboard != null)
        {
            markup = new InlineKeyboardMarkup(
                inlineKeyboard.Select(row =>
                    row.Select(button => InlineKeyboardButton.WithCallbackData(button.Text, button.CallbackData))
                        .ToArray()
                )
            );
        }

        Message message = await _botClient.SendTextMessageAsync(chatId, text, parseMode, replyMarkup: markup,
            cancellationToken: cancellationToken);
        return message.MessageId;
    }

    public async Task EditTextMessageWithUrlAsync(string chatId, int messageId, string newText, 
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        CancellationToken cancellationToken = default)
    {
        InlineKeyboardMarkup? markup = null;

        if (inlineKeyboard != null)
        {
            markup = new InlineKeyboardMarkup(
                inlineKeyboard.Select(row =>
                    row
                        .Select(button =>
                        {
                            if (button.CallbackData == "back")
                            {
                                return InlineKeyboardButton.WithCallbackData(button.Text, button.CallbackData);
                            }
                            return InlineKeyboardButton.WithUrl(button.Text, button.CallbackData);
                        })
                        .ToArray()
                )
            );
        } 
        

        await _botClient.EditMessageTextAsync(
            chatId: chatId,
            messageId: messageId,
            text: newText,
            replyMarkup: markup,
            cancellationToken: cancellationToken);
    }

    public async Task EditMessageAsync(string chatId, int messageId, string newText,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown,
        CancellationToken cancellationToken = default)
    {
        InlineKeyboardMarkup? markup = null;

        if (inlineKeyboard != null)
        {
            markup = new InlineKeyboardMarkup(
                inlineKeyboard.Select(row =>
                    row.Select(button => InlineKeyboardButton.WithCallbackData(button.Text, button.CallbackData))
                        .ToArray()
                )
            );
        }

        await _botClient.EditMessageTextAsync(
            chatId: chatId,
            messageId: messageId,
            text: newText,
            parseMode: parseMode,
            replyMarkup: markup,
            cancellationToken: cancellationToken);
    }
    
    public async Task DeleteMessageAsync(string chatId, int messageId,
        CancellationToken cancellationToken = default)
    {
        await _botClient.DeleteMessageAsync(
            chatId: chatId,
            messageId: messageId,
            cancellationToken: cancellationToken);
    }

    public async Task<Stream?> GetFileAsync(string fileId, string token, CancellationToken cancellationToken)
    {
        var file = await _botClient.GetFileAsync(fileId, cancellationToken);
        var fileUrl = $"https://api.telegram.org/file/bot{token}/{file.FilePath}";

        var httpClient = new HttpClient();
        var responseStream = await httpClient.GetStreamAsync(fileUrl, cancellationToken);

        var memoryStream = new MemoryStream();
        await responseStream.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0;
        return memoryStream;
    }
}