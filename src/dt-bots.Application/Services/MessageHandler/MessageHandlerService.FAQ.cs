namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{
    private async Task SendFaqsAsync(IPlatformBotClient botClient,
        string chatId,
        Company company,
        SupportApiClient.ToolType toolType,
        CancellationToken cancellationToken,
        int? pageNumber = null)
    {
        var lang = await GetLanguage(chatId);
        var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
        var faqsResponse = await supportApi.GetFaqsAsync(cancellationToken);

        var faqs = faqsResponse.Data.Faqs;

        var menuMessageId = await _redisService.GetAsync<int>($"customermenuinfo:{chatId}");
        var menuDetailDto = new MenuDetailDto
        {
            Step = "faq",
        };

        if (faqs == null || !faqs.Any())
        {
            menuDetailDto.ShowText = ResourceExtension.MessageText("NoAnyFaq", lang);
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
            if (faqs.Count > 10)
            {
                buttons = faqs
                    .Skip(0)
                    .Take(10)
                    .Select(faq => new[]
                    {
                        (faq.Title, $"faq:{faq.Id}")
                    }).ToList();

                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("NextPage", lang), "faq:page:2")
                });
            }
            else
            {
                buttons = faqs
                    .Select(faq => new[]
                    {
                        (faq.Title, $"faq:{faq.Id}")
                    }).ToList();
            }
        }
        else
        {
            var pageSize = 10;
            var skip = (pageNumber.Value - 1) * pageSize;

            var pagedFaqs = faqs
                .Skip(skip)
                .Take(pageSize)
                .ToList();

            buttons = pagedFaqs
                .Select(faq => new[]
                {
                    (faq.Title, $"faq:{faq.Id}")
                })
                .ToList();

            var hasNextPage = faqs.Count() > skip + pageSize;

            if (hasNextPage)
            {
                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("NextPage", lang), $"faq:page:{pageNumber + 1}")
                });
            }

            if (pageNumber > 1)
            {
                buttons.Add(new[]
                {
                    (ResourceExtension.MessageText("PrevPage", lang), $"faq:page:{pageNumber - 1}")
                });
            }
        }


        buttons.Add(new[]
        {
            (ResourceExtension.MessageText("back", lang), "back")
        });

        menuDetailDto.ShowText = ResourceExtension.MessageText("ChooseFaq", lang);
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