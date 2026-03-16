using dt_bots.Application.Exceptions;

namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{
    public async Task ReceiveMessageAsync(ReceivedMessageDto request,
        IPlatformBotClient botClient,
        object update,
        CancellationToken cancellationToken)
    {
        var callbackData = update switch
        {
            Update telegramUpdate => telegramUpdate.CallbackQuery?.Data,
            BaleUpdate baleUpdate => baleUpdate.CallbackQuery?.Data,
            _ => null
        };

        await HandleMessageAsync(request, botClient, callbackData, cancellationToken);
    }


    private IPlatformBotClient BuildPlatformBotClientAsync(CustomerRoomKeyDto customerInfo)
    {
        return customerInfo.ToolType switch
        {
            SupportApiClient.ToolType.Telegram =>
                _appSettings.Proxy.Enabled
                    ? new TelegramPlatformBotClient(new TelegramBotClient(customerInfo.BotToken,
                        _httpClientFactory.CreateClient("TelegramBotClient")))
                    : new TelegramPlatformBotClient(new TelegramBotClient(customerInfo.BotToken)),
            SupportApiClient.ToolType.Bale =>
                new BalePlatformBotClient(new BaleBotClient(customerInfo.BotToken)),
            _ => throw new NotSupportedException($"ToolType {customerInfo.ToolType} not supported")
        };
    }

    private async Task HandleMessageAsync(ReceivedMessageDto request,
        IPlatformBotClient platformBot,
        string? callbackData,
        CancellationToken cancellationToken)
    {
        int loadingMessageId = 0;
        try
        {
            var (company, customer, settings) = await CollectDataWithRetryAsync(request, cancellationToken);
            var input = request.Text!.ToLowerInvariant();
            var chatId = customer.ChatId.ToString();

            if (input.Equals("/start"))
                await ClearCustomerDeepLink(customer, request.ToolType, request.ChatId, cancellationToken);

            if (settings == null || settings.Data is null)
            {
                var message = ResourceExtension.MessageText("CompanySettingsNotFound");
                await platformBot.SendTextMessageAsync(
                    chatId,
                    message,
                    cancellationToken: cancellationToken);
                return;
            }

            switch (input)
            {
                case var _ when input.StartsWith("/start"):
                    try
                    {
                        await ClearCustomerRoomKeys(company, customer, request.ToolType);
                        await RefreshCompanySettingsAsync(company, customer, request.ToolType, cancellationToken);
                    }
                    catch (Exception e)
                    {
                    }

                    var menuDetailDto = new MenuDetailDto
                    {
                        Step = "/start",
                        ShowText = $"{settings.Data.Title}\n{settings.Data.Description}",
                        InlineKeyboard = GetMainMenu(settings.Data)
                    };
                    var messageId = await platformBot.SendTextMessageAsync(chatId,
                        menuDetailDto.ShowText,
                        GetMainMenu(settings.Data),
                        cancellationToken: cancellationToken);

                    await _redisService.SetAsync($"customermenuinfo:{chatId}", messageId, TimeSpan.FromHours(3));
                    var menu = await _menuNavigationFactory.CreateAsync(chatId, messageId);
                    await menu.NextStepAsync(menuDetailDto);


                    break;
                case "faq":
                    if (settings.Data.ShowFAQ)
                    {
                        await SendFaqsAsync(platformBot, chatId, company,
                            request.ToolType,
                            cancellationToken);
                    }

                    break;
                case "knowledge_base":
                    if (settings.Data.ShowKnowledgeBase)
                    {
                        await SendKnowledgeBaseCategoriesAsync(platformBot, chatId,
                            company,
                            request.ToolType, cancellationToken);
                    }

                    break;
                case "support_agent":
                    if (settings.Data.ShowChat)
                    {
                        if (settings.Data.IsInWorkingTime)
                        {
                            // Step 1: waiting for support connect message
                            loadingMessageId = await platformBot.SendTextMessageAsync(
                                chatId,
                                ResourceExtension.MessageText("ConnectingToHubWaitingMessage", settings.Data.Language),
                                cancellationToken: cancellationToken);

                            // Step 2: Get Customer room key
                            var roomKey = await GetRoomKeyByCustomerAsync(company, customer, request.ToolType,
                                loadingMessageId,
                                true,
                                cancellationToken);

                            // Step 3: Connect to SignalR
                            await _supportAgentService.ForwardMessageToSupportAgentAsync(new SendSupportMessageRequest
                            {
                                CustomerId = customer.CustomerId,
                                ApiKey = company.ApiKey,
                                ChatId = request.ChatId,
                                Message = string.Empty,
                                MessageId = request.MessageId ?? 0,
                                RoomKey = roomKey.Value,
                                ToolType = request.ToolType
                            }, cancellationToken);
                        }
                        else
                        {
                            string workingHoursMessage;
                            if (!string.IsNullOrEmpty(settings.Data.TodayWorkingTimeFrom) &&
                                !string.IsNullOrEmpty(settings.Data.TodayWorkingTimeTo))
                            {
                                var from = TimeSpan.ParseExact(settings.Data.TodayWorkingTimeFrom, "hh\\:mm\\:ss", null)
                                    .ToString(@"hh\:mm");
                                var to = TimeSpan.ParseExact(settings.Data.TodayWorkingTimeTo, "hh\\:mm\\:ss", null)
                                    .ToString(@"hh\:mm");

                                workingHoursMessage = string.Format(
                                    ResourceExtension.MessageText("NotSupportedTime", settings.Data.Language),
                                    from, to);
                            }
                            else
                            {
                                workingHoursMessage =
                                    ResourceExtension.MessageText("NotSupportedTime2", settings.Data.Language);
                            }

                            await platformBot.SendTextMessageAsync(
                                chatId,
                                workingHoursMessage,
                                cancellationToken: cancellationToken);
                        }
                    }

                    break;
                case "back":
                    var menuMessageId1 = await _redisService.GetAsync<int>($"customermenuinfo:{chatId}");
                    var nav1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId1);
                    var backDto = await nav1.BackAsync();
                    await platformBot.EditMessageAsync(chatId, menuMessageId1, backDto.ShowText,
                        backDto.InlineKeyboard, cancellationToken: cancellationToken);

                    break;
                default:
                    if (!string.IsNullOrEmpty(callbackData))
                    {
                        await HandleCallbackQueryAsync(callbackData, platformBot, chatId, company, request.ToolType,
                            request.MessageId, cancellationToken);
                    }
                    else
                    {
                        var roomKey = await GetRoomKeyByCustomerAsync(company, customer, request.ToolType, null,
                            false,
                            cancellationToken);
                        if (roomKey.HasValue && roomKey.Value != Guid.Empty)
                        {
                            var redisKey = $"chattype:{roomKey}";
                            long? formVariableId = null;

                            var type = await _redisService.GetAsync<ChatRoomHandlerType>(redisKey);
                            if (type is ChatRoomHandlerType.SmartFlow)
                            {
                                var messageHandler = await _formMessageFlowFactory.CreateAsync(roomKey.ToString());
                                formVariableId = messageHandler.CurrentStep.VariableId;
                                var currentStep = messageHandler.CurrentStep;
                                messageHandler.UpdateAnswerId(request.MessageId);
                            }

                            if (request.MessageType is MessageType.Text)
                            {
                                await _supportAgentService.ForwardMessageToSupportAgentAsync(
                                    new SendSupportMessageRequest
                                    {
                                        FormVariableId = formVariableId,
                                        CustomerId = customer.CustomerId,
                                        ApiKey = company.ApiKey,
                                        ChatId = request.ChatId,
                                        Message = request.Text,
                                        MessageId = request.MessageId ?? 0,
                                        RoomKey = roomKey.Value,
                                        ChatDataType = type == ChatRoomHandlerType.SmartFlow
                                            ? ChatDataType.SendFromMessage
                                            : ChatDataType.SendText,
                                        ToolType = request.ToolType
                                    }, cancellationToken);
                            }
                            else if (request.MessageType is MessageType.Document or MessageType.Photo
                                     or MessageType.Voice)
                            {
                                if (request.MessageType is MessageType.Document && !settings.Data.AllowSendingFile)
                                {
                                    await platformBot.SendTextMessageAsync(chatId,
                                        ResourceExtension.MessageText("SendFileNotAllowed", settings.Data.Language),
                                        cancellationToken: cancellationToken);
                                    return;
                                }

                                if (request.MessageType is MessageType.Photo && !settings.Data.AllowSendingImage)
                                {
                                    await platformBot.SendTextMessageAsync(chatId,
                                        ResourceExtension.MessageText("SendPhotoNotAllowed", settings.Data.Language),
                                        cancellationToken: cancellationToken);
                                    return;
                                }

                                if (request.MessageType is MessageType.Voice && !settings.Data.AllowSendingVoice)
                                {
                                    await platformBot.SendTextMessageAsync(chatId,
                                        ResourceExtension.MessageText("SendVoiceNotAllowed", settings.Data.Language),
                                        cancellationToken: cancellationToken);
                                    return;
                                }

                                var token = request.ToolType == SupportApiClient.ToolType.Telegram
                                    ? company.TelegramToken.ToString()
                                    : company.BaleToken.ToString();
                                var file = await platformBot.GetFileAsync(request.FileId, token, cancellationToken);
                                var supportApi = _supportApiClientFactory.Create(company.ApiKey, request.ToolType);
                                var response = await supportApi.UploadAttachmentAsync(customer.CustomerId,
                                    request.FileName,
                                    file, cancellationToken: cancellationToken);

                                if (!response.IsSuccessful)
                                {
                                    _logger.LogInformation($"File upload failed: chat id : {chatId}");
                                    _logger.LogError("Upload failed response:", response.Data);
                                    await platformBot.SendTextMessageAsync(chatId,
                                        ResourceExtension.MessageText("FileUploadFailed", settings.Data.Language),
                                        cancellationToken: cancellationToken);
                                    return;
                                }

                                _logger.LogInformation($"File uploaded: file id : {response.Data.Id}");

                                await _supportAgentService.ForwardMessageToSupportAgentAsync(
                                    new SendSupportMessageRequest
                                    {
                                        CustomerId = customer.CustomerId,
                                        ApiKey = company.ApiKey,
                                        ChatId = request.ChatId,
                                        Message = type == ChatRoomHandlerType.SmartFlow
                                            ? response.Data.Url
                                            : response.Data.Id.ToString(),
                                        MessageId = request.MessageId ?? 0,
                                        RoomKey = roomKey.Value,
                                        ChatDataType = type == ChatRoomHandlerType.SmartFlow
                                            ? ChatDataType.SendFromMessage
                                            : ChatDataType.SendFile,
                                        ToolType = request.ToolType,
                                        FormVariableId = formVariableId
                                    }, cancellationToken);
                            }
                        }
                    }

                    break;
            }
        }
        catch (UserBlockedException)
        {
            await platformBot.DeleteMessageAsync(request.ChatId!,loadingMessageId, cancellationToken);
            
            var errorMessage = "UserBlocked".MessageText();

            await platformBot.SendTextMessageAsync(
                request.ChatId!,
                errorMessage,
                cancellationToken: cancellationToken);
        }
        catch (Exception exception)
        {
            var traceId = Guid.NewGuid();

            _logger.LogCritical(exception,
                "Unhandled Exception. TraceId: {TraceId}, Message: {Message}",
                traceId,
                exception.Message);

            var errorMessage = string.Format("CompanySettingsNotFound".MessageText(), traceId.ToString());

            await platformBot.SendTextMessageAsync(
                request.ChatId!,
                errorMessage,
                cancellationToken: cancellationToken);

            throw;
        }
    }

    private async Task HandleCallbackQueryAsync(string callbackData,
        IPlatformBotClient botClient,
        string chatId,
        Company company,
        SupportApiClient.ToolType toolType,
        int? messageId,
        CancellationToken cancellationToken)
    {
        var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
        var lang = await GetLanguage(chatId);

        var menuMessageId = await _redisService.GetAsync<int>($"customermenuinfo:{chatId}");
        var menuDetailDto = new MenuDetailDto
        {
            Step = callbackData,
        };

        if (callbackData.StartsWith("kb:page"))
        {
            var pageNumber = int.Parse(callbackData.Replace("kb:page:", ""));

            await SendKnowledgeBaseCategoriesAsync(botClient, chatId,
                company,
                toolType, cancellationToken, pageNumber);
        }
        else if (callbackData.StartsWith("kb:"))
        {
            var categoryId = int.Parse(callbackData.Replace("kb:", ""));
            var articles = await supportApi.GetKnowledgeBaseArticlesByCategoryAsync(categoryId, cancellationToken);


            if (articles?.Data?.Details == null || !articles.Data.Details.Any())
            {
                menuDetailDto.ShowText = ResourceExtension.MessageText("NoAnyKnowledgeBase", lang);
                menuDetailDto.InlineKeyboard = GetBackButton(lang);

                await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                    menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);
                var menu1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
                await menu1.NextStepAsync(menuDetailDto);
                return;
            }

            // TODO HERE

            // List<InlineKeyboardMarkup> keyboardButtons = new List<InlineKeyboardMarkup>();
            // foreach (var article in articles.Data.Details)
            // {
            //     
            //     var inlineKeyboard = new InlineKeyboardMarkup(new[]
            //     {
            //         InlineKeyboardButton.WithUrl(article.Title, article.Url)
            //     });
            //     keyboardButtons.Add(inlineKeyboard);
            // }

            var buttons = articles.Data.Details
                .OrderBy(a => a.Order)
                .Select(a => new[]
                {
                    (a.Title, $"{a.Url}")
                }).ToList();
            buttons.Add(new[]
            {
                (ResourceExtension.MessageText("back", lang), "back")
            });


            menuDetailDto.ShowText = ResourceExtension.MessageText("ChooseArticle", lang);
            menuDetailDto.InlineKeyboard = buttons;

            await botClient.EditTextMessageWithUrlAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);

            var menu2 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
            await menu2.NextStepAsync(menuDetailDto);
        }
        else if (callbackData.StartsWith("kb_article:"))
        {
            var parts = callbackData.Replace("kb_article:", "").Split(':');
            var articleId = long.Parse(parts[0]);
            var categoryId = int.Parse(parts[1]);
            var articles = await supportApi.GetKnowledgeBaseArticlesByCategoryAsync(categoryId, cancellationToken);
            var article = articles.Data.Details.FirstOrDefault(a => a.Id == articleId);


            if (article == null)
            {
                menuDetailDto.ShowText = ResourceExtension.MessageText("NoAnyArticle", lang);
                menuDetailDto.InlineKeyboard = GetBackButton(lang);

                await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                    menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);
                var menu1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
                await menu1.NextStepAsync(menuDetailDto);

                return;
            }

            if (string.IsNullOrEmpty(article.Url))
            {
                menuDetailDto.ShowText = ResourceExtension.MessageText("ArticleLinkNotFound", lang);
                menuDetailDto.InlineKeyboard = GetBackButton(lang);

                await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                    menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);
                var menu1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
                await menu1.NextStepAsync(menuDetailDto);

                return;
            }

            try
            {
                /// TODO 
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while processing article view menu");
            }

            (string Text, string CallbackData) CreateButton(string textKey, string callbackData, LanguageEnum lang)
            {
                return (ResourceExtension.MessageText(textKey, lang), callbackData);
            }
        }
        else if (callbackData.StartsWith("faq:page"))
        {
            var pageNumber = int.Parse(callbackData.Replace("faq:page:", ""));

            await SendFaqsAsync(botClient, chatId,
                company,
                toolType, cancellationToken, pageNumber);
        }
        else if (callbackData.StartsWith("faq:"))
        {
            var redisKey = $"faq:{company.CompanyId}";

            var faqs = await _redisService.GetOrCreateAsync(redisKey, async () =>
            {
                var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
                var faqs = await supportApi.GetFaqsAsync(cancellationToken);
                return faqs.Data.Faqs;
            });


            var faqId = long.Parse(callbackData.Replace("faq:", ""));
            var faq = faqs.FirstOrDefault(f => f.Id == faqId);

            if (faq == null)
            {
                menuDetailDto.ShowText = ResourceExtension.MessageText("FaqNotFound", lang);
                menuDetailDto.InlineKeyboard = GetBackButton(lang);

                await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                    menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);
                var menu1 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
                await menu1.NextStepAsync(menuDetailDto);

                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"*{faq.Title}*");
            sb.AppendLine();
            sb.AppendLine(faq.Description);

            menuDetailDto.ShowText = sb.ToString();
            menuDetailDto.InlineKeyboard = GetBackButton(lang);

            await botClient.EditMessageAsync(chatId, menuMessageId, menuDetailDto.ShowText,
                menuDetailDto.InlineKeyboard, cancellationToken: cancellationToken);

            var menu2 = await _menuNavigationFactory.CreateAsync(chatId, menuMessageId);
            await menu2.NextStepAsync(menuDetailDto);
        }
        else if (callbackData.StartsWith("form_message:"))
        {
            var customer = await GetCustomerAsync(chatId, toolType, null, cancellationToken);

            var input = callbackData.Split(':')[2];

            var roomKey = await GetRoomKeyByCustomerAsync(company, customer, toolType, null,
                false,
                cancellationToken);

            if (roomKey.HasValue && roomKey.Value != Guid.Empty)
            {
                var redisKey = $"chattype:{roomKey}";
                long? formVariableId = null;

                var type = await _redisService.GetAsync<ChatRoomHandlerType>(redisKey);
                if (type is ChatRoomHandlerType.SmartFlow)
                {
                    var messageHandler = await _formMessageFlowFactory.CreateAsync(roomKey.ToString());
                    formVariableId = messageHandler.CurrentStep.VariableId;
                    await messageHandler.UpdateAnswerId(messageId!.Value);
                }

                await _supportAgentService.ForwardMessageToSupportAgentAsync(
                    new SendSupportMessageRequest
                    {
                        FormVariableId = formVariableId,
                        CustomerId = customer.CustomerId,
                        ApiKey = company.ApiKey,
                        ChatId = chatId,
                        Message = input,
                        MessageId = 0,
                        RoomKey = roomKey.Value,
                        ChatDataType = type == ChatRoomHandlerType.SmartFlow
                            ? ChatDataType.SendFromMessage
                            : ChatDataType.SendText,
                        ToolType = toolType
                    }, cancellationToken);
            }
        }
        else if (callbackData.StartsWith("form_message_checkbox:"))
        {
            var customer = await GetCustomerAsync(chatId, toolType, null, cancellationToken);

            var input = callbackData.Split(':')[2];

            var roomKey = await GetRoomKeyByCustomerAsync(company, customer, toolType, null,
                false,
                cancellationToken);

            if (roomKey.HasValue && roomKey.Value != Guid.Empty)
            {
                var redisKey = $"chattype:{roomKey}";
                long? formVariableId = null;

                var type = await _redisService.GetAsync<ChatRoomHandlerType>(redisKey);
                if (type is ChatRoomHandlerType.SmartFlow)
                {
                    var messageHandler = await _formMessageFlowFactory.CreateAsync(roomKey.ToString());
                    formVariableId = messageHandler.CurrentStep.VariableId;
                    if (input.Equals("send"))
                    {
                        messageHandler.CurrentStep.Value = messageHandler.CurrentStep.Value
                            .TrimEnd();

                        int index = messageHandler.CurrentStep.Value.LastIndexOf("_|_", StringComparison.Ordinal);
                        if (index >= 0)
                        {
                            // remove only the last marker
                            messageHandler.CurrentStep.Value = messageHandler.CurrentStep.Value.Substring(0, index);
                        }

                        messageHandler.CurrentStep.Value = messageHandler.CurrentStep.Value
                            .TrimEnd();


                        await messageHandler.UpdateAnswerId(messageId!.Value);

                        await _supportAgentService.ForwardMessageToSupportAgentAsync(
                            new SendSupportMessageRequest
                            {
                                FormVariableId = formVariableId,
                                CustomerId = customer.CustomerId,
                                ApiKey = company.ApiKey,
                                ChatId = chatId,
                                Message = messageHandler.CurrentStep.Value,
                                MessageId = 0,
                                RoomKey = roomKey.Value,
                                ChatDataType = ChatDataType.SendFromMessage,
                                ToolType = toolType
                            }, cancellationToken);
                    }
                    else
                    {
                        //Add
                        if (!messageHandler.CurrentStep.Value.Contains(input))
                        {
                            if (string.IsNullOrEmpty(messageHandler.CurrentStep.Value))
                                messageHandler.CurrentStep.Value = input + "_|_";
                            else
                                messageHandler.CurrentStep.Value = messageHandler.CurrentStep.Value + input + "_|_";


                            await botClient.DeleteMessageAsync(chatId,
                                messageHandler.CurrentStep.QuestionMessageId, cancellationToken: cancellationToken);

                            List<IEnumerable<(string Text, string CallbackData)>> inlineKeyboard = new();
                            inlineKeyboard = messageHandler.CurrentStep.Suggestions
                                .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                                {
                                    (messageHandler.CurrentStep.Value.Contains(suggestion) ? $"✅ {suggestion} " : suggestion,
                                        $"form_message_checkbox:{formVariableId}:{suggestion}")
                                }).ToList();
                            inlineKeyboard.Add(new List<(string, string)>
                            {
                                ("ارسال 📥", $"form_message_checkbox:{formVariableId}:send")
                            });

                            StringBuilder titleBuilder = new();
                            titleBuilder.AppendLine(messageHandler.CurrentStep.Title);
                            titleBuilder.AppendLine();
                            titleBuilder.AppendLine($"{ResourceExtension.MessageText("ArrayHint", lang)}");
                            
                            var questionMessageId = await botClient.SendTextMessageAsync(chatId,
                                titleBuilder.ToString(),
                                inlineKeyboard ?? null,
                                cancellationToken: cancellationToken);
                            messageHandler.CurrentStep.QuestionMessageId = questionMessageId;

                            await messageHandler.UpdateAnswerId(messageId!.Value);
                        }

                        // remove
                        else
                        {
                            if (string.IsNullOrWhiteSpace(messageHandler.CurrentStep.Value) ||
                                string.IsNullOrWhiteSpace(input))
                            {
                            }
                            else
                            {
                                var token = input.Trim() + "_|_";
                                messageHandler.CurrentStep.Value = messageHandler.CurrentStep.Value.Replace(token, "");
                            }

                            await botClient.DeleteMessageAsync(chatId,
                                messageHandler.CurrentStep.QuestionMessageId, cancellationToken: cancellationToken);

                            List<IEnumerable<(string Text, string CallbackData)>> inlineKeyboard = new();
                            inlineKeyboard = messageHandler.CurrentStep.Suggestions
                                .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                                {
                                    (messageHandler.CurrentStep.Value.Contains(suggestion) ? $"✅ {suggestion} " : suggestion,
                                        $"form_message_checkbox:{formVariableId}:{suggestion}")
                                }).ToList();
                            inlineKeyboard.Add(new List<(string, string)>
                            {
                                ("ارسال 📥", $"form_message_checkbox:{formVariableId}:send")
                            });

                            StringBuilder titleBuilder = new();
                            titleBuilder.AppendLine(messageHandler.CurrentStep.Title);
                            titleBuilder.AppendLine();
                            titleBuilder.AppendLine($"{ResourceExtension.MessageText("ArrayHint", lang)}");

                            
                            var questionMessageId = await botClient.SendTextMessageAsync(chatId,
                                titleBuilder.ToString(),
                                inlineKeyboard ?? null,
                                cancellationToken: cancellationToken);
                            messageHandler.CurrentStep.QuestionMessageId = questionMessageId;

                            await messageHandler.UpdateAnswerId(messageId!.Value);
                        }
                    }
                }
            }
        }

        else if (callbackData.StartsWith("rating:"))
        {
            var customer = await GetCustomerAsync(chatId, toolType, null, cancellationToken);

            var input = callbackData.Split(':')[2];

            var roomKey = await GetRoomKeyByCustomerAsync(company, customer, toolType, null,
                false,
                cancellationToken);

            if (roomKey.HasValue && roomKey.Value != Guid.Empty)
            {
                await _supportAgentService.ForwardMessageToSupportAgentAsync(
                    new SendSupportMessageRequest
                    {
                        CustomerId = customer.CustomerId,
                        ApiKey = company.ApiKey,
                        ChatId = chatId,
                        Message = input,
                        MessageId = messageId ?? 0,
                        RoomKey = roomKey.Value,
                        ChatDataType = ChatDataType.SendChatRating,
                        ToolType = toolType
                    }, cancellationToken);
            }
        }
    }
}