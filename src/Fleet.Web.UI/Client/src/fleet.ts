/**
 * Entry point of the Fleet dashboard, loaded by the Fleet template through <vite-entry>.
 *
 * The page is fully usable without JavaScript; everything here is progressive enhancement:
 * - the interactive map (<fleet-map>), placed by the server between the summary and the vehicle cards;
 * - "Show on map" on each vehicle card, and highlighting the card of a marker chosen on the map;
 * - the filters (all, charging, low battery) and the count-up of the summary numbers;
 * - live refresh: new data every minute while the tab is visible, and "5 minutes ago" that keeps ticking.
 */
import './styles/fleet-map.css';
import './styles/dashboard.css';
import './components/fleet-map.ts';
import { updateCard, updateSummary } from './dashboard/card-updater.ts';
import { getChanges } from './dashboard/changes.ts';
import { countUp } from './dashboard/count-up.ts';
import { connectFilters } from './dashboard/filter-controller.ts';
import { startLiveRefresh } from './dashboard/live-refresh.ts';
import { startRelativeTimes } from './dashboard/relative-time.ts';
import { getFleetEndpoint, readFleetData, type FleetData, type FleetVehicle } from './fleet-data.ts';
import { hasLocation } from './map/vehicle-markers.ts';

let data = readFleetData();

// Lets CSS tell an enhanced page apart from the server-rendered one.
document.documentElement.classList.add('fleet-js');

countUp();
startRelativeTimes();

const map = document.querySelector('fleet-map');
if (data && map) {
  map.vehicles = data.vehicles;
  connectCardsToMap(map, data.vehicles);
}

const filters = data ? connectFilters({ vehicles: data.vehicles, map }) : null;

const endpoint = getFleetEndpoint();
if (data && endpoint) {
  startLiveRefresh({
    endpoint,
    onData: applyLiveData,
    // The session ended (or the account lost access): the data on screen is no longer kept up to date.
    onAccessLost: () => showReloadNotice('You have been signed out, so the data is no longer updated. Reload to sign in again.'),
  });
}

function applyLiveData(next: FleetData) {
  if (!data) {
    return;
  }

  const changes = getChanges(data, next);
  if (!changes.hasChanges) {
    return;
  }

  data = next;
  updateSummary(next.summary);
  for (const vehicle of next.vehicles) {
    const card = document.querySelector<HTMLElement>(`.vehicle-card[data-vehicle-id="${CSS.escape(vehicle.id)}"]`);
    if (card) {
      updateCard(card, vehicle, { highlight: changes.changedIds.includes(vehicle.id) });
    }
  }
  if (map) {
    map.vehicles = next.vehicles;
  }
  filters?.setVehicles(next.vehicles);

  if (changes.vehicleSetChanged) {
    showReloadNotice('Cars were added to or removed from the fleet.');
  }
}

/**
 * A notice with a Reload button. Used when cars were added or removed (their cards come from the server, so a
 * reload instead of guessing the markup), and when the live refresh lost access.
 */
function showReloadNotice(message: string) {
  const existing = document.querySelector('[data-fleet-reload-notice] span');
  if (existing) {
    existing.textContent = message;
    return;
  }

  const notice = document.createElement('div');
  notice.className = 'fleet-notice';
  notice.setAttribute('role', 'status');
  notice.dataset.fleetReloadNotice = '';

  const text = document.createElement('span');
  text.textContent = message;
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'fleet-notice__button';
  button.textContent = 'Reload';
  button.addEventListener('click', () => location.reload());

  notice.append(text, button);
  document.querySelector('.fleet-vehicles')?.prepend(notice);
}

function connectCardsToMap(fleetMap: HTMLElementTagNameMap['fleet-map'], vehicles: readonly FleetVehicle[]) {
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const scrollBehavior = (): ScrollBehavior => (reducedMotion.matches ? 'auto' : 'smooth');
  const cards = () => document.querySelectorAll<HTMLElement>('.vehicle-card[data-vehicle-id]');
  const located = new Set(vehicles.filter(hasLocation).map((v) => v.id));

  // Card → map. The buttons are rendered hidden by the server, because they only work with JavaScript;
  // they are shown for cars with a location (the live refresh keeps that up to date).
  for (const button of document.querySelectorAll<HTMLButtonElement>('[data-show-on-map]')) {
    const id = button.closest<HTMLElement>('[data-vehicle-id]')?.dataset.vehicleId;
    if (!id) {
      continue;
    }

    button.hidden = !located.has(id);
    button.addEventListener('click', () => {
      if (fleetMap.focusVehicle(id)) {
        highlightCard(id);
        fleetMap.scrollIntoView({ block: 'nearest', behavior: scrollBehavior() });
      }
    });
  }

  // Map → card.
  fleetMap.addEventListener('fleet-vehicle-selected', (event) => {
    const card = highlightCard(event.detail.id);
    card?.scrollIntoView({ block: 'nearest', behavior: scrollBehavior() });
  });

  function highlightCard(id: string): HTMLElement | undefined {
    let selected: HTMLElement | undefined;
    for (const card of cards()) {
      const isSelected = card.dataset.vehicleId === id;
      card.classList.toggle('vehicle-card--selected', isSelected);
      if (isSelected) {
        selected = card;
      }
    }
    return selected;
  }
}
