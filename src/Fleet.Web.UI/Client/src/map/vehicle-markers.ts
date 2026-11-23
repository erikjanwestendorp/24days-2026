/**
 * Pure helpers for the vehicle markers on the map: no DOM or MapLibre, so they can be tested with `node --test`.
 */
import type { FleetVehicle } from '../fleet-data.ts';

/** A vehicle that has coordinates. */
export type LocatedVehicle = FleetVehicle & { latitude: number; longitude: number };

/** [[west, south], [east, north]], the shape MapLibre's fitBounds takes. */
export type Bounds = [[number, number], [number, number]];

/** Below this state of charge (%) a marker shows a warning. Matches the server's default. */
export const LowBatteryThresholdInPercent = 20;

export function hasLocation(vehicle: FleetVehicle): vehicle is LocatedVehicle {
  return isCoordinate(vehicle.latitude, 90) && isCoordinate(vehicle.longitude, 180);
}

/** The bounding box around all vehicles with a location, or null when there are none. */
export function getBounds(vehicles: readonly FleetVehicle[]): Bounds | null {
  const located = vehicles.filter(hasLocation);
  if (located.length === 0) {
    return null;
  }

  const longitudes = located.map((v) => v.longitude);
  const latitudes = located.map((v) => v.latitude);
  return [
    [Math.min(...longitudes), Math.min(...latitudes)],
    [Math.max(...longitudes), Math.max(...latitudes)],
  ];
}

/** State of charge as a whole percentage between 0 and 100, or null when unknown. */
export function normalizeStateOfCharge(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? Math.round(Math.min(100, Math.max(0, value))) : null;
}

/**
 * Ring colour for a state of charge: from red (0 %) via orange to green (100 %), or grey when unknown.
 * Saturation and lightness are fixed, dark enough for white text and for contrast on a light map.
 */
export function getBatteryColor(stateOfCharge: number | null): string {
  if (stateOfCharge === null) {
    return 'hsl(210 8% 55%)';
  }

  const hue = Math.round(stateOfCharge * 1.2); // 0 = red, 30 = orange, 120 = green
  return `hsl(${hue} 75% 38%)`;
}

export function isLowBattery(stateOfCharge: number | null): boolean {
  return stateOfCharge !== null && stateOfCharge < LowBatteryThresholdInPercent;
}

/** Accessible name of a marker button, e.g. "Enyaq, AB-123-C: 66 % battery, charging". */
export function getMarkerLabel(vehicle: FleetVehicle): string {
  const stateOfCharge = normalizeStateOfCharge(vehicle.stateOfChargeInPercent);
  const parts = [stateOfCharge === null ? 'battery level unknown' : `${stateOfCharge} % battery`];
  if (isLowBattery(stateOfCharge)) {
    parts.push('low');
  }
  if (vehicle.isCharging) {
    parts.push('charging');
  }

  const name = vehicle.licensePlate ? `${vehicle.name}, ${vehicle.licensePlate}` : vehicle.name;
  return `${name}: ${parts.join(', ')}`;
}

function isCoordinate(value: unknown, limit: number): value is number {
  return typeof value === 'number' && Number.isFinite(value) && Math.abs(value) <= limit;
}
