/**
 * Counts the summary numbers up from zero on load. The server renders the final values, so without
 * JavaScript, or with reduced motion, the numbers are simply there.
 *
 * Elements: `<span data-count-to="1234">1,234</span>`. The visible text is formatted with the page language.
 * The animation is short and not in a live region, so screen readers are not flooded with numbers.
 */
export function countUp(root: ParentNode = document, durationInMs = 900): void {
  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
    return;
  }

  const format = new Intl.NumberFormat(document.documentElement.lang || undefined, { maximumFractionDigits: 0 });

  for (const element of root.querySelectorAll<HTMLElement>('[data-count-to]')) {
    const target = Number(element.dataset.countTo);
    if (!Number.isFinite(target) || target <= 0) {
      continue;
    }

    const start = performance.now();

    const step = (now: number) => {
      const progress = Math.min(1, (now - start) / durationInMs);
      element.textContent = format.format(Math.round(target * easeOutCubic(progress)));
      if (progress < 1) {
        requestAnimationFrame(step);
      }
    };

    element.textContent = format.format(0);
    requestAnimationFrame(step);
  }
}

function easeOutCubic(t: number): number {
  return 1 - (1 - t) ** 3;
}
