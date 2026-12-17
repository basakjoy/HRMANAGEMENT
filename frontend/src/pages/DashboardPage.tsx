import React, { useEffect, useState } from 'react';
import { apiDownload, apiRequest } from '../api/client';
import type { DashboardReport, MonthlyAttendanceSummary } from '../types/api';

export const DashboardPage: React.FC = () => {
  const now = new Date();
  const [dashboard, setDashboard] = useState<DashboardReport | null>(null);
  const [summary, setSummary] = useState<MonthlyAttendanceSummary[]>([]);
  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() + 1);
  const [error, setError] = useState<string | null>(null);
  const [exporting, setExporting] = useState(false);

  useEffect(() => {
    apiRequest<DashboardReport>('/api/reports/dashboard')
      .then(setDashboard)
      .catch((e) => setError(e instanceof Error ? e.message : 'Failed to load dashboard'));
  }, []);

  const loadMonthly = async () => {
    setError(null);
    try {
      const data = await apiRequest<MonthlyAttendanceSummary[]>(
        `/api/reports/attendance/monthly?year=${year}&month=${month}`
      );
      setSummary(data);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to load monthly summary');
    }
  };

  useEffect(() => {
    void loadMonthly();
  }, [year, month]);

  const handleExport = async () => {
    setExporting(true);
    setError(null);
    try {
      await apiDownload(
        `/api/reports/attendance/monthly/export?year=${year}&month=${month}`,
        `attendance-${year}-${String(month).padStart(2, '0')}.xlsx`
      );
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Export failed');
    } finally {
      setExporting(false);
    }
  };

  return (
    <div>
      <h1>Dashboard {dashboard ? `(${dashboard.date})` : ''}</h1>
      {error && <div className="alert error">{error}</div>}

      {dashboard && (
        <>
          <div className="grid-4">
            <div className="stat-box">
              <div className="stat-label">Headcount</div>
              <div className="stat-value">{dashboard.headcount}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">Checked In Today</div>
              <div className="stat-value">{dashboard.checkedInToday}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">Late Today</div>
              <div className="stat-value">{dashboard.lateToday}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">On Leave Today</div>
              <div className="stat-value">{dashboard.onLeaveToday}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">Not Yet Checked In</div>
              <div className="stat-value">{dashboard.notYetCheckedInToday}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">Pending Leave Approvals</div>
              <div className="stat-value">{dashboard.pendingLeaveApprovals}</div>
            </div>
            <div className="stat-box">
              <div className="stat-label">Pending Corrections</div>
              <div className="stat-value">{dashboard.pendingCorrectionApprovals}</div>
            </div>
          </div>

          <div className="card">
            <h2>7-Day Attendance Trend</h2>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Date</th>
                    <th>Present</th>
                    <th>Late</th>
                    <th>Absent</th>
                    <th>On Leave</th>
                  </tr>
                </thead>
                <tbody>
                  {dashboard.sevenDayTrend.map((d) => (
                    <tr key={d.date}>
                      <td className="mono">{d.date}</td>
                      <td>{d.present}</td>
                      <td>{d.late}</td>
                      <td>{d.absent}</td>
                      <td>{d.onLeave}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <h2>Department Breakdown</h2>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Department</th>
                    <th>Headcount</th>
                    <th>Checked In</th>
                    <th>Late</th>
                    <th>On Leave</th>
                  </tr>
                </thead>
                <tbody>
                  {dashboard.departmentBreakdown.map((b) => (
                    <tr key={b.departmentId}>
                      <td>{b.departmentName}</td>
                      <td>{b.headcount}</td>
                      <td>{b.checkedInToday}</td>
                      <td>{b.lateToday}</td>
                      <td>{b.onLeaveToday}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      <div className="card">
        <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
          <h2 style={{ margin: 0 }}>Monthly Attendance Summary</h2>
          <div className="row">
            <input
              type="number"
              value={year}
              onChange={(e) => setYear(Number(e.target.value))}
              style={{ width: 90 }}
            />
            <select value={month} onChange={(e) => setMonth(Number(e.target.value))}>
              {Array.from({ length: 12 }, (_, i) => i + 1).map((m) => (
                <option key={m} value={m}>Month {m}</option>
              ))}
            </select>
            <button onClick={() => void loadMonthly()}>Refresh</button>
            <button className="primary" onClick={() => void handleExport()} disabled={exporting}>
              {exporting ? 'Exporting...' : 'Export Excel (.xlsx)'}
            </button>
          </div>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Code</th>
                <th>Employee</th>
                <th>Department</th>
                <th>Working Days</th>
                <th>Worked</th>
                <th>Absent</th>
                <th>Paid Leave</th>
                <th>Unpaid Leave</th>
                <th>Late</th>
                <th>Overtime (min)</th>
              </tr>
            </thead>
            <tbody>
              {summary.map((s) => (
                <tr key={s.employeeId}>
                  <td className="mono">{s.employeeCode}</td>
                  <td>{s.employeeName}</td>
                  <td>{s.departmentName}</td>
                  <td>{s.totalWorkingDays}</td>
                  <td>{s.workedDays}</td>
                  <td>{s.absentDays}</td>
                  <td>{s.paidLeaveDays}</td>
                  <td>{s.unpaidLeaveDays}</td>
                  <td>{s.lateArrivals}</td>
                  <td>{s.totalOvertimeMinutes}</td>
                </tr>
              ))}
              {summary.length === 0 && (
                <tr><td colSpan={10} className="muted">No records for selected period.</td></tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};
