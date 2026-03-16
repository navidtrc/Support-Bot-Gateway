using System.Diagnostics.CodeAnalysis;
using System.Net;
using dt_bots.Domain.Resources;
using Framework.Core.Domain.Exceptions;

namespace dt_bots.Domain.Aggregates.Company.Exception;

public class TokenValidationException : DomainException
{
    private const string _messageKey = nameof(TokenValidationException);
    public TokenValidationException(string token) : base(HttpStatusCode.BadRequest, string.Format(_messageKey.MessageText(), token))
    { }

    [DoesNotReturn]
    public static void Throw(string token)
    {
        throw new TokenValidationException(token);
    }
}