import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { LoadState } from '../shared/load-state';
import { percent } from '../shared/util';

@Component({
  selector: 'app-printers',
  imports: [RouterLink, DatePipe, DecimalPipe, LoadState],
  template: `
    <header class="page-head">
      <div>
        <h1>Printers</h1>
        <p class="lede">A printer appears here the first time a label names it.</p>
      </div>
    </header>
    <app-load-state [resource]="printers" />

    @if (printers.hasValue()) {
      <ul class="cards cards-wide" data-testid="printers">
        @for (p of printers.value(); track p.id) {
          <li>
            <a class="card card-printer" routerLink="/labels" [queryParams]="{ printerId: p.id }">
              <strong>{{ p.name }}</strong>
              <dl class="facts facts-tight">
                <div>
                  <dt>Labels</dt>
                  <dd>{{ p.labelCount | number }}</dd>
                </div>
                <div>
                  <dt>Failed</dt>
                  <dd>
                    {{ p.failedCount | number }}
                    <span class="dim">({{ percent(p.failedCount, p.labelCount) }})</span>
                  </dd>
                </div>
                <div>
                  <dt>First seen</dt>
                  <dd>{{ p.firstSeenAt | date: 'MMM d, y' }}</dd>
                </div>
                <div>
                  <dt>Last seen</dt>
                  <dd>{{ p.lastSeenAt | date: 'MMM d, y' }}</dd>
                </div>
              </dl>
            </a>
          </li>
        } @empty {
          <li class="empty">No printers yet.</li>
        }
      </ul>
    }
  `,
})
export class Printers {
  private readonly api = inject(Api);
  protected readonly printers = rxResource({ stream: () => this.api.printers() });
  protected readonly percent = percent;
}
