namespace dt_bots.Application.Endpoints.Support;

public class SupportApiClientFactory : ISupportApiClientFactory
{
    private readonly ILogger<SupportApiClient> _logger;
    private readonly AppSettings _appSetting;

    public SupportApiClientFactory(IOptions<AppSettings> appSetting, ILogger<SupportApiClient> logger)
    {
        _logger = logger;
        _appSetting = appSetting.Value;
    }

    public SupportApiClient Create(string apiToken, SupportApiClient.ToolType toolType)
    {
        return new SupportApiClient(_appSetting, apiToken, toolType, _logger);
    }
}