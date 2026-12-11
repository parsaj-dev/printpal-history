// Mirrors src/PrintHistory.Contracts/Responses.cs. Enums travel as their names.

export type LabelKind = 'Label' | 'Document';
export type LabelStatus = 'Printed' | 'Failed';
export type JobStatus = 'Completed' | 'PartiallyFailed' | 'Failed';
export type SortOrder = 'Newest' | 'Oldest';

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PrinterRef {
  id: number;
  name: string;
}

export interface JobSummary {
  id: number;
  station: string;
  sourceName: string;
  submittedAt: string;
  status: JobStatus;
  isDemo: boolean;
  labelCount: number;
  failedCount: number;
  carriers: string[];
  printers: string[];
}

export interface Label {
  id: number;
  jobId: number;
  sourceName: string;
  station: string;
  submittedAt: string;
  isDemo: boolean;
  pageIndex: number;
  regionIndex: number;
  kind: LabelKind;
  carrier: string;
  tracking: string | null;
  printer: PrinterRef;
  copies: number;
  widthPx: number;
  heightPx: number;
  dpi: number;
  status: LabelStatus;
  error: string | null;
  hasThumbnail: boolean;
}

export interface JobDetail {
  id: number;
  station: string;
  clientJobId: string | null;
  sourceName: string;
  submittedAt: string;
  receivedAt: string;
  status: JobStatus;
  isDemo: boolean;
  labels: Label[];
}

export interface Printer {
  id: number;
  name: string;
  firstSeenAt: string;
  lastSeenAt: string;
  labelCount: number;
  failedCount: number;
}

export interface Facets {
  carriers: string[];
  stations: string[];
  printers: PrinterRef[];
}

export interface NamedCount {
  name: string;
  count: number;
}

export interface DayCount {
  date: string;
  printed: number;
  failed: number;
}

export interface StatsSummary {
  from: string | null;
  to: string | null;
  jobs: number;
  labels: number;
  printed: number;
  failed: number;
  copies: number;
  byCarrier: NamedCount[];
  byPrinter: NamedCount[];
  byDay: DayCount[];
}
