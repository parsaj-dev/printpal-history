import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../core/config';
import { Facets, JobDetail, JobSummary, Label, Paged, Printer, StatsSummary } from './models';

type Params = Record<string, string>;

/** Read-only client for the PrintHistory API. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);
  private readonly base = inject(APP_CONFIG).apiBaseUrl;

  labels(params: Params): Observable<Paged<Label>> {
    return this.http.get<Paged<Label>>(`${this.base}/api/labels`, { params });
  }

  label(id: string): Observable<Label> {
    return this.http.get<Label>(`${this.base}/api/labels/${encodeURIComponent(id)}`);
  }

  jobs(params: Params): Observable<Paged<JobSummary>> {
    return this.http.get<Paged<JobSummary>>(`${this.base}/api/jobs`, { params });
  }

  job(id: string): Observable<JobDetail> {
    return this.http.get<JobDetail>(`${this.base}/api/jobs/${encodeURIComponent(id)}`);
  }

  printers(): Observable<Printer[]> {
    return this.http.get<Printer[]>(`${this.base}/api/printers`);
  }

  facets(): Observable<Facets> {
    return this.http.get<Facets>(`${this.base}/api/facets`);
  }

  stats(params: Params): Observable<StatsSummary> {
    return this.http.get<StatsSummary>(`${this.base}/api/stats/summary`, { params });
  }

  thumbnailUrl(labelId: number): string {
    return `${this.base}/api/labels/${labelId}/thumbnail`;
  }
}
