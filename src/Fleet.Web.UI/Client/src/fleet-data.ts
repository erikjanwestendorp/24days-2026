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
}

export interface FleetData {
  summary: FleetSummary;
  vehicles: FleetVehicle[];
}

/** Returns the page's dashboard data, or null when the page has none or it cannot be read. */
export function readFleetData(root: ParentNode = document): FleetData | null {
  const element = root.querySelector<HTMLScriptElement>('script#fleet-data[type="application/json"]');
  if (!element?.textContent) {
    return null;
  }

  try {
    const data = JSON.parse(element.textContent) as Partial<FleetData>;
    return data.summary && Array.isArray(data.vehicles) ? (data as FleetData) : null;
  } catch {
    return null;
  }
}
