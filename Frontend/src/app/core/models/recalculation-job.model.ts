export type RecalculationJobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';

export interface RecalculationJob {
  id: string;
  status: RecalculationJobStatus;
  totalUsers: number;
  processedUsers: number;
  failedUsers: number;
  startedAt: string;
  completedAt?: string;
  errorMessage?: string;
  startedByUserId: string;
}

export type CsvExportJobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';

export interface CsvExportJob {
  id: string;
  status: CsvExportJobStatus;
  startedAt: string;
  completedAt?: string;
  errorMessage?: string;
  startedByUserId: string;
  fileName: string;
  /** First exported club day (yyyy-MM-dd), absent for no lower bound. */
  from?: string | null;
  /** Last exported club day (yyyy-MM-dd), absent for no upper bound. */
  to?: string | null;
}
