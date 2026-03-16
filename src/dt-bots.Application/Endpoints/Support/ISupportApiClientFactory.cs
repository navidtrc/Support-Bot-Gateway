namespace dt_bots.Application.Endpoints.Support;

public interface ISupportApiClientFactory
{
    SupportApiClient Create(string apiToken, SupportApiClient.ToolType toolType);
}