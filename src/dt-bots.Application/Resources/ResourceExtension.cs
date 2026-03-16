using dt_bots.Application.Endpoints.Support.Dto;

namespace dt_bots.Application.Resources;

public static class ResourceExtension
{
    public static string MessageText(this string property, LanguageEnum language = LanguageEnum.Persian)
    {
        try
        {
            string resourceValue = property;
            switch (language)
            {
                case LanguageEnum.Persian:
                    resourceValue = Resource_fa.ResourceManager.GetString(property);
                    break;
                case LanguageEnum.English:
                    resourceValue = Resource_en.ResourceManager.GetString(property);
                    break;
                case LanguageEnum.Arabic:
                    resourceValue = Resource_ar.ResourceManager.GetString(property);
                    break;
            }
            return resourceValue ?? property;
        }
        catch (Exception)
        {
            return property;
        }
    }
}