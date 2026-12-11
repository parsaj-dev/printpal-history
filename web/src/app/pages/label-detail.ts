import { DatePipe } from '@angular/common';
import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Api } from '../api/api';
import { LabelThumb } from '../shared/label-thumb';
import { LoadState } from '../shared/load-state';
import { StatusPill } from '../shared/status-pill';

@Component({
  selector: 'app-label-detail',
  imports: [RouterLink, DatePipe, LabelThumb, LoadState, StatusPill],
  template: `
    <a class="back" routerLink="/labels">All labels</a>
    <app-load-state [resource]="label" />

    @if (label.hasValue()) {
      @let l = label.value();
      <div class="detail">
        <div class="detail-preview">
          <app-label-thumb [label]="l" />
          @if (!l.hasThumbnail) {
            <p class="dim">No preview was stored for this page.</p>
          }
        </div>
        <div>
          <header class="page-head">
            <div>
              <h1 data-testid="label-title">
                {{ l.kind === 'Document' ? 'Document page' : l.carrier + ' label' }}
              </h1>
              <p class="lede">
                <app-status [status]="l.status" />
                @if (l.isDemo) {
                  <span class="pill pill-demo">Demo</span>
                }
              </p>
            </div>
          </header>
          @if (l.error) {
            <p class="notice notice-bad">{{ l.error }}</p>
          }
          <dl class="facts facts-stack">
            @if (l.tracking) {
              <div>
                <dt>Tracking number</dt>
                <dd class="mono" data-testid="tracking">{{ l.tracking }}</dd>
              </div>
            }
            <div>
              <dt>Printed</dt>
              <dd>{{ l.submittedAt | date: 'MMM d, y, h:mm:ss a' }}</dd>
            </div>
            <div>
              <dt>Printer</dt>
              <dd>
                <a routerLink="/labels" [queryParams]="{ printerId: l.printer.id }">{{
                  l.printer.name
                }}</a>
              </dd>
            </div>
            <div>
              <dt>Station</dt>
              <dd>{{ l.station }}</dd>
            </div>
            <div>
              <dt>From</dt>
              <dd>
                <a [routerLink]="['/jobs', l.jobId]">{{ l.sourceName }}</a>, page
                {{ l.pageIndex + 1 }}
              </dd>
            </div>
            <div>
              <dt>Copies</dt>
              <dd>{{ l.copies }}</dd>
            </div>
            <div>
              <dt>Size</dt>
              <dd>
                {{ inches(l.widthPx, l.dpi) }} × {{ inches(l.heightPx, l.dpi) }} in at
                {{ l.dpi }} dpi
              </dd>
            </div>
          </dl>
        </div>
      </div>
    }
  `,
})
export class LabelDetail {
  private readonly api = inject(Api);
  readonly id = input.required<string>();
  protected readonly label = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.api.label(params),
  });

  protected inches(px: number, dpi: number): string {
    return dpi > 0 ? String(Math.round((px / dpi) * 100) / 100) : '?';
  }
}
