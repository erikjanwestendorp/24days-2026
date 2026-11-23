import { LitElement, html, nothing, type PropertyValues } from 'lit';
import type { Map as MapLibreMap, Marker, Popup } from 'maplibre-gl';
import type { FleetVehicle } from '../fleet-data.ts';
import {
  getBatteryColor,
  getBounds,
  getMarkerLabel,
  hasLocation,
  isLowBattery,
  normalizeStateOfCharge,
  type LocatedVehicle,
} from '../map/vehicle-markers.ts';

type MapLibre = typeof import('maplibre-gl');

interface VehicleMarker {
  vehicle: LocatedVehicle;
  marker: Marker;
  element: HTMLButtonElement;
}

/** Fired when a marker is chosen on the map; `detail.id` is the vehicle's ID. */
export type VehicleSelectedEvent = CustomEvent<{ id: string }>;

/**
 * Map of the fleet: one marker per vehicle with a battery ring (red → orange → green), a pulse while
 * charging and a warning below 20 %. Uses MapLibre GL with OpenFreeMap tiles; MapLibre is loaded on
 * demand, so the rest of the page does not wait for it.
 *
 * Renders into the light DOM, so MapLibre's stylesheet and the site's styles apply.
 *
 * Reactive properties are declared with `static properties` instead of decorators: browsers do not
 * support decorators natively yet, and this way the output needs no decorator transform.
 *
 * @fires fleet-vehicle-selected - a marker was chosen.
 */
export class FleetMap extends LitElement {
  static override properties = {
    vehicles: { attribute: false },
    styleUrl: { attribute: 'style-url' },
    status: { state: true },
  };

  /** The vehicles to show; vehicles without coordinates are skipped. */
  declare vehicles: FleetVehicle[];

  /** MapLibre style. Light and neutral by default (OpenFreeMap Positron). */
  declare styleUrl: string;

  declare private status: 'loading' | 'ready' | 'error';

  #maplibre?: MapLibre;
  #map?: MapLibreMap;
  #popup?: Popup;
  #markers = new Map<string, VehicleMarker>();
  #selectedId: string | null = null;
  #visibleIds: ReadonlySet<string> | null = null;

  constructor() {
    super();
    this.vehicles = [];
    this.styleUrl = 'https://tiles.openfreemap.org/styles/positron';
    this.status = 'loading';
  }

  protected override createRenderRoot() {
    return this;
  }

  override connectedCallback() {
    super.connectedCallback();
    this.setAttribute('role', 'region');
    if (!this.hasAttribute('aria-label')) {
      this.setAttribute('aria-label', 'Map of the vehicles');
    }
  }

  override disconnectedCallback() {
    super.disconnectedCallback();
    this.#map?.remove();
    this.#map = undefined;
    this.#markers.clear();
  }

  protected override render() {
    return html`
      <div class="fleet-map__canvas"></div>
      ${this.status === 'error'
        ? html`<p class="fleet-map__message">The map could not be loaded. The vehicle list below has all the information.</p>`
        : nothing}
    `;
  }

  protected override async firstUpdated() {
    const bounds = getBounds(this.vehicles);
    if (!bounds) {
      this.hidden = true; // No locations: the vehicle list is enough.
      return;
    }

    try {
      const [maplibre, { default: workerUrl }] = await Promise.all([
        import('maplibre-gl'),
        // MapLibre 6 looks for its worker next to its own file, which a bundler renames. Vite emits the
        // (self-contained) worker as a hashed asset instead, and MapLibre is told where it is.
        import('maplibre-gl/dist/maplibre-gl-worker.mjs?url'),
        import('maplibre-gl/dist/maplibre-gl.css'),
      ]);
      maplibre.setWorkerUrl(workerUrl);
      this.#maplibre = maplibre;

      const map = new maplibre.Map({
        container: this.querySelector<HTMLElement>('.fleet-map__canvas')!,
        style: this.styleUrl,
        // Start on the filtered vehicles when a filter was already set (e.g. ?filter=charging).
        bounds: getBounds(this.vehicles.filter((v) => this.#isVisible(v.id))) ?? bounds,
        fitBoundsOptions: { padding: 56, maxZoom: 14 },
        // One finger scrolls the page on touch screens; the map needs two (or Ctrl + scroll).
        cooperativeGestures: true,
        dragRotate: false,
        touchPitch: false,
        pitchWithRotate: false,
      });
      map.touchZoomRotate.disableRotation();
      map.addControl(new maplibre.NavigationControl({ showCompass: false }), 'top-right');
      map.once('error', () => {
        if (this.status === 'loading') {
          this.status = 'error';
        }
      });
      map.once('load', () => {
        this.status = 'ready';
      });
      this.#map = map;
      this.#syncMarkers();
    } catch (error) {
      // No WebGL, or the bundle or style could not be loaded.
      console.warn('[Fleet] The map could not be loaded', error);
      this.status = 'error';
    }
  }

  protected override updated(changed: PropertyValues<this>) {
    if (changed.has('vehicles') && this.#map) {
      this.#syncMarkers();
    }
  }

  /** Moves the map to a vehicle and selects it. Returns false when the vehicle has no marker. */
  focusVehicle(id: string): boolean {
    const entry = this.#markers.get(id);
    if (!entry || !this.#map) {
      return false;
    }

    // flyTo honours prefers-reduced-motion (it jumps instead).
    this.#map.flyTo({ center: [entry.vehicle.longitude, entry.vehicle.latitude], zoom: Math.max(this.#map.getZoom(), 14) });
    this.#select(id, { notify: false });
    return true;
  }

  /**
   * Shows only the markers of these vehicles (null: all) and fits the map to them; used by the filters.
   * A selected vehicle that is filtered out is deselected.
   * @param options.fit fit the map to the visible markers (default); the live refresh passes false.
   */
  showOnly(ids: ReadonlySet<string> | null, { fit = true }: { fit?: boolean } = {}): void {
    this.#visibleIds = ids;
    for (const [id, entry] of this.#markers) {
      entry.element.classList.toggle('fleet-marker--hidden', !this.#isVisible(id));
    }

    if (this.#selectedId && !this.#isVisible(this.#selectedId)) {
      this.#selectedId = null;
      this.#popup?.remove();
    }

    if (!fit) {
      return;
    }

    const bounds = getBounds([...this.#markers.values()].filter((e) => this.#isVisible(e.vehicle.id)).map((e) => e.vehicle));
    if (bounds && this.#map) {
      // Camera animations honour prefers-reduced-motion.
      this.#map.fitBounds(bounds, { padding: 56, maxZoom: 14 });
    }
  }

  #isVisible(id: string): boolean {
    return this.#visibleIds === null || this.#visibleIds.has(id);
  }

  #syncMarkers() {
    const maplibre = this.#maplibre;
    const map = this.#map;
    if (!maplibre || !map) {
      return;
    }

    const located = this.vehicles.filter(hasLocation);
    const ids = new Set(located.map((v) => v.id));

    for (const [id, entry] of this.#markers) {
      if (!ids.has(id)) {
        entry.marker.remove();
        this.#markers.delete(id);
      }
    }

    for (const vehicle of located) {
      const existing = this.#markers.get(vehicle.id);
      if (existing) {
        existing.vehicle = vehicle;
        existing.marker.setLngLat([vehicle.longitude, vehicle.latitude]);
        this.#renderMarker(existing.element, vehicle);
        continue;
      }

      const element = document.createElement('button');
      element.type = 'button';
      element.addEventListener('click', (event) => {
        event.stopPropagation();
        this.#select(vehicle.id, { notify: true });
      });
      this.#renderMarker(element, vehicle);

      const marker = new maplibre.Marker({ element, anchor: 'center' })
        .setLngLat([vehicle.longitude, vehicle.latitude])
        .addTo(map);
      this.#markers.set(vehicle.id, { vehicle, marker, element });
    }

    if (this.#selectedId && !ids.has(this.#selectedId)) {
      this.#selectedId = null;
      this.#popup?.remove();
    }
  }

  #renderMarker(element: HTMLButtonElement, vehicle: FleetVehicle) {
    const stateOfCharge = normalizeStateOfCharge(vehicle.stateOfChargeInPercent);

    // classList, not className: MapLibre adds its own classes to the element once it is a marker.
    element.classList.add('fleet-marker');
    element.classList.toggle('fleet-marker--charging', vehicle.isCharging);
    element.classList.toggle('fleet-marker--low', isLowBattery(vehicle));
    element.classList.toggle('fleet-marker--hidden', !this.#isVisible(vehicle.id));
    element.classList.toggle('fleet-marker--selected', vehicle.id === this.#selectedId);
    element.style.setProperty('--fleet-marker-color', getBatteryColor(stateOfCharge));
    element.setAttribute('aria-label', getMarkerLabel(vehicle));
    element.setAttribute('aria-pressed', String(vehicle.id === this.#selectedId));

    // Only numbers and fixed markup go into the SVG; names are set as attributes or text above.
    element.innerHTML = `
      <svg class="fleet-marker__ring" viewBox="0 0 40 40" aria-hidden="true" focusable="false">
        <circle class="fleet-marker__track" cx="20" cy="20" r="16" />
        <circle class="fleet-marker__value" cx="20" cy="20" r="16" pathLength="100"
                stroke-dasharray="${stateOfCharge ?? 0} 100" transform="rotate(-90 20 20)" />
        <text class="fleet-marker__text" x="20" y="20">${stateOfCharge ?? '?'}</text>
      </svg>`;
  }

  #select(id: string, { notify }: { notify: boolean }) {
    const entry = this.#markers.get(id);
    if (!entry || !this.#maplibre || !this.#map) {
      return;
    }

    this.#selectedId = id;
    for (const [markerId, other] of this.#markers) {
      other.element.classList.toggle('fleet-marker--selected', markerId === id);
      other.element.setAttribute('aria-pressed', String(markerId === id));
    }

    this.#popup?.remove();
    this.#popup = new this.#maplibre.Popup({ offset: 24, closeButton: true, maxWidth: '260px' })
      .setLngLat([entry.vehicle.longitude, entry.vehicle.latitude])
      .setDOMContent(this.#createPopupContent(entry.vehicle))
      .addTo(this.#map);

    if (notify) {
      this.dispatchEvent(new CustomEvent('fleet-vehicle-selected', { detail: { id }, bubbles: true, composed: true }));
    }
  }

  #createPopupContent(vehicle: FleetVehicle): HTMLElement {
    const stateOfCharge = normalizeStateOfCharge(vehicle.stateOfChargeInPercent);
    const container = document.createElement('div');
    container.className = 'fleet-popup';

    const title = document.createElement('strong');
    title.className = 'fleet-popup__name';
    title.textContent = vehicle.name;
    container.append(title);

    const battery = document.createElement('p');
    battery.className = 'fleet-popup__battery';
    battery.textContent = [
      stateOfCharge === null ? 'Battery level unknown' : `${stateOfCharge} %`,
      vehicle.remainingRangeInKm !== undefined ? `${vehicle.remainingRangeInKm.toLocaleString()} km` : null,
      vehicle.chargingStateLabel ?? null,
    ].filter(Boolean).join(' · ');
    container.append(battery);

    if (vehicle.formattedAddress) {
      const address = document.createElement('p');
      address.className = 'fleet-popup__address';
      address.textContent = vehicle.formattedAddress;
      container.append(address);
    }

    return container;
  }
}

customElements.define('fleet-map', FleetMap);

declare global {
  interface HTMLElementTagNameMap {
    'fleet-map': FleetMap;
  }

  interface HTMLElementEventMap {
    'fleet-vehicle-selected': VehicleSelectedEvent;
  }
}
