import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { finalize, retry, timer } from 'rxjs';

/** How long a request may run before the page says the server is waking up. */
export const SLOW_AFTER_MS = 4000;

/** Tracks requests in flight, so the shell can say so when the server is slow to answer. */
@Injectable({ providedIn: 'root' })
export class Activity {
  private pending = 0;
  private timer: ReturnType<typeof setTimeout> | undefined;
  readonly slow = signal(false);

  begin(): void {
    if (this.pending++ === 0) this.timer = setTimeout(() => this.slow.set(true), SLOW_AFTER_MS);
  }

  end(): void {
    if (--this.pending > 0) return;
    this.pending = 0;
    clearTimeout(this.timer);
    this.slow.set(false);
  }
}

/** A sleeping host answers with these while it starts; a second try usually lands. */
const WAKING = new Set([0, 502, 503, 504]);

export const activityInterceptor: HttpInterceptorFn = (req, next) => {
  const activity = inject(Activity);
  activity.begin();
  return next(req).pipe(
    retry({
      count: 2,
      delay: (error: unknown, attempt) => {
        if (error instanceof HttpErrorResponse && WAKING.has(error.status))
          return timer(attempt * 2500);
        throw error;
      },
    }),
    finalize(() => activity.end()),
  );
};
