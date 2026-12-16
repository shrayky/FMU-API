using FmuApiDomain.LocalModule.Enums;

namespace FmuApiDomain.LocalModule.Models
{
    public class OrganizationLocalModuleState
    {
        public int Organization { get; set; } = 0;
        public LocalModuleStatus Status { get; set; } = LocalModuleStatus.Unknown;

        /// <summary>
        /// Признак того, что ЛМ инициализирован ТС ПИоТ: получен непустой, ещё не истёкший токен ТС ПИоТ.
        /// </summary>
        public bool InitializedByTsPiot { get; set; } = false;

        /// <summary>
        /// ЛМ привязан к экземпляру ТС ПИоТ (есть address/port в info).
        /// </summary>
        public bool TsPiotLmConnected { get; set; }

        /// <summary>
        /// Версия ТС ПИоТ поддерживает <c>POST /api/v1/settings/lm/init</c>.
        /// </summary>
        public bool TsPiotSupportsLmInit { get; set; }

        /// <summary>
        /// Кнопка инициализации доступна: есть credential и рабочий путь (ПИоТ или прямой ЛМ).
        /// </summary>
        public bool CanInitialize { get; set; }
    }
}
