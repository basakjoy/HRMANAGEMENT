import React, { useCallback, useEffect, useState } from 'react';
import { apiDownload, apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import { useAuth } from '../context/AuthContext';
import type { PagedResult, PayrollRun, Payslip } from '../types/api';

export const PayrollPage: React.FC = () => {
  const { user } = useAuth();
  const isHrOrAdmin = user?.role === 'Admin' || user?.role === 'HR';
  const now = new Date();

  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() === 0 ? 12 : now.getMonth());
  const [runs, setRuns] = useState<PagedResult<PayrollRun> | null>(null);
  const [payslips, setPayslips] = useState<PagedResult<Payslip> | null>(null);
  const [runPage, setRunPage] = useState(1);
  const [slipPage, setSlipPage] = useState(1);

  const [msg, setMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadRuns = useCallback(async () => {
    if (!isHrOrAdmin) return;
    const data = await apiRequest<PagedResult<PayrollRun>>(`/api/payroll/runs?page=${runPage}&pageSize=10`);
    setRuns(data);
  }, [isHrOrAdmin, runPage]);

  const loadPayslips = useCallback(async () => {
    const data = await apiRequest<PagedResult<Payslip>>(
      `/api/payroll/payslips?page=${slipPage}&pageSize=15&year=${year}&month=${month}`
    );
    setPayslips(data);
  }, [slipPage, year, month]);

  useEffect(() => {
    loadRuns().catch((e) => setError(e.message));
  }, [loadRuns]);

  useEffect(() => {
    loadPayslips().catch((e) => setError(e.message));
  }, [loadPayslips]);

  const handleGenerate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      const run = await apiRequest<PayrollRun>('/api/payroll/runs', {
        method: 'POST',
        body: JSON.stringify({ year, month }),
      });
      setMsg(`Generated draft payroll for ${run.year}-${String(run.month).padStart(2, '0')} (${run.payslipCount} payslips).`);
      await loadRuns();
      await loadPayslips();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Payroll generation failed');
    }
  };

  const handleFinalize = async (id: string) => {
    setError(null);
    setMsg(null);
    try {
      const run = await apiRequest<PayrollRun>(`/api/payroll/runs/${id}/finalize`, { method: 'POST' });
      setMsg(`Finalized payroll for ${run.year}-${String(run.month).padStart(2, '0')}.`);
      await loadRuns();
      await loadPayslips();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Finalize failed');
    }
  };

  const handleDownloadPdf = async (p: Payslip) => {
    setError(null);
    try {
      await apiDownload(
        `/api/payroll/payslips/${p.id}/pdf`,
        `payslip-${p.employeeCode}-${p.year}-${String(p.month).padStart(2, '0')}.pdf`
      );
    } catch (e) {
      setError(e instanceof Error ? e.message : 'PDF download failed');
    }
  };

  return (
    <div>
      <h1>Payroll &amp; Payslips</h1>
      {msg && <div className="alert success">{msg}</div>}
      {error && <div className="alert error">{error}</div>}

      {isHrOrAdmin && (
        <div className="card">
          <h2>Payroll Runs (HR / Admin)</h2>
          <form onSubmit={handleGenerate} className="row" style={{ marginBottom: 14 }}>
            <label>
              Year
              <input type="number" value={year} onChange={(e) => setYear(Number(e.target.value))} style={{ width: 90 }} />
            </label>
            <label>
              Month
              <select value={month} onChange={(e) => setMonth(Number(e.target.value))}>
                {Array.from({ length: 12 }, (_, i) => i + 1).map((m) => (
                  <option key={m} value={m}>Month {m}</option>
                ))}
              </select>
            </label>
            <button type="submit" className="primary" style={{ alignSelf: 'flex-end' }}>
              Generate / Regenerate Draft
            </button>
          </form>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Period</th>
                  <th>Status</th>
                  <th>Payslips</th>
                  <th>Total Net Pay</th>
                  <th>Generated</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {runs?.items.map((r) => (
                  <tr key={r.id}>
                    <td className="mono">{r.year}-{String(r.month).padStart(2, '0')}</td>
                    <td>
                      <span className={`badge ${r.status === 'Finalized' ? 'ok' : 'warn'}`}>{r.status}</span>
                    </td>
                    <td>{r.payslipCount}</td>
                    <td>{r.totalNetPay.toLocaleString()}</td>
                    <td>{new Date(r.generatedAtUtc).toLocaleString()}</td>
                    <td>
                      {r.status === 'Draft' && (
                        <button className="sm primary" onClick={() => void handleFinalize(r.id)}>Finalize</button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {runs && (
            <Pager page={runs.page} totalPages={runs.totalPages} totalCount={runs.totalCount} onPageChange={setRunPage} />
          )}
        </div>
      )}

      <div className="card">
        <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
          <h2 style={{ margin: 0 }}>Payslips</h2>
          <div className="row">
            <input type="number" value={year} onChange={(e) => { setYear(Number(e.target.value)); setSlipPage(1); }} style={{ width: 90 }} />
            <select value={month} onChange={(e) => { setMonth(Number(e.target.value)); setSlipPage(1); }}>
              {Array.from({ length: 12 }, (_, i) => i + 1).map((m) => (
                <option key={m} value={m}>Month {m}</option>
              ))}
            </select>
          </div>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Employee</th>
                <th>Period</th>
                <th>Status</th>
                <th>Worked/WorkDays</th>
                <th>OT Pay</th>
                <th>Gross</th>
                <th>Deductions</th>
                <th>Net Pay</th>
                <th>PDF</th>
              </tr>
            </thead>
            <tbody>
              {payslips?.items.map((p) => (
                <tr key={p.id}>
                  <td>{p.employeeName} <span className="mono muted">({p.employeeCode})</span></td>
                  <td className="mono">{p.year}-{String(p.month).padStart(2, '0')}</td>
                  <td><span className={`badge ${p.runStatus === 'Finalized' ? 'ok' : 'warn'}`}>{p.runStatus}</span></td>
                  <td>{p.workedDays} / {p.totalWorkingDays}</td>
                  <td>{p.overtimePay.toLocaleString()}</td>
                  <td>{p.grossPay.toLocaleString()}</td>
                  <td>{p.totalDeductions.toLocaleString()}</td>
                  <td><strong>{p.netPay.toLocaleString()}</strong></td>
                  <td>
                    <button className="sm" onClick={() => void handleDownloadPdf(p)}>Download PDF</button>
                  </td>
                </tr>
              ))}
              {payslips?.items.length === 0 && (
                <tr><td colSpan={9} className="muted">No payslips found for this period.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        {payslips && (
          <Pager page={payslips.page} totalPages={payslips.totalPages} totalCount={payslips.totalCount} onPageChange={setSlipPage} />
        )}
      </div>
    </div>
  );
};
