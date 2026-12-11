import { InjectionToken } from '@angular/core';

export interface AppConfig {
  /** Where the PrintHistory API lives, without a trailing slash. */
  apiBaseUrl: string;
}

export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');
