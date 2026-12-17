import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import { useAuth } from '../context/AuthContext';
import type {
  Department,
  Employee,
  OfficeLocation,
  PagedResult,
  Role,
  Shift,
} from '../types/api';

export const EmployeesPage: React.FC = () => {
  const { user } = useAuth();
  const isAdmin = user?.role === 'Admin';
  const isHrOrAdmin = isAdmin || user?.role === 'HR';

  const [employees, setEmployees] = useState<PagedResult<Employee> | null>(null);
  const [departments, setDepartments] = useState<Department[]>([]);
  const [shifts, setShifts] = useState<Shift[]>([]);
  const [locations, setLocations] = useState<OfficeLocation[]>([]);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [showCreate, setShowCreate] = useState(false);

  // Create employee form
  const [code, setCode] = useState('');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [designation, setDesignation] = useState('');
  const [deptId, setDeptId] = useState('');
  const [managerId, setManagerId] = useState('');
  const [shiftId, setShiftId] = useState('');
  const [locId, setLocId] = useState('');
  const [joinDate, setJoinDate] = useState(new Date().toISOString().slice(0, 10));
  const [baseSalary, setBaseSalary] = useState(50000);
  const [allowances, setAllowances] = useState(5000);
  const [password, setPassword] = useState('Demo@12345');
  const [role, setRole] = useState<Role>('Employee');

  const [msg, setMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadEmployees = useCallback(async () => {
    const params = new URLSearchParams({ page: String(page), pageSize: '15' });
    if (search.trim()) params.set('search', search.trim());
    const data = await apiRequest<PagedResult<Employee>>(`/api/employees?${params}`);
    setEmployees(data);
  }, [page, search]);

  useEffect(() => {
    loadEmployees().catch((e) => setError(e.message));
  }, [loadEmployees]);

  useEffect(() => {
    if (!isHrOrAdmin) return;
    Promise.all([
      apiRequest<PagedResult<Department>>('/api/departments?page=1&pageSize=100'),
      apiRequest<PagedResult<Shift>>('/api/shifts?page=1&pageSize=100'),
      apiRequest<PagedResult<OfficeLocation>>('/api/office-locations?page=1&pageSize=100'),
    ])
      .then(([d, s, l]) => {
        setDepartments(d.items);
        setShifts(s.items);
        setLocations(l.items);
        if (d.items[0] && !deptId) setDeptId(d.items[0].id);
        if (s.items[0] && !shiftId) setShiftId(s.items[0].id);
        if (l.items[0] && !locId) setLocId(l.items[0].id);
      })
      .catch(() => {
        // ignore
      });
  }, [isHrOrAdmin, deptId, shiftId, locId]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMsg(null);
    try {
      await apiRequest('/api/employees', {
        method: 'POST',
        body: JSON.stringify({
          employeeCode: code,
          firstName,
          lastName,
          email,
          phone: phone || null,
          designation,
          departmentId: deptId,
          managerId: managerId || null,
          shiftId,
          officeLocationId: locId || null,
          joinDate,
          baseSalary: Number(baseSalary),
          allowances: Number(allowances),
          password,
          role,
        }),
      });
      setMsg(`Employee ${code} created.`);
      setShowCreate(false);
      setCode('');
      setFirstName('');
      setLastName('');
      setEmail('');
      setDesignation('');
      await loadEmployees();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create employee');
    }
  };

  const handleDeactivate = async (emp: Employee) => {
    if (!window.confirm(`Deactivate ${emp.fullName} (${emp.employeeCode})?`)) return;
    setError(null);
    setMsg(null);
    try {
      await apiRequest(`/api/employees/${emp.id}/deactivate`, { method: 'POST' });
      setMsg(`Deactivated ${emp.fullName}.`);
      await loadEmployees();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Deactivate failed');
    }
  };

  return (
    <div>
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
        <h1 style={{ margin: 0 }}>Employees</h1>
        {isHrOrAdmin && (
          <button className="primary" onClick={() => setShowCreate((v) => !v)}>
            {showCreate ? 'Close Form' : '+ New Employee'}
          </button>
        )}
      </div>

      {msg && <div className="alert success">{msg}</div>}
      {error && <div className="alert error">{error}</div>}

      {showCreate && isHrOrAdmin && (
        <form onSubmit={handleCreate} className="card">
          <h2>Create Employee &amp; Account</h2>
          <div className="form-grid" style={{ marginBottom: 12 }}>
            <label>Code <input value={code} onChange={(e) => setCode(e.target.value)} required /></label>
            <label>First Name <input value={firstName} onChange={(e) => setFirstName(e.target.value)} required /></label>
            <label>Last Name <input value={lastName} onChange={(e) => setLastName(e.target.value)} required /></label>
            <label>Email <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></label>
            <label>Phone <input value={phone} onChange={(e) => setPhone(e.target.value)} /></label>
            <label>Designation <input value={designation} onChange={(e) => setDesignation(e.target.value)} required /></label>
            <label>
              Department
              <select value={deptId} onChange={(e) => setDeptId(e.target.value)} required>
                {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
              </select>
            </label>
            <label>
              Manager (optional)
              <select value={managerId} onChange={(e) => setManagerId(e.target.value)}>
                <option value="">None</option>
                {employees?.items.map((m) => <option key={m.id} value={m.id}>{m.fullName} ({m.employeeCode})</option>)}
              </select>
            </label>
            <label>
              Shift
              <select value={shiftId} onChange={(e) => setShiftId(e.target.value)} required>
                {shifts.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
              </select>
            </label>
            <label>
              Office Location
              <select value={locId} onChange={(e) => setLocId(e.target.value)}>
                <option value="">None</option>
                {locations.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
              </select>
            </label>
            <label>Join Date <input type="date" value={joinDate} onChange={(e) => setJoinDate(e.target.value)} required /></label>
            <label>Base Salary <input type="number" value={baseSalary} onChange={(e) => setBaseSalary(Number(e.target.value))} required /></label>
            <label>Allowances <input type="number" value={allowances} onChange={(e) => setAllowances(Number(e.target.value))} required /></label>
            <label>Password <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} minLength={8} required /></label>
            <label>
              Role
              <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
                <option value="Employee">Employee</option>
                <option value="Manager">Manager</option>
                {isAdmin && <option value="HR">HR</option>}
                {isAdmin && <option value="Admin">Admin</option>}
              </select>
            </label>
          </div>
          <button type="submit" className="primary">Create Employee</button>
        </form>
      )}

      <div className="card">
        <div className="row" style={{ marginBottom: 12 }}>
          <input
            placeholder="Search name, code, email..."
            value={search}
            onChange={(e) => { setSearch(e.target.value); setPage(1); }}
            style={{ width: 260 }}
          />
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
                <th>Email</th>
                <th>Department</th>
                <th>Designation</th>
                <th>Manager</th>
                <th>Role</th>
                <th>Salary</th>
                <th>Status</th>
                {isHrOrAdmin && <th>Actions</th>}
              </tr>
            </thead>
            <tbody>
              {employees?.items.map((e) => (
                <tr key={e.id}>
                  <td className="mono">{e.employeeCode}</td>
                  <td>{e.fullName}</td>
                  <td>{e.email}</td>
                  <td>{e.departmentName}</td>
                  <td>{e.designation}</td>
                  <td>{e.managerName || '—'}</td>
                  <td><span className="badge">{e.role || '—'}</span></td>
                  <td>
                    {e.baseSalary != null
                      ? `${e.baseSalary.toLocaleString()} (+${(e.allowances ?? 0).toLocaleString()})`
                      : <span className="muted">Hidden</span>}
                  </td>
                  <td>
                    <span className={`badge ${e.isActive ? 'ok' : 'bad'}`}>
                      {e.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                  {isHrOrAdmin && (
                    <td>
                      {e.isActive && (
                        <button className="sm danger" onClick={() => void handleDeactivate(e)}>Deactivate</button>
                      )}
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {employees && (
          <Pager page={employees.page} totalPages={employees.totalPages} totalCount={employees.totalCount} onPageChange={setPage} />
        )}
      </div>
    </div>
  );
};
