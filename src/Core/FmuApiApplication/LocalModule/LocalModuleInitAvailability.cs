using FmuApiDomain.Configuration.Options.Organization;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApiIntegration;
using FmuApiDomain.TsPiot;

namespace FmuApiApplication.LocalModule;

/// <summary>
/// Признаки доступности инициализации ЛМ для UI и мониторинга.
/// </summary>
public static class LocalModuleInitAvailability
{
    public static bool TsPiotSupportsLmInit(IApplicationState state, PrintGroupData organization)
    {
        var tsPiot = organization.TsPiot;
        if (string.IsNullOrEmpty(tsPiot.Host) || string.IsNullOrEmpty(tsPiot.Port))
            return false;

        var address = $"{tsPiot.Host}:{tsPiot.Port}";
        return TsPiotModuleVersion.SupportsLmInit(state.TsPiotModuleVersion(address));
    }

    public static bool CanInitializeViaTsPiot(IApplicationState state, PrintGroupData organization)
        => TsPiotSupportsLmInit(state, organization)
           && state.TsPiotLmConnected(organization.Id)
           && !string.IsNullOrWhiteSpace(state.TsPiotInstanceId(organization.Id));

    public static bool CanInitializeDirect(IApplicationState state, PrintGroupData organization)
    {
        if (state.LocalModuleTsPiotCredential(organization.Id) != null)
            return false;

        var connection = organization.LocalModuleConnection;
        return connection.Enable
               && !string.IsNullOrWhiteSpace(connection.ConnectionAddress)
               && connection.HasCredentials();
    }

    public static bool HasCredential(IApplicationState state, PrintGroupData organization)
    {
        var credential = XApiKeyCredential.Resolve(
            organization,
            state.TrueApiToken(organization.INN).Token);

        return !string.IsNullOrEmpty(credential);
    }

    public static bool CanInitialize(IApplicationState state, PrintGroupData organization)
        => HasCredential(state, organization)
           && (CanInitializeViaTsPiot(state, organization) || CanInitializeDirect(state, organization));
}
