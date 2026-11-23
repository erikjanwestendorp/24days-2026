/**
 * Updates the server-rendered vehicle cards and summary in place with new data from the live refresh.
 * All texts come formatted from the server (FleetVehicle.text), so nothing is formatted here; the
 * markup has a [data-field] for every value (Views/Partials/Fleet/_VehicleCard.cshtml).
 */
import type { FleetSummary, FleetVehicle } from '../fleet-data.ts';
import { hasLocation } from '../map/vehicle-markers.ts';
import { renderRelativeTime } from './relative-time.ts';

const BatteryClasses = ['vehicle-card--unknown', 'vehicle-card--low', 'vehicle-card--medium', 'vehicle-card--high'];

export function updateCard(card: HTMLElement, vehicle: FleetVehicle, { highlight }: { highlight: boolean }): void {
  const field = <T extends HTMLElement = HTMLElement>(name: string) => card.querySelector<T>(`[data-field="${name}"]`);
  const setText = (name: string, value: string | undefined) => {
    const element = field(name);
    if (element && value !== undefined) {
      element.textContent = value;
    }
  };
  const setHidden = (name: string, hidden: boolean) => {
    const element = field(name);
    if (element) {
      element.hidden = hidden;
    }
  };

  card.classList.remove(...BatteryClasses);
  card.classList.add(`vehicle-card--${vehicle.batteryLevel}`);
  card.classList.toggle('vehicle-card--charging', vehicle.isCharging);

  const stateOfCharge = vehicle.stateOfChargeInPercent;
  const known = typeof stateOfCharge === 'number';
  const meter = field<HTMLMeterElement>('meter');
  if (meter) {
    meter.value = known ? stateOfCharge : 0;
    meter.textContent = vehicle.text.stateOfCharge;
    meter.hidden = !known;
  }
  const bar = field('bar');
  if (bar) {
    bar.hidden = !known;
    bar.querySelector<HTMLElement>('.battery-bar__fill')?.style.setProperty('--fleet-soc', `${known ? stateOfCharge : 0}%`);
  }
  setText('stateOfCharge', vehicle.text.stateOfCharge);
  setHidden('lowWarning', vehicle.batteryLevel !== 'low');

  setText('range', vehicle.text.range);
  setText('status', vehicle.text.status);
  setText('chargingDetails', vehicle.text.chargingDetails ? `(${vehicle.text.chargingDetails})` : '');
  setHidden('chargingDetails', !vehicle.text.chargingDetails);
  setText('location', vehicle.text.location);
  setText('mileage', vehicle.text.mileage ?? '');
  setHidden('mileageRow', !vehicle.text.mileage);

  const reportedAt = field<HTMLTimeElement>('reportedAt');
  if (reportedAt && vehicle.reportedAt) {
    reportedAt.dateTime = vehicle.reportedAt;
    renderRelativeTime(reportedAt, new Date(), vehicle.text.reportedAt ?? '');
  }
  setHidden('reported', !vehicle.reportedAt);
  setHidden('notReported', Boolean(vehicle.reportedAt));

  const showOnMap = card.querySelector<HTMLButtonElement>('[data-show-on-map]');
  if (showOnMap && document.querySelector('fleet-map:not([hidden])')) {
    showOnMap.hidden = !hasLocation(vehicle);
  }

  if (highlight) {
    flash(card, 'vehicle-card--updated');
  }
}

export function updateSummary(summary: FleetSummary): void {
  const format = new Intl.NumberFormat(document.documentElement.lang || undefined, { maximumFractionDigits: 0 });
  const numbers: Record<string, number | undefined> = {
    chargingCount: summary.chargingCount,
    averageStateOfChargeInPercent: summary.averageStateOfChargeInPercent,
    totalRemainingRangeInKm: summary.totalRemainingRangeInKm,
  };

  for (const [name, value] of Object.entries(numbers)) {
    const element = document.querySelector<HTMLElement>(`[data-summary="${name}"]`);
    if (element && value !== undefined && element.dataset.countTo !== String(value)) {
      element.dataset.countTo = String(value);
      element.textContent = format.format(value);
      flash(element, 'fleet-summary__value--updated');
    }
  }

  const lastReportedAt = document.querySelector<HTMLTimeElement>('[data-summary="lastReportedAt"]');
  if (lastReportedAt && summary.lastReportedAt) {
    lastReportedAt.dateTime = summary.lastReportedAt;
    renderRelativeTime(lastReportedAt, new Date(), summary.lastReportedAtText ?? '');
  }
}

/** Restarts a short CSS highlight animation (switched off for reduced motion in the stylesheet). */
function flash(element: HTMLElement, className: string): void {
  element.classList.remove(className);
  void element.offsetWidth; // restart the animation
  element.classList.add(className);
  element.addEventListener('animationend', () => element.classList.remove(className), { once: true });
}
