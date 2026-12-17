import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { Department, Holiday, OfficeLocation, PagedResult, Shift } from '../types/api';

export const OrganizationPage: React.FC = () => {
  const { user } = useAuth();
  const isHrOrAdmin = user?.role === 'Admin' || user?.role === 'HR';

  const [tab, setTab] = useState<'departments' | 'shifts' | 'locations' | 'holidays'>('departments');
  const [departments, setDepartments] = useState<Department[]>([]);
  const [shifts, setShifts] = useState<Shift[]>([]);
  const [locations, setLocations] = useState<OfficeLocation[]>([]);
  const [holidays, setHolidays] = useState<Holiday[]>([]);

  // Forms
  const [deptName, setDeptName] = useState('');
  const [deptCode, setDeptCode] = useState('');
  const [shiftName, setShiftName] = useState('');
  const [shiftStart, setShiftStart] = useState('09:00');
  const [shiftEnd, setShiftEnd] = useState('17:00');
  const [shiftGrace, setShiftGrace] = useState(15);
  const [locName, setLocName] = useState('');
  const [locLat, setLocLat] = useState(23.7949);
  const [locLon, setLocLon] = useState(90.4143);
  const [locRad, setLocRad] = useState(200);
  const [holName, setHolName] = useState('');
  const [holDate, setHolDate] = useState(new Date().toISOString().slice(0, 10));

  const [msg, setMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    const [d, s, l, h] = await Promise.all([
      apiRequest<PagedResult<Department>>('/api/departments?page=1&pageSize=100'),
      apiRequest<PagedResult<Shift>>('/api/shifts?page=1&pageSize=100'),
      apiRequest<PagedResult<OfficeLocation>>('/api/office-locations?page=1&pageSize=100'),
      apiRequest<PagedResult<Holiday>>('/api/holidays?page=1&pageSize=100'),
    ]);
    setDepartments(d.items);
    setShifts(s.items);
    setLocations(l.items);
    setHolidays(h.items);
  }, []);

  useEffect(() => {
    loadAll().catch((e) => setError(e.message));
  }, [loadAll]);

  const addDepartment = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/departments', {
        method: 'POST',
        body: JSON.stringify({ name: deptName, code: deptCode, description: null }),
      });
      setDeptName('');
      setDeptCode('');
      setMsg('Department created.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed');
    }
  };

  const addShift = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/shifts', {
        method: 'POST',
        body: JSON.stringify({
          name: shiftName,
          startTime: `${shiftStart}:00`,
          endTime: `${shiftEnd}:00`,
          graceMinutes: Number(shiftGrace),
          workingDays: 'DefaultSunThu',
        }),
      });
      setShiftName('');
      setMsg('Shift created.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed');
    }
  };

  const addLocation = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/office-locations', {
        method: 'POST',
        body: JSON.stringify({
          name: locName,
          latitude: Number(locLat),
          longitude: Number(locLon),
          radiusMeters: Number(locRad),
        }),
      });
      setLocName('');
      setMsg('Office location created.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed');
    }
  };

  const addHoliday = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/holidays', {
        method: 'POST',
        body: JSON.stringify({ name: holName, date: holDate, description: null }),
      });
      setHolName('');
      setMsg('Holiday created.');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed');
    }
  };

  const deleteHoliday = async (id: string) => {
    setError(null);
    try {
      await apiRequest(`/api/holidays/${id}`, { method: 'DELETE' });
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed');
    }
  };

  return (
    <div>
      <h1>Organization</h1>
      {msg && <div className="alert success">{msg}</div>}
      {error && <div className="alert error">{error}</div>}

      <div className="tabs">
        <button className={tab === 'departments' ? 'active' : ''} onClick={() => setTab('departments')}>Departments</button>
        <button className={tab === 'shifts' ? 'active' : ''} onClick={() => setTab('shifts')}>Shifts</button>
        <button className={tab === 'locations' ? 'active' : ''} onClick={() => setTab('locations')}>Office Locations</button>
        <button className={tab === 'holidays' ? 'active' : ''} onClick={() => setTab('holidays')}>Holidays</button>
      </div>

      {tab === 'departments' && (
        <div className="card">
          {isHrOrAdmin && (
            <form onSubmit={addDepartment} className="row" style={{ marginBottom: 14 }}>
              <input placeholder="Name" value={deptName} onChange={(e) => setDeptName(e.target.value)} required />
              <input placeholder="Code" value={deptCode} onChange={(e) => setDeptCode(e.target.value)} required />
              <button type="submit" className="primary">Add Department</button>
            </form>
          )}
          <table>
            <thead><tr><th>Code</th><th>Name</th><th>Status</th></tr></thead>
            <tbody>
              {departments.map((d) => (
                <tr key={d.id}>
                  <td className="mono">{d.code}</td>
                  <td>{d.name}</td>
                  <td><span className={`badge ${d.isActive ? 'ok' : 'bad'}`}>{d.isActive ? 'Active' : 'Inactive'}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'shifts' && (
        <div className="card">
          {isHrOrAdmin && (
            <form onSubmit={addShift} className="row" style={{ marginBottom: 14 }}>
              <input placeholder="Shift Name" value={shiftName} onChange={(e) => setShiftName(e.target.value)} required />
              <input type="time" value={shiftStart} onChange={(e) => setShiftStart(e.target.value)} required />
              <input type="time" value={shiftEnd} onChange={(e) => setShiftEnd(e.target.value)} required />
              <input type="number" value={shiftGrace} onChange={(e) => setShiftGrace(Number(e.target.value))} style={{ width: 80 }} />
              <button type="submit" className="primary">Add Shift</button>
            </form>
          )}
          <table>
            <thead><tr><th>Name</th><th>Start</th><th>End</th><th>Grace (m)</th><th>Working Days</th></tr></thead>
            <tbody>
              {shifts.map((s) => (
                <tr key={s.id}>
                  <td>{s.name}</td>
                  <td className="mono">{s.startTime}</td>
                  <td className="mono">{s.endTime}</td>
                  <td>{s.graceMinutes}</td>
                  <td className="mono">{s.workingDays}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'locations' && (
        <div className="card">
          {isHrOrAdmin && (
            <form onSubmit={addLocation} className="row" style={{ marginBottom: 14 }}>
              <input placeholder="Name" value={locName} onChange={(e) => setLocName(e.target.value)} required />
              <input type="number" step="any" value={locLat} onChange={(e) => setLocLat(Number(e.target.value))} required />
              <input type="number" step="any" value={locLon} onChange={(e) => setLocLon(Number(e.target.value))} required />
              <input type="number" value={locRad} onChange={(e) => setLocRad(Number(e.target.value))} style={{ width: 90 }} required />
              <button type="submit" className="primary">Add Location</button>
            </form>
          )}
          <table>
            <thead><tr><th>Name</th><th>Latitude</th><th>Longitude</th><th>Radius (m)</th></tr></thead>
            <tbody>
              {locations.map((l) => (
                <tr key={l.id}>
                  <td>{l.name}</td>
                  <td className="mono">{l.latitude}</td>
                  <td className="mono">{l.longitude}</td>
                  <td>{l.radiusMeters}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'holidays' && (
        <div className="card">
          {isHrOrAdmin && (
            <form onSubmit={addHoliday} className="row" style={{ marginBottom: 14 }}>
              <input placeholder="Holiday Name" value={holName} onChange={(e) => setHolName(e.target.value)} required />
              <input type="date" value={holDate} onChange={(e) => setHolDate(e.target.value)} required />
              <button type="submit" className="primary">Add Holiday</button>
            </form>
          )}
          <table>
            <thead><tr><th>Date</th><th>Name</th>{isHrOrAdmin && <th>Action</th>}</tr></thead>
            <tbody>
              {holidays.map((h) => (
                <tr key={h.id}>
                  <td className="mono">{h.date}</td>
                  <td>{h.name}</td>
                  {isHrOrAdmin && (
                    <td><button className="sm danger" onClick={() => void deleteHoliday(h.id)}>Delete</button></td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
};
