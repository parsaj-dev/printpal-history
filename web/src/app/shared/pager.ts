import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Paged } from '../api/models';

@Component({
  selector: 'app-pager',
  imports: [RouterLink],
  template: `
    <nav class="pager" aria-label="Pages">
      <span class="pager-count" data-testid="result-count">{{ range() }}</span>
      <span class="pager-nav">
        @if (page().page > 1) {
          <a
            class="btn"
            [routerLink]="[]"
            [queryParams]="{ page: page().page - 1 }"
            queryParamsHandling="merge"
            rel="prev"
            >Previous</a
          >
        } @else {
          <span class="btn" aria-disabled="true">Previous</span>
        }
        <span class="pager-at">Page {{ page().page }} of {{ pages() }}</span>
        @if (page().page < page().totalPages) {
          <a
            class="btn"
            [routerLink]="[]"
            [queryParams]="{ page: page().page + 1 }"
            queryParamsHandling="merge"
            rel="next"
            >Next</a
          >
        } @else {
          <span class="btn" aria-disabled="true">Next</span>
        }
      </span>
    </nav>
  `,
})
export class Pager {
  readonly page = input.required<Paged<unknown>>();
  readonly noun = input('result');
  protected readonly pages = computed(() => Math.max(1, this.page().totalPages));
  protected readonly range = computed(() => {
    const p = this.page();
    const noun = this.noun() + (p.totalCount === 1 ? '' : 's');
    if (p.items.length === 0) return `0 ${noun}`;
    const first = (p.page - 1) * p.pageSize + 1;
    return `${first}–${first + p.items.length - 1} of ${p.totalCount.toLocaleString()} ${noun}`;
  });
}
