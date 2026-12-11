import { ParamMap } from '@angular/router';

/** What the list pages keep in the address bar. Dates are local days, yyyy-mm-dd. */
export interface ListFilter {
  q?: string;
  carrier?: string;
  printerId?: string;
  station?: string;
  kind?: string;
  status?: string;
  from?: string;
  to?: string;
  sort?: string;
  page?: string;
}

const KEYS = [
  'q',
  'carrier',
  'printerId',
  'station',
  'kind',
  'status',
  'from',
  'to',
  'sort',
  'page',
] as const;
const DAY = /^\d{4}-\d{2}-\d{2}$/;

export function readFilter(params: ParamMap): ListFilter {
  const filter: ListFilter = {};
  for (const key of KEYS) {
    const value = params.get(key)?.trim();
    if (value) filter[key] = value;
  }
  return filter;
}

/** Midnight at the start of a local day, as the instant the API should compare against. */
export function localDayStart(day: string, addDays = 0): string | undefined {
  if (!DAY.test(day)) return undefined;
  const [y, m, d] = day.split('-').map(Number);
  const date = new Date(y, m - 1, d + addDays);
  return Number.isNaN(date.getTime()) ? undefined : date.toISOString();
}

/**
 * Turns the address-bar filter into API query parameters. `to` is a whole day for the
 * person choosing it, and an exclusive instant for the API, so it becomes the next midnight.
 */
export function toApiParams(filter: ListFilter, pageSize?: number): Record<string, string> {
  const out: Record<string, string> = {};
  for (const key of ['q', 'carrier', 'printerId', 'station', 'kind', 'status', 'sort'] as const) {
    const value = filter[key];
    if (value) out[key] = value;
  }
  const from = filter.from && localDayStart(filter.from);
  const to = filter.to && localDayStart(filter.to, 1);
  if (from) out['from'] = from;
  if (to) out['to'] = to;
  if (pageSize !== undefined) {
    const page = Number(filter.page);
    out['page'] = String(Number.isInteger(page) && page > 0 ? page : 1);
    out['pageSize'] = String(pageSize);
  }
  return out;
}

export function activeCount(filter: ListFilter): number {
  return KEYS.filter((k) => k !== 'page' && k !== 'sort' && filter[k]).length;
}

/** yyyy-mm-dd for a local date. */
export function dayString(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}
