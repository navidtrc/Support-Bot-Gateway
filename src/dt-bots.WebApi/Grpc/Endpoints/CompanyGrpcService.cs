using Bots;
using dt_bots.Application.Commands.Company.AddOrUpdate;
using Grpc.Core;

namespace dt_bots.WebApi.Grpc.Endpoints;

public class CompanyGrpcService : BotGrpc.BotGrpcBase
{
    private readonly ICompanyAddOrUpdateCommand _companySyncService;

    public CompanyGrpcService(ICompanyAddOrUpdateCommand companySyncService)
    {
        _companySyncService = companySyncService;
    }

    public override async Task<ResponseDto> SaveOrUpdateTelegram(BotDto request, ServerCallContext context)
    {
        var response = await _companySyncService.AddOrUpdateTelegramAsync(new CompanyInputDto(request.CompanyId,
            request.ApiKey,
            request.IsActive,
            request.BotToken
        ));
        return new ResponseDto()
        {
            IsActive = response.isActive,
            ErrorMessage = response.errorMessage,
        };
    }

    public override async Task<ResponseDto> SaveOrUpdateBale(BotDto request, ServerCallContext context)
    {
        var response = await _companySyncService.AddOrUpdateBaleAsync(new CompanyInputDto(request.CompanyId,
            request.ApiKey,
            request.IsActive,
            request.BotToken
        ));
        return new ResponseDto()
        {
            IsActive = response.isActive,
            ErrorMessage = response.errorMessage,
        };
    }
}