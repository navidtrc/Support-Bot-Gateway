namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{
    private async Task SendKnowledgeBaseCategoriesAsync(IPlatformBotClient botClient,
        string chatId,
        Company company,
        SupportApiClient.ToolType toolType,
        CancellationToken cancellationToken,
        int? pageNumber = null)
    {
        var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
        var categories = await supportApi.GetKnowledgeBaseCategoriesAsync(cancellationToken);
        var lang = await GetLanguage(chatId);
        var menuMessageId = await _redisService.GetAsync<int>($"customermenuinfo:{chatId}");
        var menuDetailDto = new MenuDetailDto
        {
            Step = "knowledge_base",
        };

        if (categories?.Data?.KnowledgeBases == null || !categories.Data.KnowledgeBases.Any())
        {
            menuDetailDto.ShowText = ResourceExtension.MessageText("NoAnyKnowledgeBaseCategory", lang);
            menuDetailDto.InlineKeyboard = GetBackButton(lang);

            await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);
            var menu1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
            await menu1.NextStepAsync(menuDetailDto);
            return;
        }

        List<(string Title, string)[]> buttons = new List<(string Title, string)[]>();

        if (pageNumber is null)
        {
            if (categories.Data.KnowledgeBases.Count > 10)
            {
                buttons = categories.Data.KnowledgeBases
                    .Take(10)
                    .OrderBy(kb => kb.Order)
                    .Select(kb => new[]
                    {
                        (kb.Title, $"kb:{kb.Id}")
                    }).ToList();

                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("NextPage", lang), "kb:page:2")
                });
            }
            else
            {
                buttons = categories.Data.KnowledgeBases
                    .OrderBy(kb => kb.Order)
                    .Select(kb => new[]
                    {
                        (kb.Title, $"kb:{kb.Id}")
                    }).ToList();
            }
        }
        else
        {
            var pageSize = 10;
            var skip = (pageNumber.Value - 1) * pageSize;

            var allKnowledgeBases = categories.Data.KnowledgeBases
                .OrderBy(kb => kb.Order)
                .ToList();

            var pagedKnowledgeBases = allKnowledgeBases
                .Skip(skip)
                .Take(pageSize)
                .ToList();

            buttons = pagedKnowledgeBases
                .Select(kb => new[]
                {
                    (kb.Title, $"kb:{kb.Id}")
                })
                .ToList();

            var hasNextPage = allKnowledgeBases.Count > skip + pageSize;
            if (hasNextPage)
            {
                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("NextPage", lang), $"kb:page:{pageNumber + 1}")
                });
            }

            if (pageNumber > 1)
            {
                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("PrevPage", lang), $"kb:page:{pageNumber - 1}")
                });
            }
        }


        buttons.Add(new[]
        {
            (ResourceExtension.MessageText("back", lang), "back")
        });


        menuDetailDto.ShowText = ResourceExtension.MessageText("ChooseArticleCategory", lang);
        menuDetailDto.InlineKeyboard = buttons;

        await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
            menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);

        if (pageNumber is null)
        {
            var menu2 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
            await menu2.NextStepAsync(menuDetailDto);
        }
    }
}