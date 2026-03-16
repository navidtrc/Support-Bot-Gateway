using dt_bots.Domain.Aggregates.Customer.Enums;
using dt_bots.Domain.Aggregates.Customer.ValueObjects;
using Framework.Core.Domain.Entities;

namespace dt_bots.Domain.Aggregates.Customer;

public class Customer : AggregateRoot
{
    public Guid CustomerId { get; private set; }
    public ChatId ChatId { get; private set; }
    public BotPlatform Platform { get; private set; }
    public string? RequestedDeepLink { get; private set; }

    public static Customer? Create(
        ChatId chatId,
        BotPlatform platform,
        string? requestedDeepLink
    )
    {
        Customer? customer = new Customer
        {
            CustomerId = Guid.NewGuid(),
            ChatId = chatId,
            Platform = platform,
            RequestedDeepLink = requestedDeepLink
        };
        return customer;
    }

    public void UpdateDeepLink(string link)
    {
        RequestedDeepLink = link;
    }

    // EF Constructor
    private Customer()
    {
    }
}