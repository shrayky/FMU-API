import { Label, TableToolbar, padding } from "../../../utils/ui.js";
import { loadParameters, saveConfiguration } from '../../../services/ConfigurationService.js';
import { pollingManager } from '../../../services/PollingManager.js';
import { showOrganizationForm, collectOrganizationFormData } from "./organizationForm.js";
import { openGisMtWindow } from "./gisMtWindow.js";

class OrganizationsConfigurationElement {
    constructor(id) {
        this.id = id;
        this.formName = "OrganisationForm";
        this.LABELS = {
            title: "Организации",
            newOrg: "Новая организация",
            editOrg: "Организация",
            code: "Код организации (группы печати), если группы печати не используются, то все равно код должен быть 1",
            inn: "ИНН организации",
            name: "Наименование",
            xapikey: "X-API key (действует до 1 октября 2026)",
            xApiKeyStatus: "x-api-key",
            xApiKeyExpired: "Истёк",
            xApiKeyActive: "Действует",
            add: "Сохранить",
            close: "Закрыть",
            enable: "Используется",
            connectionAddress: "Адрес подключения",
            userName: "Имя пользователя",
            password: "Пароль",
            localModuleStatus: "Статус ЛМ",
            LocalModuleTitle: "Локальный модуль Честного знака",
            localModuleStatusTitle: "Статус локального модуля",
            localModuleInit: "Инициализация ЛМ",
            eniseyConnectionAddress: "Адрес подключения БД Енисей",
            tsPiotHost: "Адрес ТС ПИоТ (для Frontol ниже 28)",
            tsPiotPort: "Порт",
            signPassword: "Пароль от ЭЦП",
            LoadToken: "Получить токен",
            DigitalSignature: "Сертификат ЭЦП",
            useExternalToken: "Использовать внешний токен (fmu-api-central)",
            tokenStatus: "Токен",
            tokenNotLoaded: "Не загружен",
            gisMt: "ГИС МТ",
            gisMtWindowTitle: "ГИС МТ",
            productGroupsTab: "Группы",
            operationsTab: "Операции",
            loadProductGroups: "Загрузить группы",
            syncDocuments: "Загрузить документы",
            loadStock: "Загрузить остатки",
            tsPiotInformationPort: "Порт",
            tsPiotinformationEndpoint: "Эндпоинт запроса"
        };

        this.LOCAL_MODULE_STATUS = {
            NOT_CONFIGURED: 0,
            INITIALIZATION: 1,
            READY: 2,
            SYNC_ERROR: 3,
            ENISEY_OFF_LINE: 4,
            UNKNOWN: 5
        };

        this.LOCAL_MODULE_STATUS_DISPLAY = {
            [this.LOCAL_MODULE_STATUS.NOT_CONFIGURED]: { text: "Не настроен", color: "#FFA500" },
            [this.LOCAL_MODULE_STATUS.INITIALIZATION]: { text: "Инициализация", color: "#3498DB" },
            [this.LOCAL_MODULE_STATUS.READY]: { text: "Готов к работе", color: "#2ECC71" },
            [this.LOCAL_MODULE_STATUS.SYNC_ERROR]: { text: "Ошибка синхронизации", color: "#E74C3C" },
            [this.LOCAL_MODULE_STATUS.ENISEY_OFF_LINE]: { text: "Енисей off-line", color: "#E74C3C" },
            [this.LOCAL_MODULE_STATUS.UNKNOWN]: { text: "Неизвестный статус", color: "#E74C3C" }
        };

        this.POLL_INTERVAL = 10000;
        this._startLocalModuleStatusPolling();
        this._startTrueApiTokenStatusPolling();
        this._startXApiKeyStatusPolling();
    }

    _getStatusDisplay(organisationConfig) {
        if (!organisationConfig.localModuleConnection?.enable) {
            return { text: "Не подключен", color: "#FFA500" };
        }

        return this.LOCAL_MODULE_STATUS_DISPLAY[organisationConfig.localModuleStatus] || {
            text: "Неизвестный статус",
            color: "#95A5A6"
        };
    }

    _getTokenStatusDisplay(organisationConfig) {
        if (!organisationConfig.trueApiIntegrationSettings?.enable) {
            return { text: "—", color: "#95A5A6" };
        }

        const status = organisationConfig.trueApiTokenStatus;
        if (!status || status === this.LABELS.tokenNotLoaded) {
            return { text: this.LABELS.tokenNotLoaded, color: "#E74C3C" };
        }

        return { text: status, color: "#2ECC71" };
    }

    loadConfig(config) {
        if (config && config.organisationConfig && config.organisationConfig.printGroups) {
            this.printGroups = config.organisationConfig.printGroups.map(group => ({
                ...group,
                xapikey: group.xapikey ?? group.xAPIKEY ?? "",
                xApiKeyExpired: !!(group.xApiKeyExpired ?? group.XApiKeyExpired),
                trueApiIntegrationSettings: {
                    ...(group.trueApiIntegrationSettings ?? {}),
                    enable: !!(group.trueApiIntegrationSettings?.enable),
                    useExternalToken: !!(group.trueApiIntegrationSettings?.useExternalToken)
                },
                localModuleStatus: this.LOCAL_MODULE_STATUS.NOT_CONFIGURED,
                initializedByTsPiot: false,
                tsPiotLmConnected: false,
                tsPiotSupportsLmInit: false,
                canInitialize: undefined,
                trueApiTokenStatus: ""
            }));
        }

        return this;
    }

    render() {
        const elements = [];
        elements.push(Label("lOrganizations", this.LABELS.title));

        const toolbar = TableToolbar("PrintGroups");

        toolbar.cols.splice(toolbar.cols.length - 1, 0, {
            view: "button",
            value: this.LABELS.gisMt,
            id: "gisMt_PrintGroups",
            disabled: true,
            width: 120,
            tooltip: "Работа с ГИС МТ",
            click: () => this._openGisMtWindow()
        });

        toolbar.cols.splice(toolbar.cols.length - 1, 0, {
            view: "button",
            value: this.LABELS.localModuleInit,
            id: "initLm_PrintGroups",
            disabled: true,
            width: 200,
            tooltip: "Инициализация локального модуля",
            click: () => this._initializeLocalModule()
        });

        elements.push({
            padding: padding,
            name: "organisationConfig",
            rows: [
                toolbar,
                this._createFormTable()
            ]
        });

        return { id: this.id, rows: elements };
    }

    _createFormTable() {
        return {
            view: "formtable",
            id: "PrintGroups",
            name: "organisationConfig.printGroups",
            data: this.printGroups,
            resizeColumn: true,
            resizeRow: true,
            select: true,
            minHeight: 250,
            columns: [
                { id: "id", header: this.LABELS.code },
                { id: "name", header: this.LABELS.name, fillspace: true },
                { id: "inn", header: this.LABELS.inn, fillspace: true },
                {
                    id: "xApiKeyExpired",
                    header: { text: this.LABELS.xApiKeyStatus, css: { "text-align": "center" } },
                    width: 120,
                    template: (obj) => {
                        if (!obj.xapikey)
                            return `<div style="color:#95A5A6;text-align:center">—</div>`;

                        if (obj.xApiKeyExpired)
                            return `<div style="color:#E74C3C;font-weight:bold;text-align:center">${this.LABELS.xApiKeyExpired}</div>`;

                        return `<div style="color:#2ECC71;text-align:center">${this.LABELS.xApiKeyActive}</div>`;
                    }
                },
                {
                    id: "localModuleStatus",
                    header: { text: this.LABELS.localModuleStatusTitle, css: { "text-align": "center" } },
                    fillspace: true,
                    template: (obj) => {
                        const status = this._getStatusDisplay(obj);
                        return `<div style="
                            color: ${status.color};
                            font-weight: bold;
                            text-align: center;
                            padding: 2px 5px;
                            border-radius: 3px;
                            background: ${status.color}15;
                        ">${status.text}</div>`;
                    }
                },
                {
                    id: "trueApiTokenStatus",
                    header: { text: this.LABELS.tokenStatus, css: { "text-align": "center" } },
                    fillspace: true,
                    template: (obj) => {
                        const status = this._getTokenStatusDisplay(obj);
                        return `<div style="
                            color: ${status.color};
                            font-weight: bold;
                            text-align: center;
                            padding: 2px 5px;
                            border-radius: 3px;
                            background: ${status.color}15;
                        ">${status.text}</div>`;
                    }
                }
            ],
            on: {
                onAfterSelect: () => {
                    $$("delete_PrintGroups").enable();
                    this._updateInitButtonState();
                },
                onAfterDelete: () => {
                    $$("delete_PrintGroups").disable();
                    if ($$("PrintGroups").count() == 0)
                        $$("deleteAll_PrintGroups").disable();
                    this._updateInitButtonState();
                },
                onBeforeAdd: (id, obj) => {
                    if (obj.xapikey == undefined) {
                        this.showForm(this.LABELS.newOrg, "PrintGroups");
                        return false;
                    }
                },
                onItemDblClick: (id) => {
                    this.showForm(this.LABELS.editOrg, "PrintGroups", id);
                }
            }
        };
    }

    showForm(label, tableId, id) {
        showOrganizationForm({
            labels: this.LABELS,
            formName: this.formName,
            tableId,
            id,
            onSave: (tid, rowId) => this._handleAddButton(tid, rowId)
        });
    }

    _handleAddButton(tableId, id) {
        const organizationId = $$("OrganizationId").getValue();
        if (organizationId == "") return;

        const table = $$(tableId);
        if (table == undefined) return;

        const existRows = table.find(obj => obj.id == organizationId && organizationId != id);
        if (existRows.length > 0) {
            webix.message({
                text: "Организация с таким кодом уже есть в списке!",
                type: "error"
            });
            return;
        }

        const newData = collectOrganizationFormData(table, id);

        if (id == undefined)
            table.add(newData);
        else
            table.updateItem(id, newData);

        if (table.count() > 0)
            $$("deleteAll_PrintGroups").enable();

        $$(this.formName).close();
        this._saveConfiguration();
        this._updateInitButtonState();
    }

    _saveConfiguration() {
        saveConfiguration("body");
    }

    _updateInitButtonState() {
        const selectedId = $$("PrintGroups").getSelectedId();
        const initButton = $$("initLm_PrintGroups");
        const gisMtButton = $$("gisMt_PrintGroups");

        if (!selectedId) {
            if (initButton) initButton.disable();
            if (gisMtButton) gisMtButton.disable();
            return;
        }

        const item = $$("PrintGroups").getItem(selectedId);

        if (initButton) {
            if (this._canInitializeLocalModule(item)) initButton.enable();
            else initButton.disable();
        }

        if (gisMtButton) {
            if (!!item.trueApiIntegrationSettings?.enable)
                gisMtButton.enable();
            else
                gisMtButton.disable();
        }
    }

    /**
     * Кнопка активна при наличии credential и пути init (ТС ПИоТ или прямой ЛМ).
     * canInitialize с сервера — источник правды; до первого опроса — локальная оценка.
     */
    _canInitializeLocalModule(item) {
        if (!item) return false;

        if (typeof item.canInitialize === "boolean")
            return item.canInitialize;

        const hasCredential = this._hasInitCredential(item);
        if (!hasCredential) return false;

        if (item.tsPiotSupportsLmInit && item.tsPiotLmConnected)
            return true;

        const connection = item.localModuleConnection ?? {};
        const directReady = connection.enable &&
            connection.connectionAddress &&
            connection.userName &&
            connection.password;

        return directReady && !item.initializedByTsPiot;
    }

    _hasInitCredential(item) {
        const key = (item.xapikey ?? "").trim();
        if (!item.xApiKeyExpired && key.length > 0)
            return true;

        const tokenStatus = item.trueApiTokenStatus ?? "";
        return !!tokenStatus && tokenStatus !== this.LABELS.tokenNotLoaded;
    }

    _openGisMtWindow() {
        const selectedId = $$("PrintGroups").getSelectedId();
        if (!selectedId) {
            webix.message({ text: "Выберите организацию", type: "warning" });
            return;
        }

        const item = $$("PrintGroups").getItem(selectedId);
        if (!item.trueApiIntegrationSettings?.enable) {
            webix.message({ text: "Включите True API интеграцию для организации", type: "warning" });
            return;
        }

        openGisMtWindow({
            item,
            selectedId,
            labels: this.LABELS,
            onSaveConfiguration: () => this._saveConfiguration()
        });
    }

    _startLocalModuleStatusPolling() {
        pollingManager.register(
            "localModuleStatus",
            async () => {
                try {
                    const response = await fetch('/api/lm/state');
                    if (!response.ok)
                        throw new Error('Ошибка получения статусов');

                    this._applyLocalModuleStates(await response.json());
                } catch (error) {
                    console.error("Ошибка при получении статусов ЛМ:", error);
                }
            },
            this.POLL_INTERVAL,
            { autoStart: true }
        );
    }

    /**
     * Обновляет строки таблицы из ответа GET /api/lm/state:
     * status — числовой код LOCAL_MODULE_STATUS; canInitialize — доступность кнопки init.
     */
    _applyLocalModuleStates(states) {
        const table = $$("PrintGroups");
        if (!table || !Array.isArray(states)) return;

        states.forEach(state => {
            const organization = state.organization;
            if (!table.exists(organization)) return;

            const item = table.getItem(organization);

            table.updateItem(organization, {
                ...item,
                localModuleStatus: Number.isInteger(state.status) ? state.status : this.LOCAL_MODULE_STATUS.UNKNOWN,
                initializedByTsPiot: !!state.initializedByTsPiot,
                tsPiotLmConnected: !!state.tsPiotLmConnected,
                tsPiotSupportsLmInit: !!state.tsPiotSupportsLmInit,
                canInitialize: !!state.canInitialize
            });
        });

        this._updateInitButtonState();
    }

    _startTrueApiTokenStatusPolling() {
        pollingManager.register(
            "trueApiTokenStatus",
            async () => {
                try {
                    const response = await fetch("/api/ts/token/states");
                    if (!response.ok)
                        throw new Error("Ошибка получения статусов токенов");

                    const states = await response.json();
                    const table = $$("PrintGroups");
                    if (!table) return;

                    states.forEach(({ organization, status }) => {
                        if (!table.exists(organization)) return;

                        const item = table.getItem(organization);
                        table.updateItem(organization, {
                            ...item,
                            trueApiTokenStatus: status
                        });
                    });

                    this._updateInitButtonState();
                } catch (error) {
                    console.error("Ошибка при получении статусов токенов True API:", error);
                }
            },
            this.POLL_INTERVAL,
            { autoStart: true }
        );
    }

    /**
     * Подтягивает x-api-key и признак истечения из актуальной конфигурации службы:
     * обмен с центром меняет их без перезагрузки экрана настроек.
     */
    _startXApiKeyStatusPolling() {
        pollingManager.register(
            "xApiKeyStatus",
            async () => {
                try {
                    const config = await loadParameters();
                    this._applyXApiKeyStates(config?.organisationConfig?.printGroups);
                } catch (error) {
                    console.error("Ошибка при получении статусов x-api-key:", error);
                }
            },
            this.POLL_INTERVAL,
            { autoStart: true }
        );
    }

    _applyXApiKeyStates(groups) {
        const table = $$("PrintGroups");
        if (!table || !Array.isArray(groups))
            return;

        groups.forEach(group => {
            const id = group.id;
            if (id == null || !table.exists(id))
                return;

            const item = table.getItem(id);
            const xapikey = group.xapikey ?? group.xAPIKEY ?? "";
            const xApiKeyExpired = !!(group.xApiKeyExpired ?? group.XApiKeyExpired);

            if ((item.xapikey ?? "") === xapikey && !!item.xApiKeyExpired === xApiKeyExpired)
                return;

            table.updateItem(id, {
                ...item,
                xapikey,
                xApiKeyExpired
            });
        });

        this._updateInitButtonState();
    }

    _initializeLocalModule() {
        const selectedId = $$("PrintGroups").getSelectedId();
        if (!selectedId) {
            webix.message({
                text: "Выберите организацию для инициализации локального модуля",
                type: "warning"
            });
            return;
        }

        const table = $$("PrintGroups");
        const item = table.getItem(selectedId);

        if (!this._canInitializeLocalModule(item))
            return;

        // Через ТС ПИоТ повторная инициализация допускается даже при токене ПИоТ.
        if (item.initializedByTsPiot && !(item.tsPiotSupportsLmInit && item.tsPiotLmConnected)) {
            webix.message({
                text: `Локальный модуль организации "${item.name}" инициализирован ТС ПИоТ, инициализация не требуется`,
                type: "info"
            });
            return;
        }

        if (item.localModuleStatus === this.LOCAL_MODULE_STATUS.NOT_CONFIGURED
            || item.localModuleStatus === this.LOCAL_MODULE_STATUS.SYNC_ERROR
            || (item.tsPiotSupportsLmInit && item.tsPiotLmConnected)) {
            this._startInitialization(selectedId);
            return;
        }

        if (item.localModuleStatus != this.LOCAL_MODULE_STATUS.READY) {
            webix.message({
                text: `В этом статусе ЛМ ${this.LOCAL_MODULE_STATUS_DISPLAY[item.localModuleStatus].text} нельзя выполнять инициализацию!`,
                type: "warning"
            });
            return;
        }

        webix.confirm({
            title: "Инициализация локального модуля",
            text: `Выполнить повторную инициализацию локального модуля для организации "${item.name}"?`,
            ok: "Да",
            cancel: "Отмена",
            callback: (result) => {
                if (result)
                    this._startInitialization(selectedId);
            }
        });
    }

    _startInitialization(selectedId) {
        // Статус «Инициализация» и сообщение об успехе показываем только после ответа сервиса:
        // при 409 (ЛМ инициализирован ТС ПИоТ) инициализация не запускается.
        fetch(`/api/lm/init/${selectedId}`, { method: 'POST' })
            .then(async response => {
                if (!response.ok)
                    throw new Error(await readInitError(response));

                this._refreshLocalModuleStatus();

                webix.message({
                    text: "Запущена инициализация локального модуля",
                    type: "info"
                });
            })
            .catch(error => {
                console.error("Ошибка при отправке запроса инициализации:", error);
                webix.message({
                    text: `Ошибка при отправке запроса инициализации: ${error.message}`,
                    type: "error"
                });
            });
    }

    /**
     * Запрашивает у сервиса фактические статусы ЛМ: инициализация могла не запуститься.
     * Используется список GET /api/lm/state, где status — числовой код, как и ждёт таблица.
     */
    async _refreshLocalModuleStatus() {
        try {
            const response = await fetch('/api/lm/state');
            if (!response.ok)
                return;

            this._applyLocalModuleStates(await response.json());
        } catch (error) {
            console.error("Ошибка при получении статуса ЛМ после инициализации:", error);
        }
    }
}

async function readInitError(response) {
    try {
        const body = await response.json();
        if (body && body.message)
            return body.message;
    } catch (error) {
        console.error(error);
    }

    return `Ошибка инициализации локального модуля: ${response.status}`;
}

export default function (id, config) {
    return new OrganizationsConfigurationElement(id)
        .loadConfig(config)
        .render();
}
