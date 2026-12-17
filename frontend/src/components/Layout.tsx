import React from 'react';
import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

export const Layout: React.FC = () => {
  const { user, unreadCount, latestNotification, logout } = useAuth();
  if (!user) return null;

  const isHrOrAdmin = user.role === 'Admin' || user.role === 'HR';
  const isManagerOrAbove = isHrOrAdmin || user.role === 'Manager';
  const isAdmin = user.role === 'Admin';

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">HR &amp; Attendance</div>
        <nav className="nav-list">
          <NavLink to="/" end className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            Dashboard
          </NavLink>
          <NavLink to="/attendance" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            Attendance
          </NavLink>
          <NavLink to="/leave" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            Leave
          </NavLink>
          <NavLink to="/payroll" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            Payroll &amp; Payslips
          </NavLink>
          {isManagerOrAbove && (
            <NavLink to="/employees" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              Employees
            </NavLink>
          )}
          <NavLink to="/organization" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            Organization
          </NavLink>
          <NavLink to="/notifications" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            <span>Notifications</span>
            {unreadCount > 0 && <span className="badge warn">{unreadCount}</span>}
          </NavLink>
          {isAdmin && (
            <NavLink to="/audit-logs" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              Audit Logs
            </NavLink>
          )}
          <NavLink to="/account" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
            My Account
          </NavLink>
        </nav>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div className="row">
            <strong>{user.fullName || user.email}</strong>
            <span className="badge">{user.role}</span>
            {user.employeeCode && <span className="mono muted">{user.employeeCode}</span>}
          </div>
          <div className="row">
            <button onClick={() => void logout()}>Logout</button>
          </div>
        </header>

        <main className="content">
          {latestNotification && (
            <div className="alert info">
              <strong>{latestNotification.title}:</strong> {latestNotification.message}
            </div>
          )}
          <Outlet />
        </main>
      </div>
    </div>
  );
};

export const Pager: React.FC<{
  page: number;
  totalPages: number;
  totalCount: number;
  onPageChange: (next: number) => void;
}> = ({ page, totalPages, totalCount, onPageChange }) => (
  <div className="pager">
    <span>
      Page {page} of {Math.max(1, totalPages)} ({totalCount} total)
    </span>
    <div className="row">
      <button className="sm" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>
        Prev
      </button>
      <button className="sm" disabled={page >= totalPages} onClick={() => onPageChange(page + 1)}>
        Next
      </button>
    </div>
  </div>
);
