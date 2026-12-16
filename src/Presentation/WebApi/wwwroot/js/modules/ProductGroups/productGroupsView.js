import { hasGroupSetting } from "./hasGroupSetting.js";
import { missingProductGroups } from "./missingProductGroups.js";

class ProductGroupsView {
    constructor(id) {
        this.id = id;
        this.formName = "ProductGroupsView";
        this.mappingApi = "/api/product-groups/mapping";
        this.defaultsApi = "/api/product-groups/mapping/defaults";
        this.fillDefaultsApi = "/api/product-groups/mapping/fill-defaults";
        this._defaults = [];
        this._hotkeys = null;

        this.LABELS = {
            formTitle: "FMU-API: Товарные группы",
            atolCode: "Код Атол",
            trueApiGroupId: "Код ЧЗ",
            name: "Название",
            checkSmp: "ЕМЦ",
            checkMrp: "Контроль МРЦ",
            checkExpireDate: "Срок годности!",
            haveExpireDate: "Есть срок годности",
            forbidSaleByExpireDate: "Запрет продажи по сроку",
            help: "?",
            helpTitle: "Флажки товарных групп",
            add: "Добавить",
            remove: "Удалить",
            refresh: "Обновить",
            fillDefaults: "Заполнить по умолчанию",
            onlyWithSettings: "Только с настройкой",
            pickTitle: "Добавить товарную группу",
            nothingToAdd: "Больше нечего добавить",
            noRowSelected: "Выберите строку",
            deleteConfirm: "Удалить маппинг кода Атол {0}?",
            fillConfirm: "Заменить все товарные группы значениями по умолчанию?",
            saveError: "Не удалось сохранить маппинг",
            deleteError: "Не удалось удалить маппинг",
            loadError: "Не удалось загрузить данные",
            fillError: "Не удалось заполнить по умолчанию",
            save: "Сохранить",
            cancel: "Отмена"
        };

        this.NAMES = {
            section: "pgMappingSection",
            mappingTable: "pgMappingTable",
            onlyWithSettings: "pgOnlyWithSettings",
            pickWindow: "pgMappingPickWindow",
            pickTable: "pgMappingPickTable",
            pickAddButton: "pgMappingPickAdd",
            pickCancelButton: "pgMappingPickCancel",
            helpWindow: "pgMappingHelpWindow"
        };

        this.FLAG_COLUMNS = ["checkSmp", "checkMrp", "checkExpireDate", "haveExpireDate", "forbidSaleByExpireDate"];

        webix.html.addStyle(
            "#pgMappingTable .webix_ss_header .webix_hcell{line-height:48px;}" +
            ".pg-header-twoline{display:flex;flex-direction:column;justify-content:center;" +
            "line-height:18px !important;white-space:normal;text-align:center;height:48px;box-sizing:border-box;}" +
            ".pg-help .webix_template{padding:14px 16px;line-height:1.45;}" +
            ".pg-help-item{margin-bottom:16px;}" +
            ".pg-help-title{font-weight:600;}" +
            ".pg-help-when{margin:2px 0 4px;opacity:0.75;}",
            "pg-header-twoline"
        );
    }

    loadConfig() {
        return this;
    }

    delayedDataLoading() {
        setTimeout(() => this._loadMapping(), 300);
        return this;
    }

    render() {
        $$("toolbarLabel").setValue(this.LABELS.formTitle);

        return {
            view: "form",
            id: this.id,
            name: this.formName,
            elements: [
                {
                    id: this.NAMES.section,
                    rows: [
                        this._mappingToolbar(),
                        this._mappingTable()
                    ]
                }
            ]
        };
    }

    _mappingToolbar() {
        return {
            view: "toolbar",
            borderless: true,
            elements: [
                {
                    view: "button",
                    value: this.LABELS.add,
                    width: 120,
                    click: () => this._openAddWindow()
                },
                {
                    view: "button",
                    value: this.LABELS.remove,
                    width: 120,
                    click: () => this._deleteSelected()
                },
                {
                    view: "button",
                    value: this.LABELS.fillDefaults,
                    width: 200,
                    click: () => this._fillDefaults()
                },
                {
                    view: "toggle",
                    id: this.NAMES.onlyWithSettings,
                    label: this.LABELS.onlyWithSettings,
                    offLabel: this.LABELS.onlyWithSettings,
                    onLabel: this.LABELS.onlyWithSettings,
                    width: 190,
                    on: {
                        onChange: () => this._applyMappingFilter()
                    }
                },
                {
                    view: "button",
                    value: this.LABELS.refresh,
                    width: 120,
                    click: () => this._loadMapping()
                },
                {
                    view: "button",
                    value: this.LABELS.help,
                    width: 40,
                    click: () => this._openHelpWindow()
                },
                {}
            ]
        };
    }

    _mappingTable() {
        return {
            view: "datatable",
            id: this.NAMES.mappingTable,
            editable: true,
            select: "row",
            gravity: 1,
            columns: [
                { id: "atolCode", header: this.LABELS.atolCode, width: 110, sort: "int" },
                { id: "trueApiGroupId", header: this.LABELS.trueApiGroupId, width: 110, sort: "int", editor: "text" },
                {
                    id: "name",
                    header: this.LABELS.name,
                    fillspace: true,
                    sort: "string",
                    editor: "text",
                    template: (obj) => webix.template.escape(obj.name ?? "")
                },
                {
                    id: "checkSmp",
                    header: this.LABELS.checkSmp,
                    width: 70,
                    template: "{common.checkbox()}",
                    checkValue: true,
                    uncheckValue: false
                },
                {
                    id: "checkMrp",
                    header: { text: this.LABELS.checkMrp, css: "pg-header-twoline" },
                    width: 90,
                    css: { "text-align": "center" },
                    template: "{common.checkbox()}",
                    checkValue: true,
                    uncheckValue: false
                },
                {
                    id: "checkExpireDate",
                    header: { text: "Срок<br>годности!", css: "pg-header-twoline" },
                    width: 90,
                    css: { "text-align": "center" },
                    template: "{common.checkbox()}",
                    checkValue: true,
                    uncheckValue: false
                },
                {
                    id: "haveExpireDate",
                    header: { text: "Есть срок<br>годности", css: "pg-header-twoline" },
                    width: 90,
                    css: { "text-align": "center" },
                    template: "{common.checkbox()}",
                    checkValue: true,
                    uncheckValue: false
                },
                {
                    id: "forbidSaleByExpireDate",
                    header: { text: "Запрет продажи<br>по сроку", css: "pg-header-twoline" },
                    width: 120,
                    css: { "text-align": "center" },
                    template: "{common.checkbox()}",
                    checkValue: true,
                    uncheckValue: false
                }
            ],
            headerRowHeight: 56,
            checkboxRefresh: true,
            data: [],
            on: {
                onAfterEditStop: (state, editor) => this._onMappingEdited(state, editor),
                onCheck: (rowId, colId, state) => this._onCheckChanged(rowId, colId, state)
            }
        };
    }

    _section() {
        return $$(this.NAMES.section) || $$(this.id);
    }

    _beginBusy() {
        const section = this._section();
        if (!section)
            return;

        webix.extend(section, webix.ProgressBar, true);
        section.disable();
        section.showProgress({ type: "icon" });
    }

    _endBusy() {
        const section = this._section();
        if (!section)
            return;

        section.hideProgress();
        section.enable();
    }

    async _loadMapping() {
        this._beginBusy();
        try {
            const [rowsResponse, defaultsResponse] = await Promise.all([
                fetch(this.mappingApi),
                fetch(this.defaultsApi)
            ]);

            if (!rowsResponse.ok || !defaultsResponse.ok)
                throw new Error(rowsResponse.statusText || defaultsResponse.statusText);

            const rows = await rowsResponse.json();
            this._defaults = await defaultsResponse.json();

            const table = $$(this.NAMES.mappingTable);
            if (!table)
                return;

            table.clearAll();
            table.parse((rows || []).map((row) => this._toRow(row)));
            this._applyMappingFilter();
        } catch (error) {
            console.error(error);
            webix.message({ text: this.LABELS.loadError, type: "error" });
        } finally {
            this._endBusy();
        }
    }

    _toRow(row) {
        const atolCode = this._toInt(row.atolCode);
        return {
            id: atolCode || webix.uid(),
            atolCode,
            trueApiGroupId: this._toInt(row.trueApiGroupId),
            name: row.name || "",
            checkSmp: !!row.checkSmp,
            checkMrp: !!row.checkMrp,
            checkExpireDate: !!row.checkExpireDate,
            haveExpireDate: !!row.haveExpireDate,
            forbidSaleByExpireDate: !!row.forbidSaleByExpireDate
        };
    }

    _toInt(value) {
        const parsed = parseInt(value, 10);
        return Number.isNaN(parsed) ? 0 : parsed;
    }

    _applyMappingFilter() {
        const table = $$(this.NAMES.mappingTable);
        if (!table)
            return;

        const onlyWithSettings = !!$$(this.NAMES.onlyWithSettings)?.getValue();
        if (onlyWithSettings)
            table.filter((row) => hasGroupSetting(row));
        else
            table.filter();
    }

    async _onMappingEdited(state, editor) {
        if (state.value === state.old)
            return;

        const table = $$(this.NAMES.mappingTable);
        const item = table.getItem(editor.row);
        if (!item)
            return;

        const saved = await this._saveMapping(this._entityFromRow(item));

        if (!saved)
            this._loadMapping();
    }

    async _onCheckChanged(rowId, colId, state) {
        if (!this.FLAG_COLUMNS.includes(colId))
            return;

        const table = $$(this.NAMES.mappingTable);
        const item = table.getItem(rowId);
        if (!item)
            return;

        item[colId] = !!state;
        table.updateItem(rowId, item);

        const saved = await this._saveMapping(this._entityFromRow(item));

        if (!saved)
            this._loadMapping();
        else
            this._applyMappingFilter();
    }

    _entityFromRow(item) {
        return {
            atolCode: this._toInt(item.atolCode),
            trueApiGroupId: this._toInt(item.trueApiGroupId),
            name: item.name || "",
            checkSmp: !!item.checkSmp,
            checkMrp: !!item.checkMrp,
            checkExpireDate: !!item.checkExpireDate,
            haveExpireDate: !!item.haveExpireDate,
            forbidSaleByExpireDate: !!item.forbidSaleByExpireDate
        };
    }

    async _saveMapping(entity) {
        try {
            const response = await fetch(this.mappingApi, {
                method: "PUT",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(entity)
            });

            if (!response.ok) {
                webix.message({ text: this.LABELS.saveError, type: "error" });
                return false;
            }

            return true;
        } catch (error) {
            console.error(error);
            webix.message({ text: this.LABELS.saveError, type: "error" });
            return false;
        }
    }

    async _openAddWindow() {
        if (!this._defaults.length) {
            try {
                const response = await fetch(this.defaultsApi);
                if (!response.ok)
                    throw new Error(response.statusText);
                this._defaults = await response.json();
            } catch (error) {
                console.error(error);
                webix.message({ text: this.LABELS.loadError, type: "error" });
                return;
            }
        }

        const missing = missingProductGroups(this._defaults, this._takenAtolCodes());
        if (missing.length === 0) {
            webix.message(this.LABELS.nothingToAdd);
            return;
        }

        this._openGroupPick(missing);
    }

    _takenAtolCodes() {
        const table = $$(this.NAMES.mappingTable);
        const codes = [];
        if (!table)
            return codes;

        table.data.each((item) => {
            const code = this._toInt(item.atolCode);
            if (code)
                codes.push(code);
        }, null, true);

        return codes;
    }

    _openGroupPick(rows) {
        if ($$(this.NAMES.pickWindow))
            $$(this.NAMES.pickWindow).close();

        this._setHotkeys(this._pickHotkeys());

        webix.ui({
            view: "window",
            id: this.NAMES.pickWindow,
            modal: true,
            position: "center",
            width: 640,
            head: this.LABELS.pickTitle,
            on: {
                onDestruct: () => this._clearHotkeys()
            },
            body: {
                rows: [
                    {
                        view: "datatable",
                        id: this.NAMES.pickTable,
                        select: "row",
                        multiselect: "touch",
                        height: 360,
                        columns: [
                            { id: "atolCode", header: this.LABELS.atolCode, width: 110 },
                            { id: "trueApiGroupId", header: this.LABELS.trueApiGroupId, width: 110 },
                            {
                                id: "name",
                                header: this.LABELS.name,
                                fillspace: true,
                                template: (row) => webix.template.escape(row.name ?? "")
                            }
                        ],
                        data: rows.map((row) => this._toRow(row))
                    },
                    {
                        cols: [
                            {},
                            {
                                view: "button",
                                id: this.NAMES.pickAddButton,
                                value: this.LABELS.add,
                                width: 140,
                                click: () => this._confirmGroupPick()
                            },
                            {
                                view: "button",
                                id: this.NAMES.pickCancelButton,
                                value: this.LABELS.cancel,
                                width: 140,
                                click: () => $$(this.NAMES.pickWindow).close()
                            }
                        ]
                    }
                ]
            }
        }).show();

        const pick = $$(this.NAMES.pickTable);
        const first = pick?.getFirstId();
        if (first)
            pick.select(first);
    }

    async _confirmGroupPick() {
        const pick = $$(this.NAMES.pickTable);
        const raw = pick?.getSelectedId(true);
        const selected = raw == null ? [] : [].concat(raw);
        if (!selected.length)
            return;

        const toggle = $$(this.NAMES.onlyWithSettings);
        if (toggle && toggle.getValue())
            toggle.setValue(0);

        for (const rowId of selected) {
            const item = pick.getItem(rowId);
            if (!item)
                continue;

            const saved = await this._saveMapping(this._entityFromRow(item));
            if (!saved)
                return;
        }

        $$(this.NAMES.pickWindow).close();
        await this._loadMapping();
    }

    _fillDefaults() {
        webix.confirm({
            text: this.LABELS.fillConfirm,
            ok: this.LABELS.fillDefaults,
            cancel: this.LABELS.cancel,
            callback: async (result) => {
                if (!result)
                    return;

                this._beginBusy();
                try {
                    const response = await fetch(this.fillDefaultsApi, { method: "POST" });
                    if (!response.ok) {
                        webix.message({ text: this.LABELS.fillError, type: "error" });
                        return;
                    }

                    const rows = await response.json();
                    this._defaults = rows;
                    const table = $$(this.NAMES.mappingTable);
                    if (!table)
                        return;

                    table.clearAll();
                    table.parse((rows || []).map((row) => this._toRow(row)));
                    this._applyMappingFilter();
                } catch (error) {
                    console.error(error);
                    webix.message({ text: this.LABELS.fillError, type: "error" });
                } finally {
                    this._endBusy();
                }
            }
        });
    }

    _openHelpWindow() {
        const id = this.NAMES.helpWindow;
        if ($$(id))
            $$(id).close();

        webix.ui({
            view: "window",
            id,
            modal: true,
            position: "center",
            width: 560,
            height: 640,
            head: {
                view: "toolbar",
                elements: [
                    { view: "label", label: this.LABELS.helpTitle },
                    {
                        view: "icon",
                        icon: "wxi-close",
                        click: () => $$(id).close()
                    }
                ]
            },
            body: {
                view: "template",
                scroll: "y",
                css: "pg-help",
                template: this._helpHtml()
            }
        }).show();
    }

    _helpHtml() {
        const items = [
            {
                title: "ЕМЦ",
                when: "Начало чека (begin) — перед добавлением оплаты",
                text: "Признак того, что у товара нужно контролировать ЕМЦ. Если цена ниже — отказ «цена ниже минимальной розничной». По умолчанию включён у табака (3), альтернативного табака (12) и никотиносодержащей продукции (16). У остальных групп значение ЕМЦ из ответа проверки убирается."
            },
            {
                title: "Контроль МРЦ",
                when: "Начало чека (begin) — перед добавлением оплаты",
                text: "Включён: цена должна точно совпасть с МРЦ. По умолчанию включён только у табака (3)."
            },
            {
                title: "Срок годности!",
                when: "Начало чека (begin) — перед добавлением оплаты",
                text: "Нет срока годности у марки — отказ «отсутствует срок годности». Чтобы исключить продажу товара при офлайн-проверке."
            },
            {
                title: "Есть срок годности",
                when: "Проверка марки (check) — при сканировании марки",
                text: "Продажу не запрещает. Для Фронтола 29 и выше — признак того, что у этого товара надо показать сообщение «проверь срок годности» при офлайн-проверке. По умолчанию у групп с коротким сроком (молоко, вода, пиво, корма, икра, мясо, консервы, масла, бакалея, сладости)."
            },
            {
                title: "Запрет продажи по сроку",
                when: "Начало чека (begin) — перед добавлением оплаты",
                text: "Срок уже истёк — отказ продажи. Пустой срок этим флажком не проверяется. По умолчанию у тех же групп, что и «Есть срок годности»."
            }
        ];

        return items.map(item =>
            `<div class="pg-help-item">` +
            `<div class="pg-help-title">${item.title}</div>` +
            `<div class="pg-help-when">${item.when}</div>` +
            `<div>${item.text}</div>` +
            `</div>`
        ).join("");
    }

    async _deleteSelected() {
        const table = $$(this.NAMES.mappingTable);
        const selected = table.getSelectedItem();
        if (!selected) {
            webix.message(this.LABELS.noRowSelected);
            return;
        }

        webix.confirm({
            text: this.LABELS.deleteConfirm.replace("{0}", selected.atolCode),
            ok: this.LABELS.remove,
            cancel: this.LABELS.cancel,
            callback: async (result) => {
                if (!result)
                    return;

                try {
                    const response = await fetch(`${this.mappingApi}/${selected.atolCode}`, {
                        method: "DELETE"
                    });

                    if (!response.ok) {
                        webix.message({ text: this.LABELS.deleteError, type: "error" });
                        return;
                    }

                    await this._loadMapping();
                } catch (error) {
                    console.error(error);
                    webix.message({ text: this.LABELS.deleteError, type: "error" });
                }
            }
        });
    }

    _pickHotkeys() {
        return [
            {
                key: "esc",
                handler: () => {
                    if (this._activeWindow() !== this.NAMES.pickWindow)
                        return;
                    $$(this.NAMES.pickWindow)?.close();
                    return false;
                }
            },
            {
                key: "alt+enter",
                handler: () => {
                    if (this._activeWindow() !== this.NAMES.pickWindow)
                        return;
                    this._confirmGroupPick();
                    return false;
                }
            }
        ];
    }

    _activeWindow() {
        const top = webix.UIManager.getTop();
        return top?.config?.id;
    }

    _setHotkeys(handlers) {
        this._clearHotkeys();
        this._hotkeys = handlers;
        handlers.forEach(({ key, handler }) => webix.UIManager.addHotKey(key, handler));
    }

    _clearHotkeys() {
        if (!this._hotkeys)
            return;

        this._hotkeys.forEach(({ key, handler }) => webix.UIManager.removeHotKey(key, handler));
        this._hotkeys = null;
    }
}

export default function (id) {
    return new ProductGroupsView(id)
        .loadConfig()
        .delayedDataLoading()
        .render();
}
