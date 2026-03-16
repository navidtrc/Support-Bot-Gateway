using dt_bots.Application.Services.SupportHub.HubDtos;
using Framework.Core.Contracts.Cache;

namespace dt_bots.Application.Services.FormMessage;

public interface IFormMessageFlowFactory
{
    Task<FormMessageFlow> CreateAsync(string roomKey);
}

public class FormMessageFlowFactory : IFormMessageFlowFactory
{
    private readonly IRedisCacheService _redisCacheService;

    public FormMessageFlowFactory(IRedisCacheService redisCacheService)
    {
        _redisCacheService = redisCacheService;
    }


    public async Task<FormMessageFlow> CreateAsync(string roomKey)
    {
        var nav = new FormMessageFlow(_redisCacheService, roomKey);
        await nav.InitializeAsync();
        return nav;
    }
}

public class FormMessageFlow
{
    private readonly IRedisCacheService _redisCacheService;
    private string RedisKey => $"formmessage:{RoomKey}";
    public string RoomKey { get; private set; }
    public List<FlowDetail> Steps { get; private set; } = new();

    public FormMessageFlow(IRedisCacheService redisCacheService,
        string roomKey)
    {
        _redisCacheService = redisCacheService;
        RoomKey = roomKey;
    }

    public async Task InitializeAsync()
    {
        var dto = await _redisCacheService.GetAsync<FormMessageCacheDto>(RedisKey);

        if (dto != null && dto.Steps.Count > 0)
        {
            RoomKey = dto.RoomKey;
            Steps = dto.Steps;
        }
    }

    public FlowDetail CurrentStep => Steps.LastOrDefault();

    public async Task UpdateAnswerId(int? messageId)
    {
        CurrentStep.AnswerMessageId = messageId;
        await SaveAsync();
    }

    public async Task AddAsync(HubDataDisplayFormMessageDto dto, int questionMessageId)
    {
        Steps.Add(new()
        {
            QuestionMessageId = questionMessageId,
            VariableId = dto.VariableId,
            Suggestions = dto.Suggestions,
            Title = dto.Title,
            Type = dto.Type,
            Value = dto.Value,
            ErrorMessage = dto.ErrorMessage,
            HasError = dto.HasError,
            IsDisable = dto.IsDisable
        });
        await SaveAsync();
    }

    public async Task FillStepAsync(HubDataDisplayFormMessageDto dto, int answerMessageId)
    {
        var currentStep = CurrentStep;
        currentStep.Value = dto.Value;
        currentStep.AnswerMessageId = answerMessageId;
        await SaveAsync();
    }

    public async Task ResetAsync()
    {
        Steps.Clear();
        await SaveAsync();
    }

    public async Task SaveAsync()
    {
        var dto = new FormMessageCacheDto
        {
            RoomKey = RoomKey,
            Steps = Steps
        };

        await _redisCacheService.SetAsync(RedisKey, dto, TimeSpan.FromHours(3));
    }
}

public class FlowDetail
{
    public long VariableId { get; set; }
    public int QuestionMessageId { get; set; }
    public int? AnswerMessageId { get; set; }
    public string Title { get; set; }
    public string Value { get; set; }
    public SmartFlowVariableType Type { get; set; }
    public List<string> Suggestions { get; set; }
    public bool HasError { get; set; }
    public string ErrorMessage { get; set; }
    public bool IsDisable { get; set; }
}

public class FormMessageCacheDto
{
    public string RoomKey { get; set; }
    public List<FlowDetail> Steps { get; set; }
}