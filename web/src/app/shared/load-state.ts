import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, input } from '@angular/core';
import { ResourceRef } from '@angular/core';

/** What to show while a request is out, or after it failed. Renders nothing once data is in. */
@Component({
  selector: 'app-load-state',
  template: `
    @if (resource().error(); as error) {
      <div class="notice notice-bad" role="alert">
        <strong>{{ message() }}</strong>
        <button class="btn" type="button" (click)="resource().reload()">Try again</button>
      </div>
    } @else if (resource().isLoading() && !resource().hasValue()) {
      <p class="loading" role="status">Loading…</p>
    }
  `,
})
export class LoadState {
  readonly resource = input.required<ResourceRef<unknown>>();
  protected readonly message = computed(() => {
    const error = this.resource().error();
    const cause = error?.cause ?? error;
    if (cause instanceof HttpErrorResponse) {
      if (cause.status === 404) return 'That record is not in the history.';
      if (cause.status === 429)
        return 'Too many requests in a minute. Wait a moment, then try again.';
      if (cause.status === 0) return 'The history server did not answer.';
      return `The history server answered with an error (${cause.status}).`;
    }
    return 'Something went wrong loading this.';
  });
}
