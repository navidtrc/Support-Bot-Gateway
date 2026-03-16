namespace dt_bots.Application.Services.MessageHandler;

public partial class MessageHandlerService
{
    

    private IEnumerable<IEnumerable<(string Text, string CallbackData)>> GetMainMenu(
        ChatSettingsDataDto settings)
    {
        var buttons = new List<(string, string)>();

        if (settings.ShowKnowledgeBase)
            buttons.Add((ResourceExtension.MessageText("knowledge_base", settings.Language), "knowledge_base"));
        if (settings.ShowChat)
            buttons.Add((ResourceExtension.MessageText("support_agent", settings.Language), "support_agent"));
        if (settings.ShowFAQ)
            buttons.Add((ResourceExtension.MessageText("faq", settings.Language), "faq"));

        return new List<IEnumerable<(string, string)>>
        {
            buttons
        };
    }

    private IEnumerable<IEnumerable<(string Text, string CallbackData)>> GetBackButton(LanguageEnum lang)
    {
        var buttons = new List<(string, string)>();
        buttons.Add((ResourceExtension.MessageText("back", lang), "back"));

        return new List<IEnumerable<(string, string)>>
        {
            buttons
        };
    }


}