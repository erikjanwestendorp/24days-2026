/**
 * Reads the dashboard data that the Fleet page renders as a JSON island
 * (<script type="application/json" id="fleet-data">), see FleetDashboardJson in Fleet.Web.Website.
 * Keep these types in step with that serializer. Unknown values are left out, so every
 * value field is optional.
 */

export type BatteryLevel = 'unknown' | 'low' | 'medium' | 'high';

export interface FleetSummary {
  vehicleCount: number;
  chargingCount: number;
  lowBatteryCount: number;
  averageStateOfChargeInPercent?: number;
  totalRemainingRangeInKm: number;
  lastReportedAt?: string;
  /** lastReportedAt as display text, e.g. "24 Nov, 09:30". */
  lastReportedAtText?: string;
}

/** Display text of a vehicle card, formatted by the server (VehicleCardText). */
export interface FleetVehicleText {
  stateOfCharge: string;
  range: string;
  status: string;
  chargingDetails?: string;
  location: string;
  mileage?: string;
  reportedAt?: string;
}

export interface FleetVehicle {
  id: string;
  name: string;
  licensePlate?: string;
  brand?: string;
  stateOfChargeInPercent?: number;
  batteryLevel: BatteryLevel;
  remainingRangeInKm?: number;
  chargingState?: string;
  chargingStateLabel?: string;
  isCharging: boolean;
  chargePowerInKw?: number;
  remainingTimeToFullyChargedInMinutes?: number;
  latitude?: number;
  longitude?: number;
  formattedAddress?: string;
  /** ISO 8601 with offset. */
  reportedAt?: string;
  text: FleetVehicleText;
}

export interface FleetData {
  summary: FleetSummary;
  vehicles: FleetVehicle[];
}

const DataSelector = 'script#fleet-data[type="application/json"]';

/** URL of the live refresh endpoint for this page's data, or null when the page has none. */
export function getFleetEndpoint(root: ParentNode = document): string | null {
  return root.querySelector<HTMLScriptElement>(DataSelector)?.dataset.endpoint || null;
}

/** Parses dashboard data (the JSON island or an endpoint response); null when it is not dashboard data. */
export function parseFleetData(json: string): FleetData | null {
  try {
    const data = JSON.parse(json) as Partial<FleetData>;
    return data.summary && Array.isArray(data.vehicles) ? (data as FleetData) : null;
  } catch {
    return null;
  }
}

/** Returns the page's dashboard data, or null when the page has none or it cannot be read. */
export function readFleetData(root: ParentNode = document): FleetData | null {
  const element = root.querySelector<HTMLScriptElement>(DataSelector);
  return element?.textContent ? parseFleetData(element.textContent) : null;
}
