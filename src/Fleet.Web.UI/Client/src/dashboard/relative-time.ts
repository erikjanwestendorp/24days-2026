/**
 * "5 minutes ago" for <time datetime="…" data-relative> elements, updated while the page is open.
 * The server renders the absolute time; the scripts replace it with the relative time and keep the
 * absolute one as a tooltip. Without JavaScript the absolute time stays.
 */

const Format = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });

/** Relative time between a moment and now: "just now", "5 minutes ago", "3 hours ago", "yesterday". */
export function formatRelativeTime(time: Date, now: Date = new Date()): string {
  const seconds = Math.round((time.getTime() - now.getTime()) / 1000);
  const abs = Math.abs(seconds);

  if (abs < 45) {
    return 'just now';
  }
  if (abs < 45 * 60) {
    return Format.format(Math.round(seconds / 60), 'minute');
  }
  if (abs < 22 * 3600) {
    return Format.format(Math.round(seconds / 3600), 'hour');
  }
  return Format.format(Math.round(seconds / 86400), 'day');
}

/**
 * Updates one element now; returns false when it has no valid datetime.
 * @param absoluteText the absolute time as text, kept as the tooltip; by default the server-rendered text.
 */
export function renderRelativeTime(element: HTMLTimeElement, now: Date = new Date(), absoluteText?: string): boolean {
  const time = new Date(element.dateTime);
  if (Number.isNaN(time.getTime())) {
    return false;
  }

  if (absoluteText !== undefined) {
    element.dataset.absolute = absoluteText;
  } else if (element.dataset.absolute === undefined) {
    element.dataset.absolute = element.textContent?.trim() ?? '';
  }
  element.title = element.dataset.absolute ?? '';
  element.textContent = formatRelativeTime(time, now);
  return true;
}

/** Renders all relative times in the page and keeps them ticking. */
export function startRelativeTimes(intervalInMs = 30_000): () => void {
  const renderAll = () => {
    const now = new Date();
    for (const element of document.querySelectorAll<HTMLTimeElement>('time[data-relative]')) {
      renderRelativeTime(element, now);
    }
  };

  renderAll();
  const timer = window.setInterval(renderAll, intervalInMs);
  return () => window.clearInterval(timer);
}
