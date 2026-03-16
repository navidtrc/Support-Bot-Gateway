using ChatId = dt_bots.Domain.Aggregates.Customer.ValueObjects.ChatId;

namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{


    private async Task<(Company, Customer, ChatSettingsResponseDto)> CollectDataAsync(ReceivedMessageDto request,
        CancellationToken cancellationToken)
    {
        var company = await GetCompanyAsync(request.CompanyId, cancellationToken);
        var customer = await GetCustomerAsync(request.ChatId, request.ToolType, request.DeepLink, cancellationToken);
        var settings = await GetCompanySettingsAsync(company, customer, request.ToolType, cancellationToken);
        return (company, customer, settings);
    }
    private async Task<(Company, Customer, ChatSettingsResponseDto)> CollectDataWithRetryAsync(ReceivedMessageDto request,
        CancellationToken cancellationToken)
    {
        (Company, Customer, ChatSettingsResponseDto) result;
        try
        {
            result = await CollectDataAsync(request, cancellationToken);
        }
        catch (Exception e)
        {
            result = await CollectDataAsync(request, cancellationToken);
        }
        return result;
    }


    private async Task<Customer> GetCustomerAsync(string chatId,
        SupportApiClient.ToolType toolType,
        string deepLink,
        CancellationToken cancellationToken)
    {
        var redisKey = $"customerChatId:{toolType.ToString().ToLower()}:{chatId}";

        var customer = await _redisService.GetAsync<Customer>(redisKey);
        if (customer is null)
        {
            customer = await _customerRepository.Get.SingleOrDefaultAsync(c => c.ChatId.Value == chatId,
                cancellationToken);
            if (customer != null)
            {
                if (customer.RequestedDeepLink != deepLink)
                {
                    var updateCustomer = await _customerRepository.Get.SingleOrDefaultAsync(f => f.Id == customer.Id);
                    updateCustomer.UpdateDeepLink(deepLink);
                    await _customerRepository.UpdateAsync(updateCustomer, cancellationToken);
                    await _customerRepository.CompleteAsync(cancellationToken);
                    customer = updateCustomer;
                }

                await _redisService.SetAsync(redisKey, customer, TimeSpan.FromHours(3));
                await _redisService.SetAsync($"customerId:{toolType.ToString().ToLower()}:{customer.CustomerId}",
                    customer,
                    TimeSpan.FromHours(3));
                return customer;
            }

            customer = Customer.Create(
                chatId: new ChatId(chatId),
                platform: toolType == SupportApiClient.ToolType.Bale ? BotPlatform.Bale : BotPlatform.Telegram,
                deepLink);

            await _customerRepository.AddAsync(customer, cancellationToken);
            await _customerRepository.CompleteAsync(cancellationToken);

            await _redisService.SetAsync(redisKey, customer, TimeSpan.FromHours(3));
            await _redisService.SetAsync($"customerId:{toolType.ToString().ToLower()}:{customer.CustomerId}",
                customer,
                TimeSpan.FromHours(3));
            return customer;
        }
        
        if (!string.IsNullOrEmpty(deepLink) && customer.RequestedDeepLink != deepLink)
        {
            var updateCustomer = await _customerRepository.Get.SingleOrDefaultAsync(f => f.Id == customer.Id);
            updateCustomer.UpdateDeepLink(deepLink);
            await _customerRepository.UpdateAsync(updateCustomer, cancellationToken);
            await _customerRepository.CompleteAsync(cancellationToken);
            
            await _redisService.RemoveAsync(redisKey);
            await _redisService.RemoveAsync($"customerId:{toolType.ToString().ToLower()}:{updateCustomer.CustomerId}");
            
            await _redisService.SetAsync(redisKey, updateCustomer, TimeSpan.FromHours(3));
            await _redisService.SetAsync($"customerId:{toolType.ToString().ToLower()}:{updateCustomer.CustomerId}",
                updateCustomer,
                TimeSpan.FromHours(3));
        }

        return customer;
    }

    private async Task<Company> GetCompanyAsync(long companyId, CancellationToken cancellationToken)
    {
        var redisKey = $"company:telegram:{companyId}";
        return await _redisService.GetOrCreateAsync(redisKey, async () =>
        {
            var company =
                await _companyRepository.Get.SingleOrDefaultAsync(c => c.CompanyId == companyId, cancellationToken);
            return company ?? throw new Exception("Company not found");
        });
    }

    private async Task<LanguageEnum> GetLanguage(string chatId)
    {
        return await _redisService.GetAsync<LanguageEnum>($"lang:{chatId}");
    }

    private async Task<ChatSettingsResponseDto> GetCompanySettingsAsync(Company company,
        Customer customer,
        SupportApiClient.ToolType toolType,
        CancellationToken cancellationToken)
    {
        try
        {
            var redisKey1 = $"settings:{toolType.ToString().ToLower()}:{company.CompanyId}";
            var cache = await _redisService.GetAsync<ChatSettingsResponseDto>(redisKey1);
            if (cache == null || cache.Data == null)
            {
                var client = _supportApiClientFactory.Create(company.ApiKey, toolType);
                var settings = await client.GetSettingsAsync(cancellationToken);
                await _redisService.SetAsync(redisKey1, settings);
                await _redisService.SetAsync($"lang:{customer.ChatId}", settings.Data.Language);
                return settings;
            }
            return cache;

            // return await _redisService.GetOrCreateAsync(redisKey1, async () =>
            // {
            //     var client = _supportApiClientFactory.Create(company.ApiKey, toolType);
            //     var settings = await client.GetSettingsAsync(cancellationToken);
            //
            //     await _redisService.SetAsync($"lang:{customer.ChatId}", settings.Data.Language);
            //
            //     return settings ?? throw new Exception("Settings not found");
            // });
        }
        catch (NullReferenceException ex)
        {
            // Log variable states to know which one is null
            _logger.LogError(ex,
                "NullReferenceException in GetCompanySettingsAsync. " + "company: {@Company}, customer: {@Customer}, toolType: {ToolType}, cancellationToken: {HasCancellationToken}",
                company,
                customer,
                toolType,
                cancellationToken);
            throw;
        }

    }
    public async Task<ChatSettingsResponseDto> RefreshCompanySettingsAsync(
        Company company,
        Customer customer,
        SupportApiClient.ToolType toolType,
        CancellationToken cancellationToken)
    {
        var redisKey = $"settings:{toolType.ToString().ToLower()}:{company.CompanyId}";
        var langKey = $"lang:{customer.ChatId}";

        // Step 1: Clear existing cached settings
        await _redisService.RemoveAsync(redisKey);
        await _redisService.RemoveAsync(langKey);

        // Step 2: Fetch fresh settings from API
        var client = _supportApiClientFactory.Create(company.ApiKey, toolType);
        var settings = await client.GetSettingsAsync(cancellationToken);

        if (settings == null)
            throw new Exception("Settings not found");

        // Step 3: Cache the new settings and language
        await _redisService.SetAsync(redisKey, settings, TimeSpan.FromHours(3));
        await _redisService.SetAsync(langKey, settings.Data.Language, TimeSpan.FromHours(3));

        return settings;
    }
}