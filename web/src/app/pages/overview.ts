import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { dayString, localDayStart } from '../api/filters';
import { DayChart, fillDays } from '../shared/day-chart';
import { LoadState } from '../shared/load-state';
import { lastValue, percent } from '../shared/util';

const RANGES = [
  { days: 7, text: '7 days' },
  { days: 14, text: '14 days' },
  { days: 30, text: '30 days' },
  { days: 0, text: 'All time' },
];

@Component({
  selector: 'app-overview',
  imports: [RouterLink, DecimalPipe, DayChart, LoadState],
  template: `
    <header class="page-head">
      <div>
        <h1>Overview</h1>
        <p class="lede">What went through the printers, counted from the print history.</p>
      </div>
      <nav class="segmented" aria-label="Period">
        @for (r of ranges; track r.days) {
          <a
            [routerLink]="[]"
            [queryParams]="{ days: r.days === 30 ? null : r.days }"
            [attr.aria-current]="r.days === span() ? 'true' : null"
            >{{ r.text }}</a
          >
        }
      </nav>
    </header>

    <app-load-state [resource]="stats" />

    @if (shown(); as s) {
      <div [class.stale]="stats.isLoading()">
        <dl class="tiles">
          <div class="tile">
            <dt>Labels</dt>
            <dd data-testid="stat-labels">{{ s.labels | number }}</dd>
            <a routerLink="/labels" [queryParams]="link()">See them</a>
          </div>
          <div class="tile">
            <dt>Jobs</dt>
            <dd data-testid="stat-jobs">{{ s.jobs | number }}</dd>
            <a routerLink="/jobs" [queryParams]="link()">See them</a>
          </div>
          <div class="tile">
            <dt>Printed</dt>
            <dd>{{ s.printed | number }}</dd>
            <span>{{ percent(s.printed, s.labels) }} of labels</span>
          </div>
          <div class="tile" [class.tile-bad]="s.failed > 0">
            <dt>Failed</dt>
            <dd data-testid="stat-failed">{{ s.failed | number }}</dd>
            @if (s.failed > 0) {
              <a routerLink="/labels" [queryParams]="link({ status: 'Failed' })"
                >{{ percent(s.failed, s.labels) }} of labels</a
              >
            } @else {
              <span>None</span>
            }
          </div>
          <div class="tile">
            <dt>Copies</dt>
            <dd>{{ s.copies | number }}</dd>
            <span>sheets out of the printer</span>
          </div>
        </dl>

        <section class="panel">
          <h2>Labels per day</h2>
          @if (days().length) {
            <app-day-chart [days]="days()" />
          } @else {
            <p class="empty">Nothing was printed in this period.</p>
          }
        </section>

        <div class="split">
          <section class="panel">
            <h2>By carrier</h2>
            <ul class="bars">
              @for (c of s.byCarrier; track c.name) {
                <li>
                  <a routerLink="/labels" [queryParams]="link({ carrier: c.name })">
                    <span class="bars-name">{{ c.name }}</span>
                    <span class="bars-track"
                      ><span class="bars-fill" [style.width]="percent(c.count, carrierMax())"></span
                    ></span>
                    <span class="bars-count">{{ c.count | number }}</span>
                  </a>
                </li>
              } @empty {
                <li class="empty">No labels.</li>
              }
            </ul>
            <p class="panel-note">Document pages have no carrier and are counted as Unknown.</p>
          </section>
          <section class="panel">
            <h2>By printer</h2>
            <ul class="bars">
              @for (p of s.byPrinter; track p.name) {
                <li>
                  <a routerLink="/labels" [queryParams]="link(printerLink(p.name))">
                    <span class="bars-name">{{ p.name }}</span>
                    <span class="bars-track"
                      ><span class="bars-fill" [style.width]="percent(p.count, printerMax())"></span
                    ></span>
                    <span class="bars-count">{{ p.count | number }}</span>
                  </a>
                </li>
              } @empty {
                <li class="empty">No labels.</li>
              }
            </ul>
          </section>
        </div>
      </div>
    }
  `,
})
export class Overview {
  private readonly api = inject(Api);
  /** From the address bar: how many days back to count. 0 is everything. */
  readonly days$ = input<string | undefined>(undefined, { alias: 'days' });

  protected readonly ranges = RANGES;
  protected readonly percent = percent;

  protected readonly span = computed(() => {
    const days = Number(this.days$() ?? 30);
    return RANGES.some((r) => r.days === days) ? days : 30;
  });

  /** First and last local day of the period; both empty for all time. */
  private readonly window = computed(() => {
    const span = this.span();
    if (!span) return {};
    const now = new Date();
    return {
      from: dayString(new Date(now.getFullYear(), now.getMonth(), now.getDate() - span + 1)),
      to: dayString(now),
    };
  });

  protected readonly stats = rxResource({
    params: () => this.window(),
    stream: ({ params }) => {
      const query: Record<string, string> = {
        utcOffsetMinutes: String(-new Date().getTimezoneOffset()),
      };
      const from = params.from && localDayStart(params.from);
      if (from) query['from'] = from;
      return this.api.stats(query);
    },
  });

  private readonly facets = rxResource({ stream: () => this.api.facets() });
  protected readonly shown = lastValue(this.stats);
  protected readonly days = computed(() =>
    fillDays(this.shown()?.byDay ?? [], this.window().from, this.window().to),
  );
  protected readonly carrierMax = computed(() =>
    Math.max(1, ...(this.shown()?.byCarrier ?? []).map((c) => c.count)),
  );
  protected readonly printerMax = computed(() =>
    Math.max(1, ...(this.shown()?.byPrinter ?? []).map((c) => c.count)),
  );

  /** The stats name printers; the list filters by id, which the facets know. */
  protected printerLink(name: string): Record<string, string> {
    const printer = this.facets.hasValue()
      ? this.facets.value().printers.find((p) => p.name === name)
      : undefined;
    return printer ? { printerId: String(printer.id) } : { q: name };
  }

  /** Query parameters for a list page showing the same period, plus whatever narrows it. */
  protected link(extra: Record<string, string> = {}): Record<string, string> {
    const from = this.window().from;
    return from ? { from, ...extra } : extra;
  }
}
