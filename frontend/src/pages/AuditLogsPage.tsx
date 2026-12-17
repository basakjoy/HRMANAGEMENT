import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import type { AuditLogItem, PagedResult } from '../types/api';

export const AuditLogsPage: React.FC = () => {
  const [data, setData] = useState<PagedResult<AuditLogItem> | null>(null);
  const [page, setPage] = useState(1);
  const [entityName, setEntityName] = useState('');
  const [action, setAction] = useState('');
  const [userEmail, setUserEmail] = useState('');
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    const params = new URLSearchParams({ page: String(page), pageSize: '20' });
    if (entityName.trim()) params.set('entityName', entityName.trim());
    if (action.trim()) params.set('action', action.trim());
    if (userEmail.trim()) params.set('userEmail', userEmail.trim());
    const res = await apiRequest<PagedResult<AuditLogItem>>(`/api/audit-logs?${params}`);
    setData(res);
  }, [page, entityName, action, userEmail]);

  useEffect(() => {
    load().catch((e) => setError(e.message));
  }, [load]);

  return (
    <div>
      <h1>Audit Logs (Admin)</h1>
      {error && <div className="alert error">{error}</div>}

      <div className="card">
        <div className="row" style={{ marginBottom: 12 }}>
          <input placeholder="Entity (e.g. Employee)" value={entityName} onChange={(e) => { setEntityName(e.target.value); setPage(1); }} />
          <input placeholder="Action (Created/Modified)" value={action} onChange={(e) => { setAction(e.target.value); setPage(1); }} />
          <input placeholder="User email" value={userEmail} onChange={(e) => { setUserEmail(e.target.value); setPage(1); }} />
          <button onClick={() => void load()}>Filter</button>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Timestamp (UTC)</th>
                <th>User</th>
                <th>Entity</th>
                <th>Action</th>
                <th>Old Values</th>
                <th>New Values</th>
              </tr>
            </thead>
            <tbody>
              {data?.items.map((a) => (
                <tr key={a.id}>
                  <td className="mono">{new Date(a.timestampUtc).toISOString()}</td>
                  <td>{a.userEmail || 'System'}</td>
                  <td>{a.entityName} <div className="mono muted">{a.entityId}</div></td>
                  <td><span className="badge">{a.action}</span></td>
                  <td className="mono" style={{ maxWidth: 260, wordBreak: 'break-all' }}>{a.oldValuesJson || '—'}</td>
                  <td className="mono" style={{ maxWidth: 260, wordBreak: 'break-all' }}>{a.newValuesJson || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {data && (
          <Pager page={data.page} totalPages={data.totalPages} totalCount={data.totalCount} onPageChange={setPage} />
        )}
      </div>
    </div>
  );
};
