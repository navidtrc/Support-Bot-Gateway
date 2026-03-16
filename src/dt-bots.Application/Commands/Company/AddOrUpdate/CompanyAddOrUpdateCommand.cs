using dt_bots.Application.Services.Bale;
using dt_bots.Application.Services.Telegram;
using dt_bots.Domain.Aggregates.Company.ValueObjects;
using Framework.Core.Contracts.Data.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace dt_bots.Application.Commands.Company.AddOrUpdate;

public record CompanyInputDto(
    long CompanyId,
    string ApiKey,
    bool IsActive,
    string? Token);

public interface ICompanyAddOrUpdateCommand
{
    Task<(bool isActive, string errorMessage)> AddOrUpdateTelegramAsync(CompanyInputDto companyDto,
        CancellationToken cancellationToken = default);

    Task<(bool isActive, string errorMessage)> AddOrUpdateBaleAsync(CompanyInputDto companyDto,
        CancellationToken cancellationToken = default);
}

public class CompanyAddOrUpdateCommand : ICompanyAddOrUpdateCommand
{
    private readonly ICommandRepository<Domain.Aggregates.Company.Company> _commandRepository;
    private readonly ILogger<CompanyAddOrUpdateCommand> _logger;
    private readonly IOptions<AppSettings> _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ITelegramBotRuntimeManager _telegramBotRuntimeManager;
    private readonly IBaleBotRuntimeManager _baleBotRuntimeManager;

    public CompanyAddOrUpdateCommand(ICommandRepository<Domain.Aggregates.Company.Company> commandRepository,
        ILogger<CompanyAddOrUpdateCommand> logger,
        IOptions<AppSettings> options,
        ITelegramBotRuntimeManager telegramBotRuntimeManager,
        IBaleBotRuntimeManager baleBotRuntimeManager,
        IHttpClientFactory httpClientFactory)
    {
        _commandRepository = commandRepository;
        _logger = logger;
        _options = options;
        _telegramBotRuntimeManager = telegramBotRuntimeManager;
        _baleBotRuntimeManager = baleBotRuntimeManager;
        _httpClientFactory = httpClientFactory;
    }


    private TelegramBotClient GetTelegramBotClient(string token)
    {
        TelegramBotClient client;
        if (_options.Value.Proxy.Enabled)
        {
            var httpClient = _httpClientFactory.CreateClient("TelegramBotClient");
            client = new TelegramBotClient(token, httpClient);
        }
        else
        {
            client = new TelegramBotClient(token);
        }

        return client;
    }

    private BaleBotClient GetBaleBotClient(string token) => new BaleBotClient(token);

    private async Task<bool> IsTelegramBotTokenValidAsync(string token)
    {
        try
        {
            var botClient = GetTelegramBotClient(token);
            var me = await botClient.GetMeAsync();
            Console.WriteLine($"Bot username: {me.Username}");
            return true;
        }
        catch (ApiRequestException ex) when (ex.ErrorCode == 401)
        {
            // Invalid token
            Console.WriteLine("Invalid bot token.");
            return false;
        }
        catch (Exception ex)
        {
            // Other issues (e.g., network, throttling)
            Console.WriteLine($"Error: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> IsBaleBotTokenValidAsync(string token)
    {
        try
        {
            var botClient = GetBaleBotClient(token);
            var me = await botClient.GetMeAsync();
            Console.WriteLine($"Bot username: {me.Username}");
            return true;
        }
        catch (ApiRequestException ex) when (ex.ErrorCode == 401)
        {
            // Invalid token
            Console.WriteLine("Invalid bot token.");
            return false;
        }
        catch (Exception ex)
        {
            // Other issues (e.g., network, throttling)
            Console.WriteLine($"Error: {ex.Message}");
            return false;
        }
    }

    public async Task<(bool isActive, string errorMessage)> AddOrUpdateTelegramAsync(CompanyInputDto companyDto,
        CancellationToken cancellationToken = default)
    {
        var company = await _commandRepository.Get
            .FirstOrDefaultAsync(f => f.CompanyId == companyDto.CompanyId, cancellationToken);

        if (companyDto.CompanyId < 1) return (false, $"Invalid company id.");

        if (companyDto.IsActive && !string.IsNullOrWhiteSpace(companyDto.Token))
        {
            var isValidToken = await IsTelegramBotTokenValidAsync(companyDto.Token!);
            if (!isValidToken)
                return (false, "Invalid token.");
        }

        // CREATE
        if (company is null)
        {
            if (!companyDto.IsActive)
                return (false, $"Company not found for id:{companyDto.CompanyId}.");

            var newCompany = Domain.Aggregates.Company.Company.Create(
                companyDto.CompanyId,
                companyDto.ApiKey,
                telegramToken: new Token(companyDto.Token!)
            );
            await _commandRepository.AddAsync(newCompany, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _telegramBotRuntimeManager.RestartBotAsync(companyDto.CompanyId, companyDto.Token!,
                cancellationToken);
            return (true, $"Company (Id:{companyDto.CompanyId}) Telegram bot now listening.");
        }

        // UPDATE: 
        if (!companyDto.IsActive)
        {
            company.DeactivateTelegramBot();
            await _commandRepository.UpdateAsync(company, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _telegramBotRuntimeManager.StopBotAsync(company.CompanyId);
            return (false, $"Company (Id:{companyDto.CompanyId}) Telegram bot deactivated.");
        }
        else if (companyDto.IsActive)
        {
            company.ActivateTelegramBot();
            await _commandRepository.UpdateAsync(company, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _telegramBotRuntimeManager.StartBotAsync(company.CompanyId,
                !string.IsNullOrEmpty(companyDto.Token) ? companyDto.Token! : company.TelegramToken.Value
                , cancellationToken);
            return (true, $"Company (Id:{companyDto.CompanyId}) Telegram bot activated.");
        }

        bool requiresBotRestart = false;

        if (!string.IsNullOrEmpty(companyDto.ApiKey) && !company.ApiKey.Equals(companyDto.ApiKey, StringComparison.OrdinalIgnoreCase))
        {
            company.UpdateCompanyApiKey(companyDto.ApiKey);
        }

        bool tokenChanged = !string.IsNullOrEmpty(companyDto.Token)
            && (!company.TelegramToken?.ToString()
                    ?.Equals(companyDto.Token, StringComparison.OrdinalIgnoreCase)
                ?? true);

        if (tokenChanged)
        {
            await _telegramBotRuntimeManager.StopBotAsync(company.CompanyId);
            company.UpdateTelegramToken(new Token(companyDto.Token!));
            company.ActivateTelegramBot();
            requiresBotRestart = true;
        }

        await _commandRepository.UpdateAsync(company, cancellationToken);
        await _commandRepository.CompleteAsync(cancellationToken);

        if (requiresBotRestart)
        {
            await _telegramBotRuntimeManager.RestartBotAsync(
                company.CompanyId, companyDto.Token!, cancellationToken);
        }

        return (true, "Company updated successfully");
    }

    public async Task<(bool isActive, string errorMessage)> AddOrUpdateBaleAsync(CompanyInputDto companyDto,
        CancellationToken cancellationToken = default)
    {
        var company = await _commandRepository.Get
            .FirstOrDefaultAsync(f => f.CompanyId == companyDto.CompanyId, cancellationToken);

        if (companyDto.CompanyId < 1) return (false, $"Invalid company id.");

        if (companyDto.IsActive && !string.IsNullOrWhiteSpace(companyDto.Token))
        {
            var isValidToken = await IsBaleBotTokenValidAsync(companyDto.Token!);
            if (!isValidToken)
                return (false, "Invalid token.");
        }


        // CREATE
        if (company is null)
        {
            if (!companyDto.IsActive)
                return (false, $"Company not found for id:{companyDto.CompanyId}.");

            var newCompany = Domain.Aggregates.Company.Company.Create(
                companyDto.CompanyId,
                companyDto.ApiKey,
                baleToken: new Token(companyDto.Token!)
            );
            await _commandRepository.AddAsync(newCompany, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _baleBotRuntimeManager.RestartBotAsync(companyDto.CompanyId, companyDto.Token!,
                cancellationToken);
            return (true, $"Company (Id:{companyDto.CompanyId}) Bale bot now listening.");
        }

        // UPDATE: 
        if (!companyDto.IsActive)
        {
            company.DeactivateBaleBot();
            await _commandRepository.UpdateAsync(company, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _baleBotRuntimeManager.StopBotAsync(company.CompanyId);
            return (false, $"Company (Id:{companyDto.CompanyId}) Bale bot deactivated.");
        }

        bool requiresBotRestart = false;

        if (!string.IsNullOrEmpty(companyDto.ApiKey) && !company.ApiKey.Equals(companyDto.ApiKey, StringComparison.OrdinalIgnoreCase))
        {
            company.UpdateCompanyApiKey(companyDto.ApiKey);
        }
        else if (companyDto.IsActive)
        {
            company.ActivateTelegramBot();
            await _commandRepository.UpdateAsync(company, cancellationToken);
            await _commandRepository.CompleteAsync(cancellationToken);
            await _baleBotRuntimeManager.StartBotAsync(company.CompanyId,
                !string.IsNullOrEmpty(companyDto.Token) ? companyDto.Token! : company.BaleToken.Value
                , cancellationToken);
            return (true, $"Company (Id:{companyDto.CompanyId}) Bale bot activated.");
        }

        bool tokenChanged = companyDto.Token is not null
            && (!company.BaleToken?.ToString()
                    ?.Equals(companyDto.Token, StringComparison.OrdinalIgnoreCase)
                ?? true);

        if (tokenChanged)
        {
            await _baleBotRuntimeManager.StopBotAsync(company.CompanyId);
            company.UpdateBaleToken(new Token(companyDto.Token!));
            company.ActivateBaleBot();
            requiresBotRestart = true;
        }

        await _commandRepository.UpdateAsync(company, cancellationToken);
        await _commandRepository.CompleteAsync(cancellationToken);

        if (requiresBotRestart)
        {
            await _baleBotRuntimeManager.RestartBotAsync(
                company.CompanyId, companyDto.Token!, cancellationToken);
        }

        return (true, "Company updated successfully");
    }
}