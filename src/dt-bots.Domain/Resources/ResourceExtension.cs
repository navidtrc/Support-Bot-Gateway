using Domain.Resources;

namespace dt_bots.Domain.Resources;

public static class ResourceExtension
{
    private static readonly string _requiredMessageKey = "ErrorMessage_Required";
    private static readonly string _hasMaxLengthMessageKey = "ErrorMessage_HasMaxLength";
    private static readonly string _hasMinLengthMessageKey = "ErrorMessage_HasMinLength";
    private static readonly string _equalToMessageKey = "ErrorMessage_EqualTo";
    private static readonly string _betweenCharMessageKey = "ErrorMessage_BetweenChar";
    private static readonly string _rangeValueMessageKey = "ErrorMessage_RangeValue";
    private static readonly string _formatMessageKey = "ErrorMessage_Format";

    public static string MessageText(this string property)
    {
        try
        {
            string resourceValue = DomainResources.ResourceManager.GetString(property);
            return resourceValue ?? property;
        }
        catch (Exception)
        {
            return property;
        }
    }

    public static string Required_Message(this string property) =>
        string.Format(_requiredMessageKey.MessageText(), property.MessageText());

    public static string Format_Message(this string property) =>
        string.Format(_formatMessageKey.MessageText(), property.MessageText());

    public static string HasMaxLength_Message(this string property, int maxLength) =>
        string.Format(_hasMaxLengthMessageKey.MessageText(), property.MessageText(), maxLength);

    public static string HasMinLength_Message(this string property, int minLength) =>
        string.Format(_hasMinLengthMessageKey.MessageText(), property.MessageText(), minLength);

    public static string EqualTo_Message(this string property, int equalLength) =>
        string.Format(_equalToMessageKey.MessageText(), property.MessageText(), equalLength);

    public static string BetweenChar_Message(this string property, long min, long max) =>
        string.Format(_betweenCharMessageKey.MessageText(), property.MessageText(), min, max);

    public static string RangeValue_Message(this string property, long min, long max) =>
        string.Format(_rangeValueMessageKey.MessageText(), property.MessageText(), min, max);
}