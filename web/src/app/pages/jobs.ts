import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { toApiParams } from '../api/filters';
import { FilterBar } from '../shared/filter-bar';
import { useUrlFilter } from '../shared/list-page';
import { LoadState } from '../shared/load-state';
import { Pager } from '../shared/pager';
import { StatusPill } from '../shared/status-pill';
import { lastValue } from '../shared/util';

@Component({
  selector: 'app-jobs',
  imports: [RouterLink, DatePipe, FilterBar, LoadState, Pager, StatusPill],
  template: `
    <header class="page-head">
      <div>
        <h1>Jobs</h1>
        <p class="lede">
          One job is one source document printed from one station. It can hold several labels.
        </p>
      </div>
    </header>

    <app-filter-bar
      [value]="url.filter()"
      [facets]="facets.hasValue() ? facets.value() : undefined"
      [statuses]="['Completed', 'PartiallyFailed', 'Failed']"
      (changed)="url.patch($event)"
      (cleared)="url.clear()"
    />
    <app-load-state [resource]="jobs" />

    @if (shown(); as page) {
      <div [class.stale]="jobs.isLoading()">
        @if (page.items.length) {
          <div class="table-wrap">
            <table class="table" data-testid="jobs-table">
              <thead>
                <tr>
                  <th>Source</th>
                  <th>Printed</th>
                  <th>Station</th>
                  <th class="num">Labels</th>
                  <th>Carriers</th>
                  <th>Printers</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                @for (j of page.items; track j.id) {
                  <tr>
                    <td>
                      <a class="row-link" [routerLink]="['/jobs', j.id]">{{ j.sourceName }}</a>
                    </td>
                    <td class="nowrap">
                      {{ j.submittedAt | date: 'MMM d, y' }}
                      <div class="dim">{{ j.submittedAt | date: 'h:mm a' }}</div>
                    </td>
                    <td>{{ j.station }}</td>
                    <td class="num">
                      {{ j.labelCount }}
                      @if (j.failedCount) {
                        <div class="dim">{{ j.failedCount }} failed</div>
                      }
                    </td>
                    <td>{{ j.carriers.join(', ') }}</td>
                    <td>{{ j.printers.join(', ') }}</td>
                    <td><app-status [status]="j.status" /></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p class="empty" data-testid="empty">No jobs match these filters.</p>
        }
        <app-pager [page]="page" noun="job" />
      </div>
    }
  `,
})
export class Jobs {
  private readonly api = inject(Api);
  protected readonly url = useUrlFilter();
  protected readonly facets = rxResource({ stream: () => this.api.facets() });
  protected readonly jobs = rxResource({
    params: () => this.url.filter(),
    stream: ({ params }) => this.api.jobs(toApiParams(params, 25)),
  });
  protected readonly shown = lastValue(this.jobs);
}
