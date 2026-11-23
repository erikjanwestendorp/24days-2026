import { strict as assert } from 'node:assert';
import { describe, it } from 'node:test';
import type { FleetData, FleetVehicle } from '../fleet-data.ts';
import { parseFleetData } from '../fleet-data.ts';
import { getChanges } from './changes.ts';
import { formatRelativeTime } from './relative-time.ts';

const vehicle = (id: string, overrides: Partial<FleetVehicle> = {}): FleetVehicle => ({
  id,
  name: `Car ${id}`,
  batteryLevel: 'high',
  isCharging: false,
  text: { stateOfCharge: '66 %', range: 'Unknown', status: 'Unknown', location: 'Unknown' },
  ...overrides,
});

const data = (vehicles: FleetVehicle[], chargingCount = 0): FleetData => ({
  summary: { vehicleCount: vehicles.length, chargingCount, lowBatteryCount: 0, totalRemainingRangeInKm: 0 },
  vehicles,
});

describe('getChanges', () => {
  it('finds nothing when the data is the same', () => {
    const changes = getChanges(data([vehicle('a'), vehicle('b')]), data([vehicle('a'), vehicle('b')]));
    assert.deepEqual(changes, { hasChanges: false, changedIds: [], vehicleSetChanged: false });
  });

  it('finds the vehicles that changed', () => {
    const changes = getChanges(
      data([vehicle('a'), vehicle('b')]),
      data([vehicle('a', { stateOfChargeInPercent: 70 }), vehicle('b')]));
    assert.deepEqual(changes, { hasChanges: true, changedIds: ['a'], vehicleSetChanged: false });
  });

  it('notices added and removed vehicles', () => {
    assert.equal(getChanges(data([vehicle('a')]), data([vehicle('a'), vehicle('b')])).vehicleSetChanged, true);
    assert.equal(getChanges(data([vehicle('a'), vehicle('b')]), data([vehicle('a')])).vehicleSetChanged, true);
    assert.equal(getChanges(data([vehicle('a')]), data([vehicle('b')])).vehicleSetChanged, true);
  });

  it('notices a changed summary', () => {
    assert.equal(getChanges(data([vehicle('a')], 0), data([vehicle('a')], 1)).hasChanges, true);
  });
});

describe('parseFleetData', () => {
  it('accepts dashboard data and rejects anything else', () => {
    assert.notEqual(parseFleetData(JSON.stringify(data([vehicle('a')]))), null);
    assert.equal(parseFleetData('{"title":"Not found"}'), null);
    assert.equal(parseFleetData('<html>'), null);
  });
});

describe('formatRelativeTime', () => {
  const now = new Date('2026-11-24T10:00:00Z');
  const ago = (seconds: number) => new Date(now.getTime() - seconds * 1000);

  it('says how long ago', () => {
    assert.equal(formatRelativeTime(ago(10), now), 'just now');
    assert.equal(formatRelativeTime(ago(60), now), '1 minute ago');
    assert.equal(formatRelativeTime(ago(5 * 60), now), '5 minutes ago');
    assert.equal(formatRelativeTime(ago(3 * 3600), now), '3 hours ago');
    assert.equal(formatRelativeTime(ago(26 * 3600), now), 'yesterday');
  });

  it('treats a slightly future time (clock skew) as now', () => {
    assert.equal(formatRelativeTime(new Date(now.getTime() + 20_000), now), 'just now');
  });
});
