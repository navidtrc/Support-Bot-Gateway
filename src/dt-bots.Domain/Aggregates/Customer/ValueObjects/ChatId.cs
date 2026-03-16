using dt_bots.Domain.Aggregates.Customer.Exception;
using Framework.Core.Domain.ValueObjects;

namespace dt_bots.Domain.Aggregates.Customer.ValueObjects;

public class ChatId : BaseValueObject<ChatId>
{
    public string Value { get; private set; }

    public ChatId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            ChatIdValidationException.Throw(value);
        }

        Value = value;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString()
    {
        return Value;
    }

    private ChatId()
    {
    }
}