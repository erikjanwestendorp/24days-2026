import { strict as assert } from 'node:assert';
import { describe, it } from 'node:test';
import type { FleetVehicle } from '../fleet-data.ts';
import {
  getBatteryColor,
  getBounds,
  getMarkerLabel,
  hasLocation,
  isLowBattery,
  normalizeStateOfCharge,
} from './vehicle-markers.ts';

const vehicle = (overrides: Partial<FleetVehicle> = {}): FleetVehicle => ({
  id: '1',
  name: 'Enyaq',
  batteryLevel: 'high',
  isCharging: false,
  text: { stateOfCharge: 'Battery level unknown', range: 'Unknown', status: 'Unknown', location: 'Unknown' },
  ...overrides,
});

describe('hasLocation', () => {
  it('needs both coordinates within range', () => {
    assert.equal(hasLocation(vehicle({ latitude: 52.09, longitude: 5.12 })), true);
    assert.equal(hasLocation(vehicle({ latitude: 0, longitude: 0 })), true);
    assert.equal(hasLocation(vehicle({ latitude: 52.09 })), false);
    assert.equal(hasLocation(vehicle({ latitude: 91, longitude: 5 })), false);
    assert.equal(hasLocation(vehicle({ latitude: Number.NaN, longitude: 5 })), false);
  });
});

describe('getBounds', () => {
  it('returns the box around all located vehicles', () => {
    const bounds = getBounds([
      vehicle({ latitude: 52.09, longitude: 5.12 }),
      vehicle({ latitude: 51.44, longitude: 5.48 }),
      vehicle({ name: 'No location' }),
    ]);

    assert.deepEqual(bounds, [[5.12, 51.44], [5.48, 52.09]]);
  });

  it('returns a point box for a single vehicle', () => {
    assert.deepEqual(getBounds([vehicle({ latitude: 52.09, longitude: 5.12 })]), [[5.12, 52.09], [5.12, 52.09]]);
  });

  it('returns null without locations', () => {
    assert.equal(getBounds([vehicle()]), null);
    assert.equal(getBounds([]), null);
  });
});

describe('normalizeStateOfCharge', () => {
  it('rounds and clamps, and treats anything else as unknown', () => {
    assert.equal(normalizeStateOfCharge(66.4), 66);
    assert.equal(normalizeStateOfCharge(-5), 0);
    assert.equal(normalizeStateOfCharge(140), 100);
    assert.equal(normalizeStateOfCharge(undefined), null);
    assert.equal(normalizeStateOfCharge('66'), null);
  });
});

describe('getBatteryColor', () => {
  it('goes from red via orange to green, and grey when unknown', () => {
    assert.equal(getBatteryColor(0), 'hsl(0 75% 38%)');
    assert.equal(getBatteryColor(25), 'hsl(30 75% 38%)');
    assert.equal(getBatteryColor(100), 'hsl(120 75% 38%)');
    assert.equal(getBatteryColor(null), 'hsl(210 8% 55%)');
  });
});

describe('isLowBattery', () => {
  it('follows the battery level from the server', () => {
    assert.equal(isLowBattery(vehicle({ batteryLevel: 'low', stateOfChargeInPercent: 19 })), true);
    assert.equal(isLowBattery(vehicle({ batteryLevel: 'medium', stateOfChargeInPercent: 20 })), false);
    assert.equal(isLowBattery(vehicle({ batteryLevel: 'unknown' })), false);
  });
});

describe('getMarkerLabel', () => {
  it('names the car and describes the battery as text', () => {
    assert.equal(
      getMarkerLabel(vehicle({ licensePlate: 'AB-123-C', stateOfChargeInPercent: 66, isCharging: true })),
      'Enyaq, AB-123-C: 66 % battery, charging');
    assert.equal(getMarkerLabel(vehicle({ stateOfChargeInPercent: 12, batteryLevel: 'low' })), 'Enyaq: 12 % battery, low');
    assert.equal(getMarkerLabel(vehicle()), 'Enyaq: battery level unknown');
  });
});
