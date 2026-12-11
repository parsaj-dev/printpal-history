import { Component, computed, input } from '@angular/core';
import { DayCount } from '../api/models';
import { dayString } from '../api/filters';

/** Adds the days nothing was printed on, so the chart's time axis has no gaps. */
export function fillDays(days: DayCount[], from?: string, to?: string): DayCount[] {
  const known = new Map(days.map((d) => [d.date, d]));
  const first = from ?? days[0]?.date;
  const last = to ?? days[days.length - 1]?.date;
  if (!first || !last || first > last) return [];
  const out: DayCount[] = [];
  const [y, m, d] = first.split('-').map(Number);
  for (let i = 0; i < 800; i++) {
    const date = dayString(new Date(y, m - 1, d + i));
    if (date > last) break;
    out.push(known.get(date) ?? { date, printed: 0, failed: 0 });
  }
  return out;
}

/** A round number at or above the tallest bar, for the top of the scale. */
export function niceMax(value: number): number {
  if (value <= 4) return 4;
  const step = Math.pow(10, Math.floor(Math.log10(value)));
  for (const mult of [1, 2, 4, 5, 10]) if (value <= mult * step) return mult * step;
  return 10 * step;
}

const W = 720;
const H = 220;
const LEFT = 34;
const BOTTOM = 24;
const TOP = 8;

@Component({
  selector: 'app-day-chart',
  template: `
    <figure class="chart">
      <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" role="img" [attr.aria-label]="summary()">
        @for (t of ticks(); track t.value) {
          <line class="chart-grid" [attr.x1]="LEFT" [attr.x2]="W" [attr.y1]="t.y" [attr.y2]="t.y" />
          <text class="chart-axis" [attr.x]="LEFT - 6" [attr.y]="t.y + 3.5" text-anchor="end">
            {{ t.value }}
          </text>
        }
        @for (b of bars(); track b.date) {
          <g>
            <title>{{ b.title }}</title>
            <rect
              class="chart-hit"
              [attr.x]="b.slotX"
              [attr.y]="TOP"
              [attr.width]="b.slotW"
              [attr.height]="H - TOP - BOTTOM"
            />
            @if (b.printedH > 0) {
              <rect
                class="chart-ok"
                [attr.x]="b.x"
                [attr.y]="b.printedY"
                [attr.width]="b.w"
                [attr.height]="b.printedH"
                rx="1.5"
              />
            }
            @if (b.failedH > 0) {
              <rect
                class="chart-bad"
                [attr.x]="b.x"
                [attr.y]="b.failedY"
                [attr.width]="b.w"
                [attr.height]="b.failedH"
                rx="1.5"
              />
            }
            @if (b.label) {
              <text
                class="chart-axis"
                [attr.x]="b.x + b.w / 2"
                [attr.y]="H - 7"
                text-anchor="middle"
              >
                {{ b.label }}
              </text>
            }
          </g>
        }
        <line
          class="chart-base"
          [attr.x1]="LEFT"
          [attr.x2]="W"
          [attr.y1]="H - BOTTOM"
          [attr.y2]="H - BOTTOM"
        />
      </svg>
      <figcaption class="chart-key">
        <span><i class="key key-ok"></i>Printed</span>
        <span><i class="key key-bad"></i>Failed</span>
      </figcaption>
    </figure>
  `,
})
export class DayChart {
  readonly days = input.required<DayCount[]>();
  protected readonly W = W;
  protected readonly H = H;
  protected readonly LEFT = LEFT;
  protected readonly BOTTOM = BOTTOM;
  protected readonly TOP = TOP;

  private readonly max = computed(() =>
    niceMax(Math.max(0, ...this.days().map((d) => d.printed + d.failed))),
  );

  protected readonly ticks = computed(() => {
    const max = this.max();
    const plot = H - TOP - BOTTOM;
    return [0.25, 0.5, 0.75, 1].map((f) => ({
      value: Math.round(max * f),
      y: H - BOTTOM - plot * f,
    }));
  });

  protected readonly bars = computed(() => {
    const days = this.days();
    const max = this.max();
    const plot = H - TOP - BOTTOM;
    const slotW = (W - LEFT) / Math.max(days.length, 1);
    const w = Math.max(2, Math.min(28, slotW * 0.72));
    const every = Math.ceil(days.length / 8);
    const format = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });
    const long = new Intl.DateTimeFormat(undefined, {
      weekday: 'short',
      month: 'short',
      day: 'numeric',
    });
    return days.map((d, i) => {
      const [y, m, day] = d.date.split('-').map(Number);
      const date = new Date(y, m - 1, day);
      const printedH = (d.printed / max) * plot;
      const failedH = (d.failed / max) * plot;
      const gap = printedH > 0 && failedH > 0 ? 1.5 : 0;
      const slotX = LEFT + i * slotW;
      return {
        date: d.date,
        slotX,
        slotW,
        x: slotX + (slotW - w) / 2,
        w,
        printedH,
        printedY: H - BOTTOM - printedH,
        failedH,
        failedY: H - BOTTOM - printedH - gap - failedH,
        label: i % every === 0 ? format.format(date) : '',
        title: `${long.format(date)}: ${d.printed} printed, ${d.failed} failed`,
      };
    });
  });

  protected readonly summary = computed(() => {
    const days = this.days();
    const printed = days.reduce((n, d) => n + d.printed, 0);
    const failed = days.reduce((n, d) => n + d.failed, 0);
    return `Labels per day over ${days.length} days: ${printed} printed, ${failed} failed.`;
  });
}
