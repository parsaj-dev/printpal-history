import { inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { map } from 'rxjs';
import { ListFilter, readFilter } from '../api/filters';

/** The address bar is the filter state: read it as a signal, change it by navigating. */
export function useUrlFilter() {
  const route = inject(ActivatedRoute);
  const router = inject(Router);
  const filter = toSignal(route.queryParamMap.pipe(map(readFilter)), { requireSync: true });

  return {
    filter,
    /** Applies a change and goes back to the first page. */
    patch(change: Partial<Record<keyof ListFilter, string | null>>): void {
      void router.navigate([], {
        relativeTo: route,
        queryParams: { ...change, page: null },
        queryParamsHandling: 'merge',
      });
    },
    clear(): void {
      void router.navigate([], { relativeTo: route, queryParams: {} });
    },
  };
}
