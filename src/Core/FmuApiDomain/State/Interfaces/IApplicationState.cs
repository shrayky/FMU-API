using FmuApiDomain.Authentication.Models;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Models;

namespace FmuApiDomain.State.Interfaces;

public interface IApplicationState
{
    void SetOnlineStatus(bool isOnline);
    bool IsOnline();
    void UpdateTrueApiToken(TokenData token);
    TokenData FmuToken();
    void UpdateFmuToken(TokenData token);
    LocalModuleStatus OrganizationLocalModuleStatus(int id);
    void UpdateOrganizationLocalModuleStatus(int organizationId, LocalModuleStatus status);
    void UpdateOrganizationLocalModuleInformation(int organizationId, LocalModuleState localModuleInfo);
    LocalModuleState LocalModuleInformation(int organizationId);
    void UpdateLocalModuleTsPiotCredential(int organizationId, string token, DateTime? expiresAtUtc, string fiscalDriveNumber);
    LocalModuleTsPiotCredential? LocalModuleTsPiotCredential(int organizationId);
    void UpdateTsPiotLmBinding(int organizationId, string instanceId, bool lmConnected);
    string? TsPiotInstanceId(int organizationId);
    bool TsPiotLmConnected(int organizationId);
    bool WithoutOnlineCheck();
    void UpdateWithoutOnlineCheck(bool value);
    bool CouchDbOnline();
    void UpdateCouchDbState(bool value);
    bool FrontolDbOnline();
    void UpdateFrontolDbState(bool value);
    void NeedRestartService(bool flag);
    bool NeedRestartService();
    void UpdateTrueApiToken(string inn, string token, DateTime lifeUntil);
    TokenData TrueApiToken();
    TokenData TrueApiToken(string inn);
    int TsPiotApiVersion(string address);
    void TsPiotApiVersion(string address, int apiVersion, string moduleVerision);
    void TsPiotOffline(string address);
    bool TsPiotIsOnline(string address);
    DateTime TsPiotLastSee(string address);
    string TsPiotModuleVersion(string address);
    void UpdateTsPiotLicense(string address, int organizationId, DateTime licenseActiveTill);
    DateTime? TsPiotLicenseActiveTill(string address);
    void UpdateTsPiotLastCheckStatusCode(string address, int statusCode);
    int? TsPiotLastCheckStatusCode(string address);
}
