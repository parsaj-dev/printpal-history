import { Component, computed, inject, input, signal } from '@angular/core';
import { Api } from '../api/api';
import { Label } from '../api/models';

/** A label's PNG preview, or a drawn page when the API holds no image for it. */
@Component({
  selector: 'app-label-thumb',
  template: `
    @if (label().hasThumbnail && !broken()) {
      <img
        class="thumb"
        [src]="src()"
        [alt]="alt()"
        [style.aspect-ratio]="ratio()"
        loading="lazy"
        decoding="async"
        (error)="broken.set(true)"
      />
    } @else {
      <span
        class="thumb thumb-none"
        [style.aspect-ratio]="ratio()"
        role="img"
        [attr.aria-label]="alt() + ', no preview stored'"
      >
        <span></span><span></span><span></span>
      </span>
    }
  `,
})
export class LabelThumb {
  private readonly api = inject(Api);
  readonly label = input.required<Label>();
  protected readonly broken = signal(false);
  protected readonly src = computed(() => this.api.thumbnailUrl(this.label().id));
  protected readonly ratio = computed(
    () => `${this.label().widthPx || 2} / ${this.label().heightPx || 3}`,
  );
  protected readonly alt = computed(() => {
    const l = this.label();
    return l.kind === 'Document'
      ? `Document page from ${l.sourceName}`
      : `${l.carrier} label ${l.tracking ?? ''}`.trim();
  });
}
