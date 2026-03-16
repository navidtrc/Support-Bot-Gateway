// using dt_bots.Application.Endpoints.Support;
// using dt_bots.Domain.Aggregates.Customer;
//
// namespace dt_bots.Application.Extensions;
//
// public static class CustomerExtensions
// {
//     public static string GetChatId(this Customer customer, SupportApiClient.ToolType toolType)
//     {
//         return toolType switch
//         {
//             SupportApiClient.ToolType.Telegram => customer.TelegramChatId?.Value ?? throw new InvalidOperationException("Telegram ChatId is null"),
//             SupportApiClient.ToolType.Bale => customer.BaleChatId?.Value ?? throw new InvalidOperationException("Bale ChatId is null"),
//             _ => throw new ArgumentOutOfRangeException(nameof(toolType), "Unsupported tool type")
//         };
//     }
// }