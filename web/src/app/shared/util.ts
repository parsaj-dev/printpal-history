import { ResourceRef, Signal, linkedSignal } from '@angular/core';

/** The last value a resource held, kept while the next one loads so lists do not blink empty. */
export function lastValue<T>(resource: ResourceRef<T | undefined>): Signal<T | undefined> {
  return linkedSignal<T | undefined, T | undefined>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  });
}

const STATUS_TEXT: Record<string, string> = {
  Printed: 'Printed',
  Failed: 'Failed',
  Completed: 'Completed',
  PartiallyFailed: 'Partly failed',
};

export function statusText(status: string): string {
  return STATUS_TEXT[status] ?? status;
}

export function percent(part: number, whole: number): string {
  if (!whole) return '0%';
  const value = (part / whole) * 100;
  return `${value > 0 && value < 10 ? value.toFixed(1) : Math.round(value)}%`;
}
