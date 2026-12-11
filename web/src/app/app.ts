import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Api } from './api/api';
import { Activity } from './core/activity';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <a class="skip" href="#main">Skip to content</a>
    @if (demo()) {
      <p class="demo-banner" data-testid="demo-banner">
        <strong>Demo data.</strong> Every job, label and tracking number here is generated. None of
        it is a real shipment.
      </p>
    }
    <header class="top">
      <a class="brand" routerLink="/">
        <img src="favicon.svg" alt="" width="28" height="28" />
        <span>PrintPal <b>History</b></span>
      </a>
      <nav aria-label="Sections">
        <a
          routerLink="/"
          routerLinkActive="on"
          [routerLinkActiveOptions]="{ exact: true }"
          ariaCurrentWhenActive="page"
          >Overview</a
        >
        <a routerLink="/labels" routerLinkActive="on" ariaCurrentWhenActive="page">Labels</a>
        <a routerLink="/jobs" routerLinkActive="on" ariaCurrentWhenActive="page">Jobs</a>
        <a routerLink="/printers" routerLinkActive="on" ariaCurrentWhenActive="page">Printers</a>
      </nav>
    </header>
    @if (activity.slow()) {
      <p class="waking" role="status" data-testid="waking">
        Waking the server. It sleeps when nobody is using it, and the first answer can take up to a
        minute.
      </p>
    }
    <main id="main" tabindex="-1">
      <router-outlet />
    </main>
    <footer class="foot">
      <span
        >The print history of <a href="https://github.com/parsaj-dev/PrintPal">PrintPal</a>, served
        by an ASP.NET Core API on SQL Server.</span
      >
      <a href="https://github.com/parsaj-dev/printpal-history">Source</a>
    </footer>
  `,
})
export class App {
  private readonly api = inject(Api);
  protected readonly activity = inject(Activity);

  /** The newest job says whether this is a demo: the API marks every generated row. */
  private readonly newest = rxResource({ stream: () => this.api.jobs({ pageSize: '1' }) });
  protected readonly demo = computed(
    () => this.newest.hasValue() && this.newest.value().items[0]?.isDemo === true,
  );
}
