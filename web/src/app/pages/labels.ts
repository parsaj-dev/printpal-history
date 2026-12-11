import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { toApiParams } from '../api/filters';
import { FilterBar } from '../shared/filter-bar';
import { LabelThumb } from '../shared/label-thumb';
import { useUrlFilter } from '../shared/list-page';
import { LoadState } from '../shared/load-state';
import { Pager } from '../shared/pager';
import { StatusPill } from '../shared/status-pill';
import { lastValue } from '../shared/util';

@Component({
  selector: 'app-labels',
  imports: [RouterLink, DatePipe, FilterBar, LabelThumb, LoadState, Pager, StatusPill],
  template: `
    <header class="page-head">
      <div>
        <h1>Labels</h1>
        <p class="lede">
          Every page region sent to a printer: shipping labels and plain document pages.
        </p>
      </div>
    </header>

    <app-filter-bar
      [value]="url.filter()"
      [facets]="facets.hasValue() ? facets.value() : undefined"
      [statuses]="['Printed', 'Failed']"
      (changed)="url.patch($event)"
      (cleared)="url.clear()"
    />
    <app-load-state [resource]="labels" />

    @if (shown(); as page) {
      <div [class.stale]="labels.isLoading()">
        @if (page.items.length) {
          <div class="table-wrap">
            <table class="table" data-testid="labels-table">
              <thead>
                <tr>
                  <th class="col-thumb"><span class="sr">Preview</span></th>
                  <th>Carrier and tracking</th>
                  <th>Printed</th>
                  <th>Printer</th>
                  <th>Source</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                @for (l of page.items; track l.id) {
                  <tr>
                    <td class="col-thumb">
                      <a [routerLink]="['/labels', l.id]" tabindex="-1" aria-hidden="true"
                        ><app-label-thumb [label]="l"
                      /></a>
                    </td>
                    <td>
                      <a class="row-link" [routerLink]="['/labels', l.id]">
                        {{ l.kind === 'Document' ? 'Document page' : l.carrier }}
                      </a>
                      @if (l.tracking) {
                        <div class="mono">{{ l.tracking }}</div>
                      }
                    </td>
                    <td class="nowrap">
                      {{ l.submittedAt | date: 'MMM d, y' }}
                      <div class="dim">{{ l.submittedAt | date: 'h:mm a' }}</div>
                    </td>
                    <td>
                      {{ l.printer.name }}
                      <div class="dim">{{ l.station }}</div>
                    </td>
                    <td>
                      <a [routerLink]="['/jobs', l.jobId]">{{ l.sourceName }}</a>
                      <div class="dim">
                        page {{ l.pageIndex + 1 }}
                        @if (l.copies > 1) {
                          , {{ l.copies }} copies
                        }
                      </div>
                    </td>
                    <td>
                      <app-status [status]="l.status" />
                      @if (l.error) {
                        <div class="dim">{{ l.error }}</div>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p class="empty" data-testid="empty">No labels match these filters.</p>
        }
        <app-pager [page]="page" noun="label" />
      </div>
    }
  `,
})
export class Labels {
  private readonly api = inject(Api);
  protected readonly url = useUrlFilter();
  protected readonly facets = rxResource({ stream: () => this.api.facets() });
  protected readonly labels = rxResource({
    params: () => this.url.filter(),
    stream: ({ params }) => this.api.labels(toApiParams(params, 25)),
  });
  protected readonly shown = lastValue(this.labels);
}
