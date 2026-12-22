using FmuApiDomain.CentralServiceExchange.Models;
using FmuApiDomain.Configuration;

namespace FmuApiDomain.CentralServiceExchange;

/// <summary>
/// Переносит из пакета центральной службы поля контроля продажи, если они пришли.
/// </summary>
public static class CentralSaleControlApply
{
    public static void ApplyCheckMarkingRequiredByEan(Parameters settings, FmuApiSetting incoming)
    {
        if (incoming.SaleControl.CheckMarkingRequiredByEan is { } value)
            settings.SaleControlConfig.CheckMarkingRequiredByEan = value;
    }

    public static void ApplyRecheckRequestedMarks(Parameters settings, FmuApiSetting incoming)
    {
        if (incoming.SaleControl.RecheckRequestedMarksEnabled is { } enabled)
            settings.SaleControlConfig.RecheckRequestedMarksEnabled = enabled;

        if (incoming.SaleControl.RecheckRequestedMarksTime is { } time)
            settings.SaleControlConfig.RecheckRequestedMarksTime = time;
    }
}
