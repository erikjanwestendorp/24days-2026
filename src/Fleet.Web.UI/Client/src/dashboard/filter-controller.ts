/**
 * Wires the server-rendered filter radios to the vehicle cards and the map.
 * - Shows the filter group (hidden without JavaScript) and restores the filter from the URL (?filter=charging).
 * - Hides the cards and markers that do not match, and fits the map to the rest.
 * - Announces the result in a live region, and animates the change with the View Transitions API
 *   where available, unless the visitor prefers reduced motion.
 * - Takes new data from the live refresh: the counts and the visible cards follow, the map is not moved.
 */
import type { FleetVehicle } from '../fleet-data.ts';
import { describeResult, FilterParameter, FleetFilters, getVisibleIds, parseFilter, type FleetFilter } from './filters.ts';

interface FilterControllerOptions {
  vehicles: readonly FleetVehicle[];
  map: HTMLElementTagNameMap['fleet-map'] | null;
}

export interface FilterController {
  /** New data from the live refresh. */
  setVehicles(vehicles: readonly FleetVehicle[]): void;
}

export function connectFilters({ vehicles, map }: FilterControllerOptions): FilterController | null {
  const fieldset = document.querySelector<HTMLFieldSetElement>('[data-fleet-filters]');
  if (!fieldset) {
    return null;
  }

  const status = document.querySelector<HTMLElement>('[data-fleet-filter-status]');
  const noMatch = document.querySelector<HTMLElement>('[data-fleet-no-match]');
  const items = [...document.querySelectorAll<HTMLElement>('[data-vehicle-item]')];
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  let current: FleetFilter = parseFilter(new URL(location.href).searchParams.get(FilterParameter));
  let data = vehicles;

  // Every card needs its own view-transition-name to move smoothly between positions.
  for (const item of items) {
    item.style.setProperty('view-transition-name', `vehicle-${item.dataset.vehicleItem}`);
  }

  const apply = ({ announce, fitMap }: { announce: boolean; fitMap: boolean }) => {
    const visible = getVisibleIds(data, current);
    for (const item of items) {
      item.hidden = !visible.has(item.dataset.vehicleItem ?? '');
    }
    if (noMatch) {
      noMatch.hidden = visible.size > 0;
    }
    map?.showOnly(current === 'all' ? null : visible, { fit: fitMap });
    if (announce && status) {
      status.textContent = describeResult(visible.size, data.length, current);
    }
  };

  const updateCounts = () => {
    for (const filter of FleetFilters) {
      const count = fieldset.querySelector<HTMLElement>(`[data-filter-count="${filter}"]`);
      if (count) {
        count.textContent = String(getVisibleIds(data, filter).size);
      }
    }
  };

  const radio = fieldset.querySelector<HTMLInputElement>(`input[name="fleet-filter"][value="${current}"]`);
  if (radio) {
    radio.checked = true;
  }
  apply({ announce: false, fitMap: true });
  fieldset.hidden = false;

  fieldset.addEventListener('change', (event) => {
    const input = event.target as HTMLInputElement;
    if (input.name !== 'fleet-filter') {
      return;
    }

    current = parseFilter(input.value);
    const url = new URL(location.href);
    if (current === 'all') {
      url.searchParams.delete(FilterParameter);
    } else {
      url.searchParams.set(FilterParameter, current);
    }
    history.replaceState(history.state, '', url);

    if (document.startViewTransition && !reducedMotion.matches) {
      document.startViewTransition(() => apply({ announce: true, fitMap: true }));
    } else {
      apply({ announce: true, fitMap: true });
    }
  });

  return {
    setVehicles(next) {
      data = next;
      updateCounts();
      apply({ announce: false, fitMap: false });
    },
  };
}
