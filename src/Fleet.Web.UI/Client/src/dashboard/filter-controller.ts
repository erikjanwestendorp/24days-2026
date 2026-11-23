/**
 * Wires the server-rendered filter radios to the vehicle cards and the map.
 * - Shows the filter group (hidden without JavaScript) and restores the filter from the URL (?filter=charging).
 * - Hides the cards and markers that do not match, and fits the map to the rest.
 * - Announces the result in a live region, and animates the change with the View Transitions API
 *   where available, unless the visitor prefers reduced motion.
 */
import type { FleetVehicle } from '../fleet-data.ts';
import { describeResult, FilterParameter, getVisibleIds, parseFilter, type FleetFilter } from './filters.ts';

interface FilterControllerOptions {
  vehicles: readonly FleetVehicle[];
  map: HTMLElementTagNameMap['fleet-map'] | null;
}

export function connectFilters({ vehicles, map }: FilterControllerOptions): void {
  const fieldset = document.querySelector<HTMLFieldSetElement>('[data-fleet-filters]');
  if (!fieldset) {
    return;
  }

  const status = document.querySelector<HTMLElement>('[data-fleet-filter-status]');
  const noMatch = document.querySelector<HTMLElement>('[data-fleet-no-match]');
  const items = [...document.querySelectorAll<HTMLElement>('[data-vehicle-item]')];
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

  // Every card needs its own view-transition-name to move smoothly between positions.
  for (const item of items) {
    item.style.setProperty('view-transition-name', `vehicle-${item.dataset.vehicleItem}`);
  }

  const apply = (filter: FleetFilter, { announce }: { announce: boolean }) => {
    const visible = getVisibleIds(vehicles, filter);
    for (const item of items) {
      item.hidden = !visible.has(item.dataset.vehicleItem ?? '');
    }
    if (noMatch) {
      noMatch.hidden = visible.size > 0;
    }
    map?.showOnly(filter === 'all' ? null : visible);
    if (announce && status) {
      status.textContent = describeResult(visible.size, vehicles.length, filter);
    }
  };

  const initial = parseFilter(new URL(location.href).searchParams.get(FilterParameter));
  const radio = fieldset.querySelector<HTMLInputElement>(`input[name="fleet-filter"][value="${initial}"]`);
  if (radio) {
    radio.checked = true;
  }
  apply(initial, { announce: false });
  fieldset.hidden = false;

  fieldset.addEventListener('change', (event) => {
    const input = event.target as HTMLInputElement;
    if (input.name !== 'fleet-filter') {
      return;
    }

    const filter = parseFilter(input.value);
    const url = new URL(location.href);
    if (filter === 'all') {
      url.searchParams.delete(FilterParameter);
    } else {
      url.searchParams.set(FilterParameter, filter);
    }
    history.replaceState(history.state, '', url);

    if (document.startViewTransition && !reducedMotion.matches) {
      document.startViewTransition(() => apply(filter, { announce: true }));
    } else {
      apply(filter, { announce: true });
    }
  });
}
