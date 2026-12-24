/** One technician in a month. The amounts are in EUR, the average is in hours with one decimal. */
export interface MonthlyReportRow {
  technicianId: string;
  technicianName: string;
  completed: number;
  /** Null when the technician completed nothing in the month. */
  averageHours: number | null;
  late: number;
  labourTotal: number;
  partsTotal: number;
}

/** The server names the month, because without a month in the request it picks the company's. */
export interface MonthlyReport {
  year: number;
  month: number;
  rows: MonthlyReportRow[];
}

export interface Month {
  year: number;
  month: number;
}
