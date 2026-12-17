import React, { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../api/client';
import { Pager } from '../components/Layout';
import { useAuth } from '../context/AuthContext';
import type { NotificationItem, PagedResult } from '../types/api';

export const NotificationsPage: React.FC = () => {
  const { refreshUnreadCount } = useAuth();
  const [data, setData] = useState<PagedResult<NotificationItem> | null>(null);
  const [page, setPage] = useState(1);
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    const res = await apiRequest<PagedResult<NotificationItem>>(
      `/api/notifications?page=${page}&pageSize=20&unreadOnly=${unreadOnly}`
    );
    setData(res);
  }, [page, unreadOnly]);

  useEffect(() => {
    load().catch((e) => setError(e.message));
  }, [load]);

  const markRead = async (id: string) => {
    await apiRequest(`/api/notifications/${id}/read`, { method: 'POST' });
    await load();
    await refreshUnreadCount();
  };

  const markAllRead = async () => {
    await apiRequest('/api/notifications/read-all', { method: 'POST' });
    await load();
    await refreshUnreadCount();
  };

  return (
    <div>
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
        <h1 style={{ margin: 0 }}>Notifications</h1>
        <div className="row">
          <label style={{ flexDirection: 'row', alignItems: 'center', gap: 6 }}>
            <input type="checkbox" checked={unreadOnly} onChange={(e) => { setUnreadOnly(e.target.checked); setPage(1); }} />
            Unread only
          </label>
          <button className="primary" onClick={() => void markAllRead()}>Mark All Read</button>
        </div>
      </div>

      {error && <div className="alert error">{error}</div>}

      <div className="card">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Time</th>
                <th>Type</th>
                <th>Title</th>
                <th>Message</th>
                <th>Status</th>
                <th>Action</th>
              </tr>
            </thead>
            <tbody>
              {data?.items.map((n) => (
                <tr key={n.id}>
                  <td>{new Date(n.createdAtUtc).toLocaleString()}</td>
                  <td><span className="badge">{n.type}</span></td>
                  <td><strong>{n.title}</strong></td>
                  <td>{n.message}</td>
                  <td>
                    <span className={`badge ${n.isRead ? 'ok' : 'warn'}`}>{n.isRead ? 'Read' : 'Unread'}</span>
                  </td>
                  <td>
                    {!n.isRead && (
                      <button className="sm" onClick={() => void markRead(n.id)}>Mark Read</button>
                    )}
                  </td>
                </tr>
              ))}
              {data?.items.length === 0 && (
                <tr><td colSpan={6} className="muted">No notifications.</td></tr>
              )}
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
