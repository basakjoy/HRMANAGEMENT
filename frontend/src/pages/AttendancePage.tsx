import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import { useAuth } from '../context/AuthContext';
import type {
  AttendanceCorrection,
  AttendanceRecord,
  AttendanceStatus,
  Employee,
  PagedResult,
} from '../types/api';

function fmtTime(utc?: string | null) {
  if (!utc) return '—';
  return new Date(utc).toLocaleString();
}

export const AttendancePage: React.FC = () => {
  const { user } = useAuth();
  const isHrOrAdmin = user?.role === 'Admin' || user?.role === 'HR';
  const isManagerOrAbove = isHrOrAdmin || user?.role === 'Manager';

  const [tab, setTab] = useState<'records' | 'corrections' | 'manual'>('records');
  const [records, setRecords] = useState<PagedResult<AttendanceRecord> | null>(null);
  const [corrections, setCorrections] = useState<PagedResult<AttendanceCorrection> | null>(null);
  const [page, setPage] = useState(1);
  const [corrPage, setCorrPage] = useState(1);
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');

  const [lat, setLat] = useState('');
  const [lon, setLon] = useState('');
  const [notes, setNotes] = useState('');

  // Correction request state
  const [corrTarget, setCorrTarget] = useState<AttendanceRecord | null>(null);
  const [reqIn, setReqIn] = useState('');
  const [reqOut, setReqOut] = useState('');
  const [corrReason, setCorrReason] = useState('');

  // Manual entry state (HR/Admin)
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [manualEmpId, setManualEmpId] = useState('');
  const [manualDate, setManualDate] = useState(new Date().toISOString().slice(0, 10));
  const [manualIn, setManualIn] = useState('');
  const [manualOut, setManualOut] = useState('');
  const [manualStatus, setManualStatus] = useState<AttendanceStatus>('Present');
  const [manualNotes, setManualNotes] = useState('');

  const [msg, setMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadRecords = useCallback(async () => {
    const params = new URLSearchParams({ page: String(page), pageSize: '15' });
    if (fromDate) params.set('fromDate', fromDate);
    if (toDate) params.set('toDate', toDate);
    const data = await apiRequest<PagedResult<AttendanceRecord>>(`/api/attendance?${params}`);
    setRecords(data);
  }, [page, fromDate, toDate]);

  const loadCorrections = useCallback(async () => {
    const data = await apiRequest<PagedResult<AttendanceCorrection>>(
      `/api/attendance/corrections?page=${corrPage}&pageSize=15`
    );
    setCorrections(data);
  }, [corrPage]);

  useEffect(() => {
    loadRecords().catch((e) => setError(e.message));
  }, [loadRecords]);

  useEffect(() => {
    if (tab === 'corrections') {
      loadCorrections().catch((e) => setError(e.message));
    }
    if (tab === 'manual' && isHrOrAdmin && employees.length === 0) {
      apiRequest<PagedResult<Employee>>('/api/employees?page=1&pageSize=100')
        .then((res) => {
          setEmployees(res.items);
          if (res.items.length > 0 && !manualEmpId) setManualEmpId(res.items[0].id);
        })
        .catch((e) => setError(e.message));
    }
  }, [tab, isHrOrAdmin, employees.length, manualEmpId, loadCorrections]);

  const useBrowserGps = () => {
    if (!navigator.geolocation) {
      setError('Geolocation is not supported by this browser.');
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setLat(String(pos.coords.latitude));
        setLon(String(pos.coords.longitude));
      },
      (err) => setError(`GPS error: ${err.message}`)
    );
  };

  const handleCheckInOut = async (type: 'check-in' | 'check-out') => {
    setError(null);
    setMsg(null);
    try {
      const payload = {
        latitude: lat ? Number(lat) : null,
        longitude: lon ? Number(lon) : null,
        notes: notes || null,
      };
      const res = await apiRequest<AttendanceRecord>(`/api/attendance/${type}`, {
        method: 'POST',
        body: JSON.stringify(payload),
      });
      setMsg(`${type === 'check-in' ? 'Checked in' : 'Checked out'} successfully (${res.status}).`);
      setNotes('');
      await loadRecords();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Action failed');
    }
  };

  const submitCorrection = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!corrTarget) return;
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/attendance/corrections', {
        method: 'POST',
        body: JSON.stringify({
          attendanceRecordId: corrTarget.id,
          requestedCheckInUtc: reqIn ? new Date(reqIn).toISOString() : null,
          requestedCheckOutUtc: reqOut ? new Date(reqOut).toISOString() : null,
          reason: corrReason,
        }),
      });
      setMsg('Correction request submitted.');
      setCorrTarget(null);
      setReqIn('');
      setReqOut('');
      setCorrReason('');
      if (tab === 'corrections') await loadCorrections();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to request correction');
    }
  };

  const reviewCorrection = async (id: string, approve: boolean) => {
    const reviewNotes = window.prompt(approve ? 'Approval notes (optional):' : 'Rejection reason (optional):') ?? undefined;
    setError(null);
    setMsg(null);
    try {
      await apiRequest(`/api/attendance/corrections/${id}/review`, {
        method: 'POST',
        body: JSON.stringify({ approve, reviewNotes }),
      });
      setMsg(`Correction ${approve ? 'approved' : 'rejected'}.`);
      await loadCorrections();
      await loadRecords();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Review failed');
    }
  };

  const submitManual = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/attendance/manual', {
        method: 'POST',
        body: JSON.stringify({
          employeeId: manualEmpId,
          date: manualDate,
          checkInUtc: manualIn ? new Date(manualIn).toISOString() : null,
          checkOutUtc: manualOut ? new Date(manualOut).toISOString() : null,
          status: manualStatus,
          notes: manualNotes || null,
        }),
      });
      setMsg('Manual attendance record created.');
      await loadRecords();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to create manual record');
    }
  };

  return (
    <div>
      <h1>Attendance</h1>
      {msg && <div className="alert success">{msg}</div>}
      {error && <div className="alert error">{error}</div>}

      <div className="card">
        <h2>Today&apos;s Check-In / Check-Out</h2>
        <div className="form-grid" style={{ marginBottom: 10 }}>
          <label>
            Latitude (optional)
            <input value={lat} onChange={(e) => setLat(e.target.value)} placeholder="e.g. 23.7949" />
          </label>
          <label>
            Longitude (optional)
            <input value={lon} onChange={(e) => setLon(e.target.value)} placeholder="e.g. 90.4143" />
          </label>
          <label>
            Notes
            <input value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Optional note" />
          </label>
        </div>
        <div className="row">
          <button className="primary" onClick={() => void handleCheckInOut('check-in')}>Check In</button>
          <button onClick={() => void handleCheckInOut('check-out')}>Check Out</button>
          <button type="button" onClick={useBrowserGps}>Use Browser GPS</button>
        </div>
      </div>

      <div className="tabs">
        <button className={tab === 'records' ? 'active' : ''} onClick={() => setTab('records')}>
          Attendance Records
        </button>
        <button className={tab === 'corrections' ? 'active' : ''} onClick={() => setTab('corrections')}>
          Corrections
        </button>
        {isHrOrAdmin && (
          <button className={tab === 'manual' ? 'active' : ''} onClick={() => setTab('manual')}>
            Manual Entry (HR)
          </button>
        )}
      </div>

      {tab === 'records' && (
        <div className="card">
          <div className="row" style={{ marginBottom: 12 }}>
            <label>
              From
              <input type="date" value={fromDate} onChange={(e) => { setFromDate(e.target.value); setPage(1); }} />
            </label>
            <label>
              To
              <input type="date" value={toDate} onChange={(e) => { setToDate(e.target.value); setPage(1); }} />
            </label>
            <button onClick={() => { setFromDate(''); setToDate(''); setPage(1); }}>Clear</button>
          </div>

          {corrTarget && (
            <form onSubmit={submitCorrection} className="card" style={{ background: 'var(--bg)' }}>
              <h3>Request Correction for {corrTarget.date}</h3>
              <div className="form-grid" style={{ marginBottom: 10 }}>
                <label>
                  Requested Check-In (local)
                  <input type="datetime-local" value={reqIn} onChange={(e) => setReqIn(e.target.value)} />
                </label>
                <label>
                  Requested Check-Out (local)
                  <input type="datetime-local" value={reqOut} onChange={(e) => setReqOut(e.target.value)} />
                </label>
                <label>
                  Reason
                  <input value={corrReason} onChange={(e) => setCorrReason(e.target.value)} required />
                </label>
              </div>
              <div className="row">
                <button type="submit" className="primary sm">Submit Correction</button>
                <button type="button" className="sm" onClick={() => setCorrTarget(null)}>Cancel</button>
              </div>
            </form>
          )}

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Employee</th>
                  <th>Status</th>
                  <th>Check-In</th>
                  <th>Check-Out</th>
                  <th>Late (m)</th>
                  <th>OT (m)</th>
                  <th>Worked (m)</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {records?.items.map((r) => (
                  <tr key={r.id}>
                    <td className="mono">{r.date}</td>
                    <td>{r.employeeName} <span className="mono muted">({r.employeeCode})</span></td>
                    <td>
                      <span className={`badge ${r.status === 'Present' ? 'ok' : r.status === 'Absent' ? 'bad' : 'warn'}`}>
                        {r.status}
                      </span>
                      {r.isMissingCheckout && <span className="badge bad" style={{ marginLeft: 4 }}>No Out</span>}
                    </td>
                    <td>{fmtTime(r.checkInUtc)}</td>
                    <td>{fmtTime(r.checkOutUtc)}</td>
                    <td>{r.lateMinutes}</td>
                    <td>{r.overtimeMinutes}</td>
                    <td>{r.workedMinutes}</td>
                    <td>
                      {r.employeeId === user?.employeeId && (
                        <button className="sm" onClick={() => setCorrTarget(r)}>Correct</button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {records && (
            <Pager page={records.page} totalPages={records.totalPages} totalCount={records.totalCount} onPageChange={setPage} />
          )}
        </div>
      )}

      {tab === 'corrections' && (
        <div className="card">
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Employee</th>
                  <th>Req Check-In</th>
                  <th>Req Check-Out</th>
                  <th>Reason</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {corrections?.items.map((c) => (
                  <tr key={c.id}>
                    <td className="mono">{c.attendanceDate}</td>
                    <td>{c.employeeName}</td>
                    <td>{fmtTime(c.requestedCheckInUtc)}</td>
                    <td>{fmtTime(c.requestedCheckOutUtc)}</td>
                    <td>{c.reason}</td>
                    <td>
                      <span className={`badge ${c.status === 'Approved' ? 'ok' : c.status === 'Rejected' ? 'bad' : 'warn'}`}>
                        {c.status}
                      </span>
                    </td>
                    <td>
                      {isManagerOrAbove && c.status === 'Pending' && c.employeeId !== user?.employeeId && (
                        <div className="row">
                          <button className="sm primary" onClick={() => void reviewCorrection(c.id, true)}>Approve</button>
                          <button className="sm danger" onClick={() => void reviewCorrection(c.id, false)}>Reject</button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {corrections && (
            <Pager page={corrections.page} totalPages={corrections.totalPages} totalCount={corrections.totalCount} onPageChange={setCorrPage} />
          )}
        </div>
      )}

      {tab === 'manual' && isHrOrAdmin && (
        <form onSubmit={submitManual} className="card">
          <h2>Create Manual Attendance Record</h2>
          <div className="form-grid" style={{ marginBottom: 12 }}>
            <label>
              Employee
              <select value={manualEmpId} onChange={(e) => setManualEmpId(e.target.value)} required>
                {employees.map((emp) => (
                  <option key={emp.id} value={emp.id}>{emp.employeeCode} - {emp.fullName}</option>
                ))}
              </select>
            </label>
            <label>
              Date
              <input type="date" value={manualDate} onChange={(e) => setManualDate(e.target.value)} required />
            </label>
            <label>
              Status
              <select value={manualStatus} onChange={(e) => setManualStatus(e.target.value as AttendanceStatus)}>
                <option value="Present">Present</option>
                <option value="Late">Late</option>
                <option value="HalfDay">HalfDay</option>
                <option value="Absent">Absent</option>
              </select>
            </label>
            <label>
              Check-In (local, optional)
              <input type="datetime-local" value={manualIn} onChange={(e) => setManualIn(e.target.value)} />
            </label>
            <label>
              Check-Out (local, optional)
              <input type="datetime-local" value={manualOut} onChange={(e) => setManualOut(e.target.value)} />
            </label>
            <label>
              Notes
              <input value={manualNotes} onChange={(e) => setManualNotes(e.target.value)} />
            </label>
          </div>
          <button type="submit" className="primary">Save Manual Record</button>
        </form>
      )}
    </div>
  );
};
