namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{
    public async Task HandleSupportAgentMessageAsync<TData>(HubIncomingMessage<TData> incomingMessage, string roomKey)
    {
        var customerInfo = await GetCustomerInfoByRoomKey(roomKey, CancellationToken.None);

        if (incomingMessage.Payload is HubDataDisplayTextDto textDto)
        {
            if (!textDto.FromCustomer)
            {
                await SendMessageToCustomerAsync(roomKey, $"{textDto.Text}");
            }
        }

        else if (incomingMessage.Payload is HubDataProcessingSmartFlowStepDebugEventDto flowStepDebug)
        {
            var options = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(flowStepDebug, options);
            var payload = Encoding.UTF8.GetString(payloadBytes);

            var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(payload)!;

            var formatted = "INFO:" + Environment.NewLine +
                            string.Join(Environment.NewLine,
                                dict.Select(kvp =>
                                {
                                    var v = kvp.Value.ValueKind == JsonValueKind.String
                                        ? kvp.Value.GetString()
                                        : kvp.Value.GetRawText();
                                    return $"{kvp.Key}: {v}";
                                }));
            _logger.LogDebug(formatted);

            if (_appSettings.DebugMode)
                await SendMessageToCustomerAsync(roomKey, formatted);
        }
        else if (incomingMessage.Payload is HubDataErrorOnProcessingSmartFlowStepDebugEventDto error)
        {
            var options = new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(error, options);
            var payload = Encoding.UTF8.GetString(payloadBytes);

            var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(payload);

            var formatted = "ERROR:"
                            + Environment.NewLine
                            + string.Join(Environment.NewLine,
                                dict.Select(kvp => $"{kvp.Key}: {kvp.Value?.ToString().Split(' ').First()}"));

            _logger.LogError(payload);
            if (_appSettings.DebugMode)
                await SendMessageToCustomerAsync(roomKey, formatted);
        }
        else if (incomingMessage.Payload is HubDataChatHandlerInfoUpdateEventDto chatInfo)
        {
            var redisKey = $"chattype:{roomKey}";

            _redisService.SetAsync(redisKey, chatInfo.Type, TimeSpan.FromHours(3));
            if (chatInfo.Type is ChatRoomHandlerType.Operator or ChatRoomHandlerType.SmartOperator
                or ChatRoomHandlerType.SmartFlow)
            {
                if (string.IsNullOrEmpty(chatInfo.Title) && chatInfo.Type != ChatRoomHandlerType.SmartFlow)
                    return;

                string infoMessage = string.Empty;
                var lang = await GetLanguage(customerInfo.ChatId);

                infoMessage = !string.IsNullOrEmpty(chatInfo.Title)
                    ? string.Format(ResourceExtension.MessageText("AgentConnected", lang), chatInfo.Title)
                    : String.Empty;

                await AgentAcceptConfirmedMessageAsync(roomKey, infoMessage ?? string.Empty);
                _logger.LogDebug($"chatInfo : {infoMessage}");
            }
        }
        else if (incomingMessage.Payload is HubDataChatRatingEventDto chatRatingEvent)
        {
            if (chatRatingEvent.Score is null)
            {
                string infoMessage;
                var lang = await GetLanguage(customerInfo.ChatId);
                infoMessage = string.Format(ResourceExtension.MessageText("AskForRating", lang));

                var ratingMessage = infoMessage;

                var platformBotClient = BuildPlatformBotClientAsync(customerInfo);

                List<IEnumerable<(string Text, string CallbackData)>> inlineKeyboard;

                inlineKeyboard = new List<IEnumerable<(string, string)>>
                {
                    new[]
                    {
                        (ResourceExtension.MessageText("VeryPoor", lang), $"rating:{roomKey}:1")
                    },
                    new[]
                    {
                        (ResourceExtension.MessageText("Poor", lang), $"rating:{roomKey}:2")
                    },
                    new[]
                    {
                        (ResourceExtension.MessageText("Average", lang), $"rating:{roomKey}:3")
                    },
                    new[]
                    {
                        (ResourceExtension.MessageText("Good", lang), $"rating:{roomKey}:4")
                    },
                    new[]
                    {
                        (ResourceExtension.MessageText("Excellent", lang), $"rating:{roomKey}:5")
                    },
                };

                var questionMessageId = await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    ratingMessage,
                    inlineKeyboard,
                    cancellationToken: default);

                var _formMessageHandler = await _formMessageFlowFactory.CreateAsync(roomKey);

                await _formMessageHandler.AddAsync(new HubDataDisplayFormMessageDto(
                    -10,
                    "ChatRating",
                    "",
                    SmartFlowVariableType.String,
                    null,
                    false,
                    null,
                    false
                ), questionMessageId);
            }
            else if (chatRatingEvent.Score is not null)
            {
                var _formMessageHandler = await _formMessageFlowFactory.CreateAsync(roomKey);
                var platformBotClient = BuildPlatformBotClientAsync(customerInfo);
                var lang = await GetLanguage(customerInfo.ChatId);

                var questionMessageId = _formMessageHandler.CurrentStep.QuestionMessageId;
                await _formMessageHandler.ResetAsync();

                await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                    questionMessageId, cancellationToken: default);

                StringBuilder builder = new();
                builder.AppendLine($"{string.Format(ResourceExtension.MessageText("AskForRating", lang))}");
                builder.AppendLine();

                string answerText = chatRatingEvent.Score == 5 ? ResourceExtension.MessageText("Excellent", lang)
                    : chatRatingEvent.Score == 4 ? ResourceExtension.MessageText("Good", lang)
                    : chatRatingEvent.Score == 3 ? ResourceExtension.MessageText("Average", lang)
                    : chatRatingEvent.Score == 2 ? ResourceExtension.MessageText("Poor", lang)
                    : chatRatingEvent.Score == 1 ? ResourceExtension.MessageText("VeryPoor", lang)
                    : "UNKNOWN";

                builder.AppendLine($"✅ {answerText}");

                await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    builder.ToString(),
                    cancellationToken: default);
            }
        }
        else if (incomingMessage.Payload is HubDataDisplayFileDto fileMessage)
        {
            string fileMessageText;
            var lang = await GetLanguage(customerInfo.ChatId);
            fileMessageText = string.Format(ResourceExtension.MessageText("ReceivedFile", lang),
                fileMessage.FileName, fileMessage.FileAddress, fileMessage.Size, fileMessage.ContentType);

            _logger.LogDebug($"HubDataDisplayFileDto : {fileMessageText}");

            await SendMessageToCustomerAsync(roomKey, fileMessageText);
        }
        else if (incomingMessage.Payload is HubDataDisplayFormMessageDto formMessage)
        {
            await HandleFormMessageAsync(formMessage, roomKey);
        }
        else
        {
            _logger.LogWarning("Unsupported Payload type in HandleSupportAgentMessageAsync.");
        }
    }

    private async Task HandleFormMessageAsync(HubDataDisplayFormMessageDto formMessage, string roomKey)
    {
        var _formMessageHandler = await _formMessageFlowFactory.CreateAsync(roomKey);
        var customerInfo = await GetCustomerInfoByRoomKey(roomKey, CancellationToken.None);
        var platformBotClient = BuildPlatformBotClientAsync(customerInfo);
        var lang = await GetLanguage(customerInfo.ChatId);

        try
        {
            // Receive new Form
            if (string.IsNullOrEmpty(formMessage.Value) && !formMessage.HasError)
            {
                List<IEnumerable<(string Text, string CallbackData)>> inlineKeyboard = new();

                StringBuilder builder = new();
                builder.AppendLine($"*{formMessage.Title}*");
                builder.AppendLine();

                if (formMessage.Type == SmartFlowVariableType.Boolean)
                {
                    inlineKeyboard = new List<IEnumerable<(string, string)>>
                    {
                        new[]
                        {
                            (ResourceExtension.MessageText("yes", lang), $"form_message:{formMessage.VariableId}:true")
                        },
                        new[]
                        {
                            (ResourceExtension.MessageText("no", lang), $"form_message:{formMessage.VariableId}:false")
                        }
                    };
                }
                if (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions.Count == 0)
                {
                    builder.AppendLine($"_{ResourceExtension.MessageText("ArrayGuide", lang)}_");
                }
                
                if (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions.Count > 0)
                {
                    builder.AppendLine(string.Format("ArrayHint".MessageText(lang)));
                }
                if (formMessage.Type == SmartFlowVariableType.File)
                {
                    builder.AppendLine($"_{ResourceExtension.MessageText("FileGuide", lang)}_");
                }
                if (formMessage.Type == SmartFlowVariableType.String && formMessage.Suggestions != null &&
                         formMessage.Suggestions.Any())
                {
                    inlineKeyboard = formMessage.Suggestions
                        .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                        {
                            (suggestion, $"form_message:{formMessage.VariableId}:{suggestion}")
                        })
                        .ToList();
                }
                if (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions != null &&
                         formMessage.Suggestions.Any())
                {
                    inlineKeyboard = formMessage.Suggestions
                        .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                        {
                            (suggestion, $"form_message_checkbox:{formMessage.VariableId}:{suggestion}")
                        }).ToList();

                    inlineKeyboard.Add(new List<(string, string)>
                    {
                        ("ارسال 📥", $"form_message_checkbox:{formMessage.VariableId}:send")
                    });
                }

                if (formMessage.Type == SmartFlowVariableType.DateTime)
                {
                    switch (lang)
                    {
                        case LanguageEnum.Persian:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "yyyy/MM/dd")}_");
                            break;
                        case LanguageEnum.English:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "MM/dd/yyyy")}_");
                            break;
                        case LanguageEnum.Arabic:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "dd/MM/yyyy")}_");
                            break;
                    }
                }
               


                var questionMessageId = await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    builder.ToString(),
                    inlineKeyboard ?? null,
                    cancellationToken: default);

                await _formMessageHandler.AddAsync(formMessage, questionMessageId);

                _logger.LogInformation("Message sent to CustomerId: {CustomerId}, Message: {Message}");
            }
            // Answer Previous form
            else if (!string.IsNullOrEmpty(formMessage.Value) && formMessage.IsDisable && !formMessage.HasError)
            {
                int answerMessageId = _formMessageHandler.CurrentStep.AnswerMessageId!.Value;
                int questionMessageId = _formMessageHandler.CurrentStep.QuestionMessageId;

                StringBuilder builder = new();
                builder.AppendLine($"*{formMessage.Title}*");
                builder.AppendLine();
                var val = formMessage.Value == "true" ? ResourceExtension.MessageText("yes", lang) :
                    formMessage.Value == "false" ? ResourceExtension.MessageText("no", lang) :
                    (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions.Count > 0) ? formMessage.Value.Replace("_|_", " , ") :
                    (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions.Count == 0) ? string.Join(" , ", formMessage.Value.Split('\n')) :
                    formMessage.Value;
                
                builder.AppendLine($"✅ {val}");

                await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                    answerMessageId, cancellationToken: default);
                if (answerMessageId != questionMessageId)
                    await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                        questionMessageId, cancellationToken: default);

                await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    builder.ToString(),
                    cancellationToken: default);

                await _formMessageHandler.FillStepAsync(formMessage, answerMessageId);
            }
            // Answer Previous form With Error
            else if (!string.IsNullOrEmpty(formMessage.Value) && formMessage.HasError)
            {
                int answerMessageId = _formMessageHandler.CurrentStep.AnswerMessageId!.Value;
                int questionMessageId = _formMessageHandler.CurrentStep.QuestionMessageId;

                StringBuilder builder = new();
                builder.AppendLine($"*⚠️ {formMessage.ErrorMessage}*");
                builder.AppendLine();
                builder.AppendLine($"*{formMessage.Title}*");
                builder.AppendLine();
                var val = formMessage.Value == "true" ? ResourceExtension.MessageText("yes", lang) :
                    formMessage.Value == "false" ? ResourceExtension.MessageText("no", lang) :
                    formMessage.Value;
                builder.AppendLine($"⛔️ {val}");

                await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                    answerMessageId, cancellationToken: default);
                if (answerMessageId != questionMessageId)
                    await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                        questionMessageId, cancellationToken: default);

                List<IEnumerable<(string Text, string CallbackData)>> inlineKeyboard = new();


                if (formMessage.Type == SmartFlowVariableType.Boolean)
                {
                    inlineKeyboard = new List<IEnumerable<(string, string)>>
                    {
                        new[]
                        {
                            (ResourceExtension.MessageText("yes", lang), $"form_message:{formMessage.VariableId}:true")
                        },
                        new[]
                        {
                            (ResourceExtension.MessageText("no", lang), $"form_message:{formMessage.VariableId}:false")
                        }
                    };
                }
                if (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions.Count == 0)
                {
                    builder.AppendLine($"_{ResourceExtension.MessageText("ArrayGuide", lang)}_");
                }
                if (formMessage.Type == SmartFlowVariableType.File)
                {
                    builder.AppendLine($"_{ResourceExtension.MessageText("FileGuide", lang)}_");
                }
                if (formMessage.Type == SmartFlowVariableType.String && formMessage.Suggestions != null &&
                         formMessage.Suggestions.Any())
                {
                    inlineKeyboard = formMessage.Suggestions
                        .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                        {
                            (suggestion, $"form_message:{formMessage.VariableId}:{suggestion}")
                        })
                        .ToList();
                }
                if (formMessage.Type == SmartFlowVariableType.Array && formMessage.Suggestions != null &&
                         formMessage.Suggestions.Any())
                {
                    inlineKeyboard = formMessage.Suggestions
                        .Select(suggestion => (IEnumerable<(string, string)>)new List<(string, string)>
                        {
                            (suggestion, $"form_message_checkbox:{formMessage.VariableId}:{suggestion}")
                        }).ToList();

                    inlineKeyboard.Add(new List<(string, string)>
                    {
                        ("ارسال 📥", $"form_message_checkbox:{formMessage.VariableId}:send")
                    });
                }

                if (formMessage.Type == SmartFlowVariableType.DateTime)
                {
                    switch (lang)
                    {
                        case LanguageEnum.Persian:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "yyyy/MM/dd")}_");
                            break;
                        case LanguageEnum.English:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "MM/dd/yyyy")}_");
                            break;
                        case LanguageEnum.Arabic:
                            builder.AppendLine($"_{string.Format(ResourceExtension.MessageText("DateFormat", lang),
                                "dd/MM/yyyy")}_");
                            break;
                    }
                }

                var newQuestionMessageId = await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    builder.ToString(),
                    inlineKeyboard ?? null,
                    cancellationToken: default);
                _formMessageHandler.CurrentStep.QuestionMessageId = newQuestionMessageId;
                await _formMessageHandler.SaveAsync();
            }
            else
            {
                await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    formMessage.Title,
                    cancellationToken: default);
            }
        }
        catch (Exception e)
        {
            await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                e.Message,
                cancellationToken: default);
        }
    }

    private async Task SendMessageToCustomerAsync(string roomKey, string messageText)
    {
        try
        {
            var customerInfo = await GetCustomerInfoByRoomKey(roomKey, CancellationToken.None);
            var platformBotClient = BuildPlatformBotClientAsync(customerInfo);
            await platformBotClient.SendTextMessageAsync(customerInfo.ChatId, messageText);
            _logger.LogInformation("Message sent to CustomerId: {CustomerId}, Message: {Message}",
                customerInfo.CustomerId, messageText);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message to customer for RoomKey: {RoomKey}", roomKey);
        }
    }

    private async Task AgentAcceptConfirmedMessageAsync(string roomKey, string messageText)
    {
        try
        {
            var customerInfo = await GetCustomerInfoByRoomKey(roomKey, CancellationToken.None);
            var platformBotClient = BuildPlatformBotClientAsync(customerInfo);

            if (customerInfo.WaitingMessageId is not null)
            {
                if (!string.IsNullOrEmpty(messageText))
                    await platformBotClient.SendTextMessageAsync(customerInfo.ChatId, messageText);

                else
                {
                    await platformBotClient.DeleteMessageAsync(customerInfo.ChatId,
                        customerInfo.WaitingMessageId.Value);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message to customer for RoomKey: {RoomKey}", roomKey);
        }
    }

    public async Task HandleChatClosedEventAsync(string roomKey)
    {
        try
        {
            _logger.LogInformation("Handling chat closed event for RoomKey: {RoomKey}", roomKey);
            var customerInfo = await GetCustomerInfoByRoomKey(roomKey, CancellationToken.None);
            var lang = await GetLanguage(customerInfo.ChatId);
            var platformBotClient = BuildPlatformBotClientAsync(customerInfo);
            await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                ResourceExtension.MessageText("ConversationDone", lang),
                cancellationToken: default);

            if (customerInfo != null)
            {
                var menuMessageId = await _redisService.GetAsync<int>($"customermenuinfo:{customerInfo.ChatId}");
                var menuNavigation = await _menuNavigationFactory.CreateAsync(customerInfo.ChatId, menuMessageId);
                var mainMenu = menuNavigation.CurrentStep;

                var newMenuDetailDto = new MenuDetailDto
                {
                    Step = "/start",
                    ShowText = mainMenu.ShowText,
                    InlineKeyboard = mainMenu.InlineKeyboard
                };
                await _redisService.RemoveAsync($"customermenuinfo:{customerInfo.ChatId}");
                await menuNavigation.ResetAsync();

                var newMessageId = await platformBotClient.SendTextMessageAsync(customerInfo.ChatId,
                    newMenuDetailDto.ShowText,
                    newMenuDetailDto.InlineKeyboard,
                    cancellationToken: default);
                await _redisService.SetAsync($"customermenuinfo:{customerInfo.ChatId}", newMessageId,
                    TimeSpan.FromHours(3));
                var newMenu = await _menuNavigationFactory.CreateAsync(customerInfo.ChatId, newMessageId);
                await newMenu.NextStepAsync(newMenuDetailDto);

                var redisKey1 = $"customerRoomKey:telegram:{customerInfo.Id}";
                var redisKey2 = $"customerRoomKey:bale:{customerInfo.Id}";
                var redisKey3 = $"roomKey:telegram:{roomKey}";
                var redisKey4 = $"roomKey:bale:{roomKey}";
                var redisKey5 = $"chattype:{roomKey}";

                await _redisService.RemoveAsync(redisKey1);
                await _redisService.RemoveAsync(redisKey2);
                await _redisService.RemoveAsync(redisKey3);
                await _redisService.RemoveAsync(redisKey4);
                await _redisService.RemoveAsync(redisKey5);
            }

            _logger.LogInformation("RoomKey removed from Redis successfully for RoomKey: {RoomKey}", roomKey);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while handling chat closed event for RoomKey: {RoomKey}", roomKey);
        }
    }


    private async Task ClearCustomerDeepLink(Customer customer, SupportApiClient.ToolType toolType, string chatId,
        CancellationToken cancellationToken)
    {
        var redisKey = $"customerChatId:{toolType.ToString().ToLower()}:{chatId}";
        var updateCustomer = await _customerRepository.Get.SingleOrDefaultAsync(f => f.Id == customer.Id);
        updateCustomer.UpdateDeepLink(null);
        await _customerRepository.UpdateAsync(updateCustomer, cancellationToken);
        await _customerRepository.CompleteAsync(cancellationToken);

        await _redisService.RemoveAsync(redisKey);
        await _redisService.RemoveAsync($"customerId:{toolType.ToString().ToLower()}:{customer.CustomerId}");

        await _redisService.SetAsync(redisKey, updateCustomer, TimeSpan.FromHours(3));
        await _redisService.SetAsync($"customerId:{toolType.ToString().ToLower()}:{customer.CustomerId}",
            updateCustomer,
            TimeSpan.FromHours(3));
    }

    private async Task ClearCustomerRoomKeys(Company company, Customer customer, SupportApiClient.ToolType toolType)
    {
        var redisKey1 = toolType == SupportApiClient.ToolType.Telegram
            ? $"customerRoomKey:telegram:{customer.Id}"
            : $"customerRoomKey:bale:{customer.Id}";
        var redisKey2 = toolType == SupportApiClient.ToolType.Telegram
            ? $"roomKey:telegram:{customer.CustomerId.ToString()}"
            : $"roomKey:bale:{customer.CustomerId.ToString()}";

        await _redisService.RemoveAsync(redisKey1);
        await _redisService.RemoveAsync(string.Format(redisKey2, customer.CustomerId));
    }

    private async Task<Guid?> GetRoomKeyByCustomerAsync(Company company,
        Customer customer,
        SupportApiClient.ToolType toolType,
        int? waitingMessageId,
        bool setRoomKey,
        CancellationToken cancellationToken)
    {
        var redisKey1 = toolType == SupportApiClient.ToolType.Telegram
            ? $"customerRoomKey:telegram:{customer.Id}"
            : $"customerRoomKey:bale:{customer.Id}";

        var redisKey2 = toolType == SupportApiClient.ToolType.Telegram ? "roomKey:telegram:{0}" : "roomKey:bale:{0}";

        var chatId = customer.ChatId.ToString();

        var roomKey = await _redisService.GetAsync<CustomerRoomKeyDto>(redisKey1);

        if (string.IsNullOrEmpty(roomKey?.RoomKey))
        {
            if (setRoomKey)
            {
                var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
                var response =
                    await supportApi.StartChatAsync(customer.CustomerId.ToString(),
                        customer.RequestedDeepLink ?? string.Empty, cancellationToken);
                
                await _redisService.SetAsync(redisKey1,
                    new CustomerRoomKeyDto
                    {
                        Id = customer.Id,
                        ToolType = toolType,
                        ChatId = chatId,
                        BotToken = toolType == SupportApiClient.ToolType.Telegram
                            ? company.TelegramToken.ToString()
                            : company.BaleToken.ToString(),
                        CustomerId = customer.CustomerId,
                        RoomKey = response.Data.RoomKey,
                        ExpireAt = DateTimeOffset.Now.AddMinutes(10)
                    },
                    TimeSpan.FromHours(3));
                redisKey2 = string.Format(redisKey2, response.Data.RoomKey);
                await _redisService.SetAsync(redisKey2,
                    new CustomerRoomKeyDto
                    {
                        WaitingMessageId = waitingMessageId,
                        Id = customer.Id,
                        ToolType = toolType,
                        ChatId = chatId,
                        BotToken = toolType == SupportApiClient.ToolType.Telegram
                            ? company.TelegramToken.ToString()
                            : company.BaleToken.ToString(),
                        CustomerId = customer.CustomerId,
                        RoomKey = response.Data.RoomKey,
                        ExpireAt = DateTimeOffset.Now.AddMinutes(10)
                    },
                    TimeSpan.FromHours(3));

                return Guid.Parse(response.Data.RoomKey);
            }
        }
        else if (!string.IsNullOrEmpty(roomKey?.RoomKey) && roomKey?.ExpireAt < DateTimeOffset.Now)
        {
            var supportApi = _supportApiClientFactory.Create(company.ApiKey, toolType);
            var roomStatusResponse = await supportApi.GetRoomStatusAsync(roomKey.RoomKey, cancellationToken);
            if (roomStatusResponse.Data.RoomClosed)
            {
                await HandleChatClosedEventAsync(roomKey.ToString());
            }
        }

        return roomKey != null ? Guid.Parse(roomKey.RoomKey) : null;
    }

    private async Task<CustomerRoomKeyDto?> GetCustomerInfoByRoomKey(string roomKey,
        CancellationToken cancellationToken)
    {
        var redisKeyTelegram = $"roomKey:telegram:{roomKey}";
        var redisKeyBale = $"roomKey:bale:{roomKey}";

        var telegramData = await _redisService.GetAsync<CustomerRoomKeyDto>(redisKeyTelegram);
        var baleData = await _redisService.GetAsync<CustomerRoomKeyDto>(redisKeyBale);

        return telegramData ?? baleData;
    }
}