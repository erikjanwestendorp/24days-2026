import { css, html } from "@umbraco-cms/backoffice/external/lit";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { umbHttpClient } from "@umbraco-cms/backoffice/http-client";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbFormControlMixin } from "@umbraco-cms/backoffice/validation";

/**
 * Property editor UI that selects a registered Umbraco Automate connection type by its alias,
 * used by the Get Connections action. An empty value means "any connection type".
 *
 * Temporary port of the `Umb.Automate.ConnectionTypePicker` from
 * https://github.com/umbraco/Umbraco.Automate/pull/600, written as plain JavaScript so it needs
 * no build step. It reads the same Automate management API endpoint as the built-in catalogue.
 */
const CONNECTION_TYPES_URL = "/umbraco/automate/management/api/v1/catalogue/connection-types";

export class CommunityConnectionTypePickerElement extends UmbFormControlMixin(UmbLitElement, undefined) {
    static properties = {
        readonly: { type: Boolean, reflect: true },
        _connectionTypes: { state: true },
        _loading: { state: true },
        _error: { state: true },
    };

    constructor() {
        super();
        this.readonly = false;
        this._connectionTypes = [];
        this._loading = true;
        this._error = undefined;
    }

    firstUpdated() {
        void this.#load();
    }

    async #load() {
        this._loading = true;
        this._error = undefined;

        try {
            const { data, error } = await umbHttpClient.get({
                url: CONNECTION_TYPES_URL,
                security: [{ scheme: "bearer", type: "http" }],
            });

            if (error || !Array.isArray(data)) {
                this._error = "Could not load connection types.";
                return;
            }

            this._connectionTypes = [...data].sort((a, b) => a.name.localeCompare(b.name));
        } catch {
            this._error = "Could not load connection types.";
        } finally {
            this._loading = false;
        }
    }

    #buildOptions() {
        const options = [
            { name: "All connection types", value: "", selected: !this.value },
            ...this._connectionTypes.map((type) => ({
                name: type.name,
                value: type.alias,
                selected: type.alias === this.value,
            })),
        ];

        // Keep a saved alias whose type is no longer registered (e.g. its package was removed)
        // visible instead of silently blanking the setting on save.
        if (this.value && !this._connectionTypes.some((type) => type.alias === this.value)) {
            options.push({
                name: `Missing connection type (${this.value})`,
                value: this.value,
                selected: true,
            });
        }

        return options;
    }

    #onChange(event) {
        const next = event.target.value;
        if (next === (this.value ?? "")) return;
        this.value = next;
        this.dispatchEvent(new UmbChangeEvent());
    }

    render() {
        if (this._loading) {
            return html`<uui-loader-bar></uui-loader-bar>`;
        }

        if (this._error) {
            return html`<div class="error">${this._error}</div>`;
        }

        return html`
            <uui-select
                label="Connection type"
                .options=${this.#buildOptions()}
                ?disabled=${this.readonly}
                @change=${this.#onChange}
            ></uui-select>
        `;
    }

    static styles = [
        css`
            :host {
                display: block;
            }

            uui-select {
                width: 100%;
            }

            .error {
                color: var(--uui-color-danger);
            }
        `,
    ];
}

customElements.define("community-connection-type-picker", CommunityConnectionTypePickerElement);

export default CommunityConnectionTypePickerElement;
