using FmuApiDomain.CentralServiceExchange.Models;
using FmuApiDomain.Configuration;

namespace FmuApiDomain.CentralServiceExchange;

/// <summary>
/// Переносит из пакета центральной службы проверку обязательности маркировки по EAN, если поле пришло.
/// </summary>
public static class CentralSaleControlApply
{
    public static void ApplyCheckMarkingRequiredByEan(Parameters settings, FmuApiSetting incoming)
    {
        if (incoming.SaleControl.CheckMarkingRequiredByEan is { } value)
            settings.SaleControlConfig.CheckMarkingRequiredByEan = value;
    }
}
