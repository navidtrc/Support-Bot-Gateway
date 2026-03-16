using System.Diagnostics.CodeAnalysis;
using System.Net;
using dt_bots.Domain.Resources;
using Framework.Core.Domain.Exceptions;

namespace dt_bots.Domain.Aggregates.Customer.Exception;

public class ChatIdValidationException : DomainException
{
    private const string _messageKey = nameof(ChatIdValidationException);
    public ChatIdValidationException(string chatId) : base(HttpStatusCode.BadRequest, string.Format(_messageKey.MessageText(), chatId))
    { }

    [DoesNotReturn]
    public static void Throw(string chatId)
    {
        throw new ChatIdValidationException(chatId);
    }
}