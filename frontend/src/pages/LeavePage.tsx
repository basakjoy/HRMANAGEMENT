import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import { useAuth } from '../context/AuthContext';
import type {
  LeaveBalance,
  LeaveRequest,
  LeaveType,
  PagedResult,
  TeamLeaveCalendarItem,
} from '../types/api';

export const LeavePage: React.FC = () => {
  const { user } = useAuth();
  const isHrOrAdmin = user?.role === 'Admin' || user?.role === 'HR';
  const isManagerOrAbove = isHrOrAdmin || user?.role === 'Manager';

  const [tab, setTab] = useState<'requests' | 'balances' | 'calendar' | 'types'>('requests');
  const [types, setTypes] = useState<LeaveType[]>([]);
  const [balances, setBalances] = useState<LeaveBalance[]>([]);
  const [requests, setRequests] = useState<PagedResult<LeaveRequest> | null>(null);
  const [calendar, setCalendar] = useState<TeamLeaveCalendarItem[]>([]);
  const [page, setPage] = useState(1);

  const todayStr = new Date().toISOString().slice(0, 10);
  const [calFrom, setCalFrom] = useState(todayStr);
  const [calTo, setCalTo] = useState(new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10));

  // Apply leave form
  const [leaveTypeId, setLeaveTypeId] = useState('');
  const [startDate, setStartDate] = useState(todayStr);
  const [endDate, setEndDate] = useState(todayStr);
  const [isHalfDay, setIsHalfDay] = useState(false);
  const [reason, setReason] = useState('');

  // Create leave type form (HR/Admin)
  const [ltName, setLtName] = useState('');
  const [ltCode, setLtCode] = useState('');
  const [ltDays, setLtDays] = useState(10);
  const [ltPaid, setLtPaid] = useState(true);
  const [ltCarry, setLtCarry] = useState(0);

  const [msg, setMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadTypes = useCallback(async () => {
    const data = await apiRequest<LeaveType[]>('/api/leave/types');
    setTypes(data);
    if (data.length > 0 && !leaveTypeId) setLeaveTypeId(data[0].id);
  }, [leaveTypeId]);

  const loadRequests = useCallback(async () => {
    const data = await apiRequest<PagedResult<LeaveRequest>>(`/api/leave/requests?page=${page}&pageSize=15`);
    setRequests(data);
  }, [page]);

  const loadBalances = useCallback(async () => {
    const data = await apiRequest<LeaveBalance[]>('/api/leave/balances');
    setBalances(data);
  }, []);

  const loadCalendar = useCallback(async () => {
    const data = await apiRequest<TeamLeaveCalendarItem[]>(
      `/api/leave/calendar?fromDate=${calFrom}&toDate=${calTo}`
    );
    setCalendar(data);
  }, [calFrom, calTo]);

  useEffect(() => {
    loadTypes().catch((e) => setError(e.message));
    loadRequests().catch((e) => setError(e.message));
  }, [loadTypes, loadRequests]);

  useEffect(() => {
    if (tab === 'balances') loadBalances().catch((e) => setError(e.message));
    if (tab === 'calendar') loadCalendar().catch((e) => setError(e.message));
  }, [tab, loadBalances, loadCalendar]);

  const handleApply = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/leave/requests', {
        method: 'POST',
        body: JSON.stringify({
          leaveTypeId,
          startDate,
          endDate: isHalfDay ? startDate : endDate,
          isHalfDay,
          reason,
        }),
      });
      setMsg('Leave request submitted.');
      setReason('');
      await loadRequests();
      if (tab === 'balances') await loadBalances();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to submit leave');
    }
  };

  const handleReview = async (id: string, approve: boolean) => {
    const reviewNotes = window.prompt(approve ? 'Approval notes (optional):' : 'Rejection reason (optional):') ?? undefined;
    setError(null);
    setMsg(null);
    try {
      await apiRequest(`/api/leave/requests/${id}/review`, {
        method: 'POST',
        body: JSON.stringify({ approve, reviewNotes }),
      });
      setMsg(`Leave request ${approve ? 'approved' : 'rejected'}.`);
      await loadRequests();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Review failed');
    }
  };

  const handleCancel = async (id: string) => {
    setError(null);
    setMsg(null);
    try {
      await apiRequest(`/api/leave/requests/${id}/cancel`, { method: 'POST' });
      setMsg('Leave request cancelled.');
      await loadRequests();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Cancel failed');
    }
  };

  const handleCreateType = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/leave/types', {
        method: 'POST',
        body: JSON.stringify({
          name: ltName,
          code: ltCode,
          annualEntitlementDays: Number(ltDays),
          isPaid: ltPaid,
          carryForwardLimit: Number(ltCarry),
        }),
      });
      setMsg('Leave type created.');
      setLtName('');
      setLtCode('');
      await loadTypes();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to create leave type');
    }
  };

  return (
    <div>
      <h1>Leave Management</h1>
      {msg && <div className="alert success">{msg}</div>}
      {error && <div className="alert error">{error}</div>}

      <form onSubmit={handleApply} className="card">
        <h2>Apply for Leave</h2>
        <div className="form-grid" style={{ marginBottom: 12 }}>
          <label>
            Leave Type
            <select value={leaveTypeId} onChange={(e) => setLeaveTypeId(e.target.value)} required>
              {types.map((t) => (
                <option key={t.id} value={t.id}>{t.name} ({t.isPaid ? 'Paid' : 'Unpaid'})</option>
              ))}
            </select>
          </label>
          <label>
            Start Date
            <input type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} required />
          </label>
          <label>
            End Date
            <input
              type="date"
              value={isHalfDay ? startDate : endDate}
              disabled={isHalfDay}
              onChange={(e) => setEndDate(e.target.value)}
              required
            />
          </label>
          <label>
            Half Day
            <input
              type="checkbox"
              checked={isHalfDay}
              onChange={(e) => setIsHalfDay(e.target.checked)}
              style={{ width: 18, height: 18 }}
            />
          </label>
          <label>
            Reason
            <input value={reason} onChange={(e) => setReason(e.target.value)} required />
          </label>
        </div>
        <button type="submit" className="primary">Submit Request</button>
      </form>

      <div className="tabs">
        <button className={tab === 'requests' ? 'active' : ''} onClick={() => setTab('requests')}>Requests</button>
        <button className={tab === 'balances' ? 'active' : ''} onClick={() => setTab('balances')}>My Balances</button>
        <button className={tab === 'calendar' ? 'active' : ''} onClick={() => setTab('calendar')}>Team Calendar</button>
        {isHrOrAdmin && (
          <button className={tab === 'types' ? 'active' : ''} onClick={() => setTab('types')}>Leave Types</button>
        )}
      </div>

      {tab === 'requests' && (
        <div className="card">
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Dates</th>
                  <th>Days</th>
                  <th>Reason</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {requests?.items.map((r) => (
                  <tr key={r.id}>
                    <td>{r.employeeName} <span className="mono muted">({r.employeeCode})</span></td>
                    <td>{r.leaveTypeName}</td>
                    <td className="mono">{r.startDate} to {r.endDate} {r.isHalfDay ? '(Half)' : ''}</td>
                    <td>{r.totalDays}</td>
                    <td>{r.reason}</td>
                    <td>
                      <span className={`badge ${r.status === 'Approved' ? 'ok' : r.status === 'Rejected' || r.status === 'Cancelled' ? 'bad' : 'warn'}`}>
                        {r.status}
                      </span>
                    </td>
                    <td>
                      <div className="row">
                        {isManagerOrAbove && r.status === 'Pending' && r.employeeId !== user?.employeeId && (
                          <>
                            <button className="sm primary" onClick={() => void handleReview(r.id, true)}>Approve</button>
                            <button className="sm danger" onClick={() => void handleReview(r.id, false)}>Reject</button>
                          </>
                        )}
                        {(r.status === 'Pending' || r.status === 'Approved') &&
                          (r.employeeId === user?.employeeId || isHrOrAdmin) && (
                            <button className="sm" onClick={() => void handleCancel(r.id)}>Cancel</button>
                          )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {requests && (
            <Pager page={requests.page} totalPages={requests.totalPages} totalCount={requests.totalCount} onPageChange={setPage} />
          )}
        </div>
      )}

      {tab === 'balances' && (
        <div className="card">
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Leave Type</th>
                  <th>Year</th>
                  <th>Entitled</th>
                  <th>Carried Forward</th>
                  <th>Used</th>
                  <th>Remaining</th>
                </tr>
              </thead>
              <tbody>
                {balances.map((b) => (
                  <tr key={b.id}>
                    <td>{b.leaveTypeName} ({b.isPaid ? 'Paid' : 'Unpaid'})</td>
                    <td>{b.year}</td>
                    <td>{b.entitledDays}</td>
                    <td>{b.carriedForwardDays}</td>
                    <td>{b.usedDays}</td>
                    <td><strong>{b.remainingDays}</strong></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'calendar' && (
        <div className="card">
          <div className="row" style={{ marginBottom: 12 }}>
            <label>From <input type="date" value={calFrom} onChange={(e) => setCalFrom(e.target.value)} /></label>
            <label>To <input type="date" value={calTo} onChange={(e) => setCalTo(e.target.value)} /></label>
            <button onClick={() => void loadCalendar()}>Refresh</button>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Leave Type</th>
                  <th>Start</th>
                  <th>End</th>
                  <th>Days</th>
                </tr>
              </thead>
              <tbody>
                {calendar.map((c) => (
                  <tr key={c.leaveRequestId}>
                    <td>{c.employeeName}</td>
                    <td>{c.leaveTypeName}</td>
                    <td className="mono">{c.startDate}</td>
                    <td className="mono">{c.endDate}</td>
                    <td>{c.totalDays} {c.isHalfDay ? '(Half)' : ''}</td>
                  </tr>
                ))}
                {calendar.length === 0 && <tr><td colSpan={5} className="muted">No approved leaves in range.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'types' && isHrOrAdmin && (
        <div className="card">
          <form onSubmit={handleCreateType} style={{ marginBottom: 16 }}>
            <h3>Create Leave Type</h3>
            <div className="form-grid" style={{ marginBottom: 10 }}>
              <label>Name <input value={ltName} onChange={(e) => setLtName(e.target.value)} required /></label>
              <label>Code <input value={ltCode} onChange={(e) => setLtCode(e.target.value)} required /></label>
              <label>Annual Days <input type="number" value={ltDays} onChange={(e) => setLtDays(Number(e.target.value))} required /></label>
              <label>Carry Forward Limit <input type="number" value={ltCarry} onChange={(e) => setLtCarry(Number(e.target.value))} required /></label>
              <label>Paid <input type="checkbox" checked={ltPaid} onChange={(e) => setLtPaid(e.target.checked)} style={{ width: 18, height: 18 }} /></label>
            </div>
            <button type="submit" className="primary">Add Leave Type</button>
          </form>
          <table>
            <thead>
              <tr><th>Code</th><th>Name</th><th>Entitlement</th><th>Paid</th><th>Carry Forward</th></tr>
            </thead>
            <tbody>
              {types.map((t) => (
                <tr key={t.id}>
                  <td className="mono">{t.code}</td>
                  <td>{t.name}</td>
                  <td>{t.annualEntitlementDays}</td>
                  <td>{t.isPaid ? 'Yes' : 'No'}</td>
                  <td>{t.carryForwardLimit}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
};
