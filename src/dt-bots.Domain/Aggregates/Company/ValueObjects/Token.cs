using dt_bots.Domain.Aggregates.Company.Exception;
using Framework.Core.Domain.ValueObjects;
using Newtonsoft.Json;

namespace dt_bots.Domain.Aggregates.Company.ValueObjects;

public class Token : BaseValueObject<Token>
{
    public string Value { get; private set; }

    public Token(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TokenValidationException.Throw(token);
        }

        Value = token;
    }

    // Implement the abstract method to provide the equality components
    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    // Optional: You can implement your custom validation logic for the token format
    public bool IsValid()
    {
        // Add actual validation for Telegram bot token format if needed
        return Value.StartsWith("bot", StringComparison.OrdinalIgnoreCase);
    }

    // Override ToString() if you want a more meaningful string representation
    public override string ToString()
    {
        return Value;
    }

    private Token()
    {
    }
}