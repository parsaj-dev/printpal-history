import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { APP_CONFIG, AppConfig } from './app/core/config';

// The API address is read at start from config.json, so one build runs anywhere:
// the deploy writes that file, nothing is compiled in.
async function start(): Promise<void> {
  const response = await fetch('config.json', { cache: 'no-store' });
  const config = (await response.json()) as AppConfig;
  config.apiBaseUrl = config.apiBaseUrl.replace(/\/+$/, '');
  await bootstrapApplication(App, {
    ...appConfig,
    providers: [...appConfig.providers, { provide: APP_CONFIG, useValue: config }],
  });
}

start().catch((err) => {
  console.error(err);
  document.body.insertAdjacentHTML(
    'beforeend',
    '<p style="padding:2rem;font-family:sans-serif">The app could not start. Reload to try again.</p>',
  );
});
