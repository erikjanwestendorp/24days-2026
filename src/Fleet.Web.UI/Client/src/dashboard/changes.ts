/**
 * Compares two versions of the dashboard data. Pure functions, tested with `node --test`.
 */
import type { FleetData, FleetVehicle } from '../fleet-data.ts';

export interface FleetChanges {
  /** Anything differs, including the summary. */
  hasChanges: boolean;
  /** Vehicles that exist in both versions but changed. */
  changedIds: string[];
  /** Vehicles were added or removed: the page needs a reload to show their cards. */
  vehicleSetChanged: boolean;
}

export function getChanges(previous: FleetData, next: FleetData): FleetChanges {
  const before = new Map(previous.vehicles.map((v) => [v.id, fingerprint(v)]));
  const after = new Map(next.vehicles.map((v) => [v.id, fingerprint(v)]));

  const vehicleSetChanged = before.size !== after.size || [...after.keys()].some((id) => !before.has(id));
  const changedIds = [...after].filter(([id, value]) => before.has(id) && before.get(id) !== value).map(([id]) => id);
  const summaryChanged = JSON.stringify(previous.summary) !== JSON.stringify(next.summary);

  return { hasChanges: vehicleSetChanged || changedIds.length > 0 || summaryChanged, changedIds, vehicleSetChanged };
}

function fingerprint(vehicle: FleetVehicle): string {
  return JSON.stringify(vehicle);
}
