using dt_bots.Domain.Aggregates.Company.ValueObjects;
using Framework.Core.Domain.Entities;

namespace dt_bots.Domain.Aggregates.Company;

public class Company : AggregateRoot
{
    public long CompanyId { get; private set; }
    public string ApiKey { get; private set; }
    public Token? TelegramToken { get; private set; }
    public bool IsTelegramActive { get; private set; }
    public Token? BaleToken { get; private set; }
    public bool IsBaleActive { get; private set; }


    public static Company Create(
        long companyId,
        string apiKey,
        Token? telegramToken = null,
        Token? baleToken = null
    )
    {
        Company company = new Company
        {
            CompanyId = companyId,
            ApiKey = apiKey,
            TelegramToken = telegramToken,
            IsTelegramActive = telegramToken != null,
            BaleToken = baleToken,
            IsBaleActive = baleToken != null
        };
        return company;
    }

    public void UpdateCompanyApiKey(string apiKey)
    {
        ApiKey = apiKey;
    }

    public void UpdateTelegramToken(Token token)
    {
        TelegramToken = token;
    }
    
    public void UpdateBaleToken(Token token)
    {
        BaleToken = token;
    }

    public void DeactivateTelegramBot()
    {
        IsTelegramActive = false;
    }
    
    public void ActivateTelegramBot()
    {
        IsTelegramActive = true;
    }

    public void DeactivateBaleBot()
    {
        IsBaleActive = false;
    }
    
    public void ActivateBaleBot()
    {
        IsBaleActive = true;
    }


    // EF Constructor
    private Company()
    {
        IsTelegramActive = false;
        IsBaleActive = false;
    }
}