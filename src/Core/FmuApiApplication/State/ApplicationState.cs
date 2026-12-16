using FmuApiDomain.Authentication.Models;
using FmuApiDomain.LocalModule.Enums;
using FmuApiDomain.LocalModule.Models;
using FmuApiDomain.State.Interfaces;
using FmuApiDomain.TrueApiIntegration.Models;
using FmuApiDomain.TsPiot.Models;

namespace FmuApiApplication.State;

/// <summary>
/// Хранит рабочее состояние сервиса: токены, статусы модулей и признаки доступности.
/// </summary>
public class ApplicationState : IApplicationState
{
    private bool _online { get; set; } = true;
    private TokenData _trueApiToken { get; set; } = new();
    private TokenData _fmuToken { get; set; } = new();
    private List<OrganizationLocalModuleState> _localModules { get; set; } = [];
    private Dictionary<int, LocalModuleState> _localModuleInformation { get; set; } = [];
    private Dictionary<int, LocalModuleTsPiotCredential> _localModuleTsPiotCredentials { get; set; } = [];
    private Dictionary<int, TsPiotLmBinding> _tsPiotLmBindings { get; set; } = [];
    private bool _withoutOnlineCheck { get; set; } = false;
    private bool _couchDbIsOnline { get; set; } = false;
    private bool _frontolDbIsOnline { get; set; } = false;
    private bool _needRestartService { get; set; } = false;
    private List<TrueApiToken> _trueApiTokens { get; set; } = [];
    private int TsPiotProtocolVersion { get; set; } = 1;
    private List<TsModulePiotState> _tsPiotStates { get; set; } = [];

    public ApplicationState()
    {
        var args = Environment.GetCommandLineArgs();
        _withoutOnlineCheck = args.Contains("--noOnlineCheck");
    }

    public void SetOnlineStatus(bool isOnline)
    {
        if (_online != isOnline)
            _online = isOnline;
    }

    public void UpdateTrueApiToken(TokenData token)
    {
        _trueApiToken = token;
    }

    public bool WithoutOnlineCheck()
    {
        return _withoutOnlineCheck;
    }

    public void UpdateWithoutOnlineCheck(bool value)
    {
        _withoutOnlineCheck = value;
    }

    public void UpdateFmuToken(TokenData token)
    {
        _fmuToken = token;
    }

    public bool IsOnline()
    {
        return _online;
    }

    public TokenData FmuToken()
    {
        return _fmuToken;
    }

    public LocalModuleStatus OrganizationLocalModuleStatus(int organizationId)
    {
        organizationId = OrganizationCode(organizationId);

        var lmStatusInfo = _localModules.FirstOrDefault(p => p.Organization == organizationId);

        if (lmStatusInfo == null)
            return LocalModuleStatus.Unknown;

        return lmStatusInfo.Status;
    }

    private static int OrganizationCode(int organizationId)
    {
        return organizationId == 0 ? 1 : organizationId;
    }

    public void UpdateOrganizationLocalModuleStatus(int organizationId, LocalModuleStatus status)
    {
        var lmStatusInfo = _localModules.FirstOrDefault(p => p.Organization == organizationId);

        if (lmStatusInfo == null)
        {
            lmStatusInfo = new()
            {
                Organization = organizationId,
                Status = status
            };

            _localModules.Add(lmStatusInfo);
        }
        else
            lmStatusInfo.Status = status;
    }

    public void UpdateOrganizationLocalModuleInformation(int organizationId, LocalModuleState localModuleInfo)
    {
        _localModuleInformation.Remove(organizationId);

        _localModuleInformation.Add(organizationId, localModuleInfo);
    }

    public LocalModuleState LocalModuleInformation(int organizationId)
    {
        LocalModuleState? lmInfo;

        _localModuleInformation.TryGetValue(organizationId, out lmInfo);

        return lmInfo ?? new LocalModuleState();
    }

    /// <summary>
    /// Сохраняет токен, которым ТС ПИоТ инициализировал ЛМ организации. Пустой токен очищает сохранённое значение.
    /// </summary>
    public void UpdateLocalModuleTsPiotCredential(int organizationId, string token, DateTime? expiresAtUtc, string fiscalDriveNumber)
    {
        organizationId = OrganizationCode(organizationId);

        if (string.IsNullOrWhiteSpace(token))
        {
            _localModuleTsPiotCredentials.Remove(organizationId);
            return;
        }

        _localModuleTsPiotCredentials[organizationId] = new LocalModuleTsPiotCredential(
            token.Trim(),
            ToUtc(expiresAtUtc),
            fiscalDriveNumber?.Trim() ?? string.Empty);
    }

    /// <summary>
    /// Возвращает действующий токен ТС ПИоТ организации или <c>null</c>, если токена нет либо срок истёк.
    /// </summary>
    public LocalModuleTsPiotCredential? LocalModuleTsPiotCredential(int organizationId)
    {
        organizationId = OrganizationCode(organizationId);

        if (!_localModuleTsPiotCredentials.TryGetValue(organizationId, out var credential))
            return null;

        if (string.IsNullOrWhiteSpace(credential.Token))
            return null;

        if (credential.ExpiresAtUtc.HasValue && credential.ExpiresAtUtc.Value <= DateTime.UtcNow)
            return null;

        return credential;
    }

    /// <summary>
    /// Сохраняет id экземпляра ТС ПИоТ и признак подключённого ЛМ. Пустой id очищает привязку.
    /// </summary>
    public void UpdateTsPiotLmBinding(int organizationId, string instanceId, bool lmConnected)
    {
        organizationId = OrganizationCode(organizationId);

        if (string.IsNullOrWhiteSpace(instanceId))
        {
            _tsPiotLmBindings.Remove(organizationId);
            return;
        }

        _tsPiotLmBindings[organizationId] = new TsPiotLmBinding(instanceId.Trim(), lmConnected);
    }

    public string? TsPiotInstanceId(int organizationId)
    {
        organizationId = OrganizationCode(organizationId);

        return _tsPiotLmBindings.TryGetValue(organizationId, out var binding)
            ? binding.InstanceId
            : null;
    }

    public bool TsPiotLmConnected(int organizationId)
    {
        organizationId = OrganizationCode(organizationId);

        return _tsPiotLmBindings.TryGetValue(organizationId, out var binding) && binding.LmConnected;
    }

    private static DateTime? ToUtc(DateTime? expiresAtUtc)
    {
        if (!expiresAtUtc.HasValue)
            return null;

        return expiresAtUtc.Value.Kind switch
        {
            DateTimeKind.Utc => expiresAtUtc.Value,
            DateTimeKind.Local => expiresAtUtc.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(expiresAtUtc.Value, DateTimeKind.Utc)
        };
    }

    public bool CouchDbOnline()
    {
        return _couchDbIsOnline;
    }

    public void UpdateCouchDbState(bool value)
    {
        _couchDbIsOnline = value;
    }

    public bool FrontolDbOnline()
    {
        return _frontolDbIsOnline;
    }

    public void UpdateFrontolDbState(bool value)
    {
        _frontolDbIsOnline = value;
    }

    public void NeedRestartService(bool flag)
    {
        _needRestartService = flag;
    }

    public bool NeedRestartService()
    {
        return _needRestartService;
    }

    public void UpdateTrueApiToken(string inn, string token, DateTime lifeUntil)
    {
        inn = inn?.Trim() ?? string.Empty;
        var organisationTokenData = _trueApiTokens.FirstOrDefault(p => p.Inn == inn);

        if (organisationTokenData != null)
        {
            _trueApiTokens.Remove(organisationTokenData);
        }

        organisationTokenData = new()
        {
            Inn = inn,
            Token = token,
            LiveUntil = lifeUntil,
        };

        _trueApiTokens.Add(organisationTokenData);
    }

    public TokenData TrueApiToken(string inn)
    {
        inn = inn?.Trim() ?? string.Empty;
        var tokenData = _trueApiTokens.FirstOrDefault(p => p.Inn == inn);

        if (tokenData == null)
            return new();

        if (tokenData.LiveUntil < DateTime.Now)
            return new();

        return new(tokenData.Token, tokenData.LiveUntil); ;
    }

    public TokenData TrueApiToken()
    {
        foreach (var tokenData in _trueApiTokens)
        {
            if (tokenData.LiveUntil > DateTime.Now)
                return new(tokenData.Token, tokenData.LiveUntil);
        }

        return new();
    }

    public int TsPiotApiVersion(string address)
    {
        var protocol = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return protocol?.ProtocolVersion ?? 1;
    }

    public void TsPiotApiVersion(string address, int apiVersion, string moduleVerision)
    {
        var newState = new TsModulePiotState()
        {
            Connection = address,
            ProtocolVersion = apiVersion,
            Version = moduleVerision,
            LastCheck = DateTime.Now,
            Online = true
        };

        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        if (state != null)
        {
            newState.Organization = state.Organization;
            newState.LicenseActiveTill = state.LicenseActiveTill;
            newState.LastCheckStatusCode = state.LastCheckStatusCode;
            _tsPiotStates.Remove(state);
        }

        _tsPiotStates.Add(newState);
    }

    public void TsPiotOffline(string address)
    {
        var newState = new TsModulePiotState()
        {
            Connection = address,
            ProtocolVersion = 1,
            LastCheck = DateTime.Now,
            Online = false
        };

        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        if (state != null)
        {
            newState.ProtocolVersion = state.ProtocolVersion;
            newState.Version = state.Version;
            newState.Organization = state.Organization;
            newState.LicenseActiveTill = state.LicenseActiveTill;
            newState.LastCheckStatusCode = state.LastCheckStatusCode;

            _tsPiotStates.Remove(state);
        }

        _tsPiotStates.Add(newState);
    }

    public bool TsPiotIsOnline(string address)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return state != null && state.Online;
    }

    public DateTime TsPiotLastSee(string address)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return state == null ? DateTime.MinValue : state.LastCheck;
    }

    public string TsPiotModuleVersion(string address)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return state == null ? "-" : state.Version;
    }

    public void UpdateTsPiotLicense(string address, int organizationId, DateTime licenseActiveTill)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        if (state != null)
        {
            _tsPiotStates.Remove(state);
            state.Organization = organizationId;
            state.LicenseActiveTill = licenseActiveTill;
            _tsPiotStates.Add(state);
            return;
        }

        _tsPiotStates.Add(new TsModulePiotState
        {
            Connection = address,
            Organization = organizationId,
            LicenseActiveTill = licenseActiveTill,
            LastCheck = DateTime.Now
        });
    }

    public DateTime? TsPiotLicenseActiveTill(string address)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return state?.LicenseActiveTill;
    }

    public void UpdateTsPiotLastCheckStatusCode(string address, int statusCode)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        if (state != null)
        {
            _tsPiotStates.Remove(state);
            state.LastCheckStatusCode = statusCode;
            _tsPiotStates.Add(state);
            return;
        }

        _tsPiotStates.Add(new TsModulePiotState
        {
            Connection = address,
            LastCheckStatusCode = statusCode,
            LastCheck = DateTime.Now
        });
    }

    public int? TsPiotLastCheckStatusCode(string address)
    {
        var state = _tsPiotStates.FirstOrDefault(p => p.Connection == address);

        return state?.LastCheckStatusCode;
    }
}
