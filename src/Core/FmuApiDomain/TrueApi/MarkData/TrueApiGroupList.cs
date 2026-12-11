namespace FmuApiDomain.TrueApi.MarkData;

/// <summary>
/// Коды товарных групп из настроек, для которых ошибки проверки марки в Честном знаке игнорируются.
/// </summary>
public static class TrueApiGroupList
{
    /// <summary>
    /// Проверяет, входит ли код товарной группы в список, записанный через пробел.
    /// </summary>
    public static bool Contains(string groupCodes, int groupId)
    {
        if (groupId <= 0 || string.IsNullOrWhiteSpace(groupCodes))
            return false;

        var groupCode = groupId.ToString();

        foreach (var code in groupCodes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (code == groupCode)
                return true;
        }

        return false;
    }
}
