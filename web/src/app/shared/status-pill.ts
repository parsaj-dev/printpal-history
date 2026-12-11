import { Component, computed, input } from '@angular/core';
import { statusText } from './util';

@Component({
  selector: 'app-status',
  template: `<span class="pill" [class]="tone()">{{ text() }}</span>`,
})
export class StatusPill {
  readonly status = input.required<string>();
  protected readonly text = computed(() => statusText(this.status()));
  protected readonly tone = computed(() =>
    this.status() === 'Failed'
      ? 'pill-bad'
      : this.status() === 'PartiallyFailed'
        ? 'pill-warn'
        : 'pill-ok',
  );
}
