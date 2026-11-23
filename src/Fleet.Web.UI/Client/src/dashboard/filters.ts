/**
 * The vehicle filters of the dashboard. Pure functions, tested with `node --test`.
 */
import type { FleetVehicle } from '../fleet-data.ts';

export const FleetFilters = ['all', 'charging', 'low'] as const;

export type FleetFilter = (typeof FleetFilters)[number];

/** Query string parameter that keeps the filter in the URL, so a filtered view can be shared or reloaded. */
export const FilterParameter = 'filter';

/** Reads a filter from a string such as a query string value; anything unknown means "all". */
export function parseFilter(value: string | null | undefined): FleetFilter {
  return FleetFilters.find((filter) => filter === value?.trim().toLowerCase()) ?? 'all';
}

/**
 * Whether a vehicle passes a filter. "Low battery" uses the battery level the server derived from
 * its threshold, so the page, the filter and the map always agree.
 */
export function matchesFilter(vehicle: FleetVehicle, filter: FleetFilter): boolean {
  switch (filter) {
    case 'charging':
      return vehicle.isCharging;
    case 'low':
      return vehicle.batteryLevel === 'low';
    default:
      return true;
  }
}

/** IDs of the vehicles that pass the filter. */
export function getVisibleIds(vehicles: readonly FleetVehicle[], filter: FleetFilter): Set<string> {
  return new Set(vehicles.filter((vehicle) => matchesFilter(vehicle, filter)).map((vehicle) => vehicle.id));
}

/** Text for screen readers after the filter changed, e.g. "Showing 2 of 5 cars: charging". */
export function describeResult(shown: number, total: number, filter: FleetFilter): string {
  const cars = total === 1 ? 'car' : 'cars';
  const name = { all: 'all cars', charging: 'charging', low: 'low battery' }[filter];
  return filter === 'all' ? `Showing all ${total} ${cars}` : `Showing ${shown} of ${total} ${cars}: ${name}`;
}
