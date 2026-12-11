import { Component, OnDestroy, computed, input, output } from '@angular/core';
import { ListFilter, activeCount } from '../api/filters';
import { Facets } from '../api/models';
import { statusText } from './util';

/** Search box and filter controls shared by the label and job lists. */
@Component({
  selector: 'app-filter-bar',
  template: `
    <form class="filters" role="search" (submit)="$event.preventDefault()">
      <label class="field field-wide">
        <span>Search</span>
        <input
          type="search"
          name="q"
          placeholder="Tracking number, file, station or printer"
          autocomplete="off"
          [value]="value().q ?? ''"
          (input)="search($any($event.target).value)"
        />
      </label>
      <label class="field">
        <span>Carrier</span>
        <select name="carrier" (change)="set('carrier', $any($event.target).value)">
          <option value="" [selected]="!value().carrier">Any</option>
          @for (c of facets()?.carriers ?? []; track c) {
            <option [value]="c" [selected]="c === value().carrier">{{ c }}</option>
          }
        </select>
      </label>
      <label class="field">
        <span>Printer</span>
        <select name="printerId" (change)="set('printerId', $any($event.target).value)">
          <option value="" [selected]="!value().printerId">Any</option>
          @for (p of facets()?.printers ?? []; track p.id) {
            <option [value]="p.id" [selected]="'' + p.id === value().printerId">
              {{ p.name }}
            </option>
          }
        </select>
      </label>
      <label class="field">
        <span>Station</span>
        <select name="station" (change)="set('station', $any($event.target).value)">
          <option value="" [selected]="!value().station">Any</option>
          @for (s of facets()?.stations ?? []; track s) {
            <option [value]="s" [selected]="s === value().station">{{ s }}</option>
          }
        </select>
      </label>
      <label class="field">
        <span>Status</span>
        <select name="status" (change)="set('status', $any($event.target).value)">
          <option value="" [selected]="!value().status">Any</option>
          @for (s of statuses(); track s) {
            <option [value]="s" [selected]="s === value().status">{{ statusText(s) }}</option>
          }
        </select>
      </label>
      <label class="field">
        <span>Kind</span>
        <select name="kind" (change)="set('kind', $any($event.target).value)">
          <option value="" [selected]="!value().kind">Any</option>
          <option value="Label" [selected]="value().kind === 'Label'">Shipping label</option>
          <option value="Document" [selected]="value().kind === 'Document'">Document page</option>
        </select>
      </label>
      <label class="field">
        <span>From</span>
        <input
          type="date"
          name="from"
          [value]="value().from ?? ''"
          [max]="value().to ?? ''"
          (change)="set('from', $any($event.target).value)"
        />
      </label>
      <label class="field">
        <span>To</span>
        <input
          type="date"
          name="to"
          [value]="value().to ?? ''"
          [min]="value().from ?? ''"
          (change)="set('to', $any($event.target).value)"
        />
      </label>
      <label class="field">
        <span>Order</span>
        <select name="sort" (change)="set('sort', $any($event.target).value)">
          <option value="" [selected]="value().sort !== 'Oldest'">Newest first</option>
          <option value="Oldest" [selected]="value().sort === 'Oldest'">Oldest first</option>
        </select>
      </label>
      @if (active() > 0) {
        <button class="btn btn-quiet" type="button" (click)="cleared.emit()">
          Clear {{ active() }} {{ active() === 1 ? 'filter' : 'filters' }}
        </button>
      }
    </form>
  `,
})
export class FilterBar implements OnDestroy {
  readonly value = input.required<ListFilter>();
  readonly facets = input<Facets>();
  readonly statuses = input.required<string[]>();
  readonly changed = output<Partial<Record<keyof ListFilter, string | null>>>();
  readonly cleared = output<void>();

  protected readonly active = computed(() => activeCount(this.value()));
  protected readonly statusText = statusText;
  private typing: ReturnType<typeof setTimeout> | undefined;

  protected set(key: keyof ListFilter, value: string): void {
    this.changed.emit({ [key]: value || null });
  }

  /** Waits for a pause in typing, so each keystroke is not its own request. */
  protected search(text: string): void {
    clearTimeout(this.typing);
    this.typing = setTimeout(() => this.set('q', text.trim()), 300);
  }

  ngOnDestroy(): void {
    clearTimeout(this.typing);
  }
}
