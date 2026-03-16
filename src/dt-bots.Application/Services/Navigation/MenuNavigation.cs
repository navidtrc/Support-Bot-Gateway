using Framework.Core.Contracts.Cache;

namespace dt_bots.Application.Services.Navigation;

public interface IMenuNavigationFactory
{
    Task<MenuNavigation> CreateAsync(string chatId, int messageId);
}

public class MenuNavigationFactory : IMenuNavigationFactory
{
    private readonly IRedisCacheService _redisCacheService;

    public MenuNavigationFactory(IRedisCacheService redisCacheService)
    {
        _redisCacheService = redisCacheService;
    }


    public async Task<MenuNavigation> CreateAsync(string chatId, int menuMessageId)
    {
        var nav = new MenuNavigation(_redisCacheService, chatId, menuMessageId);
        await nav.InitializeAsync();
        return nav;
    }
}

public class MenuNavigation
{
    private readonly IRedisCacheService _redisCacheService;
    private string RedisKey => $"menu:{ChatId}";
    public string ChatId { get; private set; }
    public int MenuMessageId { get; set; }
    public Stack<MenuDetailDto> NavigationSteps { get; private set; } = new();

    public MenuNavigation(IRedisCacheService redisCacheService,
        string chatId,
        int menuMessageId)
    {
        _redisCacheService = redisCacheService;
        ChatId = chatId;
        MenuMessageId = menuMessageId;
    }

    public async Task InitializeAsync()
    {
        var dto = await _redisCacheService.GetAsync<MenuNavigationCacheDto>(RedisKey);

        if (dto != null && dto.NavigationSteps.Length > 0)
        {
            ChatId = dto.ChatId;
            MenuMessageId = dto.MenuMessageId;
            NavigationSteps = new Stack<MenuDetailDto>(dto.NavigationSteps.Reverse());
        }
    }

    public MenuDetailDto CurrentStep => NavigationSteps.Peek();

    public async Task NextStepAsync(MenuDetailDto stepDto)
    {
        NavigationSteps.Push(stepDto);
        await SaveAsync();
    }

    public async Task<MenuDetailDto> BackAsync()
    {
        if (NavigationSteps.Count <= 1)
            return NavigationSteps.Peek();

        NavigationSteps.Pop();
        await SaveAsync();
        return NavigationSteps.Peek();
    }

    public async Task ResetAsync()
    {
        NavigationSteps.Clear();
        await SaveAsync();
    }

    private async Task SaveAsync()
    {
        var dto = new MenuNavigationCacheDto
        {
            ChatId = ChatId,
            MenuMessageId = MenuMessageId,
            NavigationSteps = NavigationSteps.ToArray()
        };

        await _redisCacheService.SetAsync(RedisKey, dto, TimeSpan.FromDays(5));
    }
}

public class MenuDetailDto
{
    public string Step { get; set; }
    public string ShowText { get; set; }
    public IEnumerable<IEnumerable<(string ButtonText, string CallbackData)>> InlineKeyboard { get; set; }
}

public class MenuNavigationCacheDto
{
    public string ChatId { get; set; }
    public int MenuMessageId { get; set; }
    public MenuDetailDto[] NavigationSteps { get; set; } = Array.Empty<MenuDetailDto>();
}
