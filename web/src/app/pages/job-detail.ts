import { DatePipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { LabelThumb } from '../shared/label-thumb';
import { LoadState } from '../shared/load-state';
import { StatusPill } from '../shared/status-pill';

@Component({
  selector: 'app-job-detail',
  imports: [RouterLink, DatePipe, LabelThumb, LoadState, StatusPill],
  template: `
    <a class="back" routerLink="/jobs">All jobs</a>
    <app-load-state [resource]="job" />

    @if (job.hasValue()) {
      @let j = job.value();
      <header class="page-head">
        <div>
          <h1 data-testid="job-title">{{ j.sourceName }}</h1>
          <p class="lede">
            <app-status [status]="j.status" />
            @if (j.isDemo) {
              <span class="pill pill-demo">Demo</span>
            }
          </p>
        </div>
      </header>

      <dl class="facts">
        <div>
          <dt>Station</dt>
          <dd>{{ j.station }}</dd>
        </div>
        <div>
          <dt>Printed</dt>
          <dd>{{ j.submittedAt | date: 'MMM d, y, h:mm:ss a' }}</dd>
        </div>
        <div>
          <dt>Recorded</dt>
          <dd>{{ j.receivedAt | date: 'MMM d, y, h:mm:ss a' }}</dd>
        </div>
        <div>
          <dt>Labels</dt>
          <dd>{{ j.labels.length }}</dd>
        </div>
        @if (j.clientJobId) {
          <div>
            <dt>Job id at the station</dt>
            <dd class="mono">{{ j.clientJobId }}</dd>
          </div>
        }
      </dl>

      <h2>What was printed</h2>
      <ul class="cards">
        @for (l of j.labels; track l.id) {
          <li>
            <a class="card" [routerLink]="['/labels', l.id]">
              <app-label-thumb [label]="l" />
              <span class="card-body">
                <strong>{{ l.kind === 'Document' ? 'Document page' : l.carrier }}</strong>
                @if (l.tracking) {
                  <span class="mono">{{ l.tracking }}</span>
                }
                <span class="dim">Page {{ l.pageIndex + 1 }} on {{ l.printer.name }}</span>
                <app-status [status]="l.status" />
                @if (l.error) {
                  <span class="dim">{{ l.error }}</span>
                }
              </span>
            </a>
          </li>
        }
      </ul>
    }
  `,
})
export class JobDetailPage {
  private readonly api = inject(Api);
  readonly id = input.required<string>();
  protected readonly job = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.api.job(params),
  });
}
