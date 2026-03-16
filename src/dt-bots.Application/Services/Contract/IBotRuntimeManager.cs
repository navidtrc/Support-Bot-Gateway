namespace dt_bots.Application.Services.Contract;

public interface IBotRuntimeManager
{
    Task StartBotAsync(long companyId, string token, CancellationToken cancellationToken = default);
    Task StopBotAsync(long companyId);
    Task RestartBotAsync(long companyId, string token, CancellationToken cancellationToken = default);
}