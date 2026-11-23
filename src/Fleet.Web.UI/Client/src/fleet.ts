/**
 * Entry point of the Fleet dashboard, loaded by the Fleet template through <vite-entry>.
 *
 * The page is fully usable without JavaScript; everything here is progressive enhancement:
 * - the interactive map (<fleet-map>), placed by the server between the summary and the vehicle cards;
 * - "Show on map" on each vehicle card, and highlighting the card of a marker chosen on the map;
 * - the filters (all, charging, low battery) and the count-up of the summary numbers.
 */
import './styles/fleet-map.css';
import './styles/dashboard.css';
import './components/fleet-map.ts';
import { countUp } from './dashboard/count-up.ts';
import { connectFilters } from './dashboard/filter-controller.ts';
import { readFleetData } from './fleet-data.ts';

const data = readFleetData();

// Lets CSS tell an enhanced page apart from the server-rendered one.
document.documentElement.classList.add('fleet-js');

countUp();

const map = document.querySelector('fleet-map');
if (data && map) {
  map.vehicles = data.vehicles;
  connectCardsToMap(map);
}
if (data) {
  connectFilters({ vehicles: data.vehicles, map });
}

function connectCardsToMap(fleetMap: HTMLElementTagNameMap['fleet-map']) {
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const scrollBehavior = (): ScrollBehavior => (reducedMotion.matches ? 'auto' : 'smooth');
  const cards = () => document.querySelectorAll<HTMLElement>('.vehicle-card[data-vehicle-id]');

  // Card → map. The buttons are rendered hidden by the server, because they only work with JavaScript.
  for (const button of document.querySelectorAll<HTMLButtonElement>('[data-show-on-map]')) {
    const id = button.closest<HTMLElement>('[data-vehicle-id]')?.dataset.vehicleId;
    if (!id) {
      continue;
    }

    button.hidden = false;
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
