import { strict as assert } from 'node:assert';
import { describe, it } from 'node:test';
import type { FleetVehicle } from '../fleet-data.ts';
import { describeResult, getVisibleIds, matchesFilter, parseFilter } from './filters.ts';

const vehicle = (id: string, overrides: Partial<FleetVehicle> = {}): FleetVehicle => ({
  id,
  name: `Car ${id}`,
  batteryLevel: 'high',
  isCharging: false,
  text: { stateOfCharge: 'Battery level unknown', range: 'Unknown', status: 'Unknown', location: 'Unknown' },
  ...overrides,
});

const fleet = [
  vehicle('a', { isCharging: true, batteryLevel: 'medium' }),
  vehicle('b', { batteryLevel: 'low' }),
  vehicle('c', { batteryLevel: 'low', isCharging: true }),
  vehicle('d', { batteryLevel: 'unknown' }),
];

describe('parseFilter', () => {
  it('accepts the known filters, ignoring case and spaces', () => {
    assert.equal(parseFilter('charging'), 'charging');
    assert.equal(parseFilter(' LOW '), 'low');
    assert.equal(parseFilter('all'), 'all');
  });

  it('falls back to all', () => {
    assert.equal(parseFilter(null), 'all');
    assert.equal(parseFilter(''), 'all');
    assert.equal(parseFilter('<script>'), 'all');
  });
});

describe('matchesFilter and getVisibleIds', () => {
  it('shows every car for all', () => {
    assert.deepEqual([...getVisibleIds(fleet, 'all')], ['a', 'b', 'c', 'd']);
  });

  it('shows charging cars', () => {
    assert.deepEqual([...getVisibleIds(fleet, 'charging')], ['a', 'c']);
  });

  it('shows cars with a low battery, using the level from the server', () => {
    assert.deepEqual([...getVisibleIds(fleet, 'low')], ['b', 'c']);
    assert.equal(matchesFilter(vehicle('e', { stateOfChargeInPercent: 5, batteryLevel: 'unknown' }), 'low'), false);
  });
});

describe('describeResult', () => {
  it('tells how many cars are shown', () => {
    assert.equal(describeResult(4, 4, 'all'), 'Showing all 4 cars');
    assert.equal(describeResult(2, 4, 'charging'), 'Showing 2 of 4 cars: charging');
    assert.equal(describeResult(0, 1, 'low'), 'Showing 0 of 1 car: low battery');
  });
});
