import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

export const LoginPage: React.FC = () => {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [email, setEmail] = useState('admin@demo.local');
  const [password, setPassword] = useState('Demo@12345');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await login(email, password);
      navigate('/', { replace: true });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Login failed');
    } finally {
      setBusy(false);
    }
  };

  const quickFill = (demoEmail: string) => {
    setEmail(demoEmail);
    setPassword('Demo@12345');
  };

  return (
    <div className="login-box card">
      <h1>HR &amp; Attendance Sign In</h1>
      {error && <div className="alert error">{error}</div>}
      <form onSubmit={handleSubmit} className="form-grid" style={{ gridTemplateColumns: '1fr' }}>
        <label>
          Email
          <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
        </label>
        <label>
          Password
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </label>
        <button type="submit" className="primary" disabled={busy}>
          {busy ? 'Signing in...' : 'Sign In'}
        </button>
      </form>

      <div style={{ marginTop: 16, borderTop: '1px solid var(--border)', paddingTop: 12 }}>
        <div className="muted" style={{ fontSize: 12, marginBottom: 8 }}>
          Demo accounts (password: <code>Demo@12345</code>):
        </div>
        <div className="row">
          <button type="button" className="sm" onClick={() => quickFill('admin@demo.local')}>Admin</button>
          <button type="button" className="sm" onClick={() => quickFill('hr@demo.local')}>HR</button>
          <button type="button" className="sm" onClick={() => quickFill('manager@demo.local')}>Manager</button>
          <button type="button" className="sm" onClick={() => quickFill('employee@demo.local')}>Employee</button>
        </div>
      </div>
    </div>
  );
};
