/**
 * Entry point of the Fleet dashboard, loaded by the Fleet template through <vite-entry>.
 *
 * The page is fully usable without JavaScript; everything here is progressive enhancement.
 * The interactive map (US7), filters (US8) and live refresh (US9) build on this entry.
 */
import { readFleetData } from './fleet-data';

const data = readFleetData();

// Lets CSS tell an enhanced page apart from the server-rendered one.
document.documentElement.classList.add('fleet-js');

if (data && import.meta.env.DEV) {
  console.debug(`[Fleet] ${data.vehicles.length} vehicle(s) in the page data`, data);
}
