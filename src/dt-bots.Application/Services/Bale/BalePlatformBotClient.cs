using dt_bots.Application.Services.Contract;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace dt_bots.Application.Services.Bale;

public class BalePlatformBotClient : IPlatformBotClient
{
    private readonly BaleBotClient _botClient;

    public BalePlatformBotClient(BaleBotClient botClient)
    {
        _botClient = botClient;
    }

    public async Task<int> SendTextMessageAsync(string chatId, string text,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown,
        CancellationToken cancellationToken = default)
    {
        BaleInlineReplyMarkup? markup = null;
        if (inlineKeyboard != null)
        {
            markup = new BaleInlineReplyMarkup
            {
                InlineKeyboard = inlineKeyboard.Select(row =>
                    row.Select(button => new BaleInlineKeyboardButton
                    {
                        Text = button.Text,
                        CallbackData = button.CallbackData
                    }).ToList()
                ).ToList()
            };
        }

        return await _botClient.SendTextMessageAsync(chatId, text, markup, cancellationToken);
    }
    
    public async Task EditTextMessageWithUrlAsync(string chatId, int messageId, string newText,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        CancellationToken cancellationToken = default)
    {
        BaleInlineReplyMarkup? markup = null;
        if (inlineKeyboard != null)
        {
            markup = new BaleInlineReplyMarkup
            {
                InlineKeyboard = inlineKeyboard.Select(row =>
                    row.Select(button => new BaleInlineKeyboardButton
                    {
                        Text = button.Text,
                        Url = button.CallbackData,
                    }).ToList()
                ).ToList()
            };
        }

        await _botClient.EditMessageAsync(chatId, messageId, newText, markup, cancellationToken);
    }

    public async Task EditMessageAsync(string chatId, int messageId, string newText,
        IEnumerable<IEnumerable<(string Text, string CallbackData)>>? inlineKeyboard = null,
        ParseMode parseMode = ParseMode.Markdown,
        CancellationToken cancellationToken = default)
    {
        BaleInlineReplyMarkup? markup = null;
        if (inlineKeyboard != null)
        {
            markup = new BaleInlineReplyMarkup
            {
                InlineKeyboard = inlineKeyboard.Select(row =>
                    row.Select(button => new BaleInlineKeyboardButton
                    {
                        Text = button.Text,
                        CallbackData = button.CallbackData
                    }).ToList()
                ).ToList()
            };
        }

        await _botClient.EditMessageAsync(chatId, messageId, newText, markup, cancellationToken);
    }

    public async Task<Stream?> GetFileAsync(string fileId, string token, CancellationToken cancellationToken)
    {
        return await _botClient.GetFileAsync(fileId, cancellationToken);
    }

    public async Task DeleteMessageAsync(string chatId, int messageId, CancellationToken cancellationToken = default)
    {
        await _botClient.DeleteMessageAsync(chatId, messageId, cancellationToken);
    }
}