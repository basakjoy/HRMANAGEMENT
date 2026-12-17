import React, { createContext, useContext, useEffect, useState, useCallback } from 'react';
import * as signalR from '@microsoft/signalr';
import { apiRequest, clearStoredAuth, getStoredTokens, setStoredAuth } from '../api/client';
import type { AuthResponse, NotificationItem, UserInfo } from '../types/api';

interface AuthContextValue {
  user: UserInfo | null;
  loading: boolean;
  unreadCount: number;
  latestNotification: NotificationItem | null;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  refreshUnreadCount: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<UserInfo | null>(null);
  const [loading, setLoading] = useState(true);
  const [unreadCount, setUnreadCount] = useState(0);
  const [latestNotification, setLatestNotification] = useState<NotificationItem | null>(null);

  const refreshUnreadCount = useCallback(async () => {
    const { accessToken } = getStoredTokens();
    if (!accessToken) {
      setUnreadCount(0);
      return;
    }
    try {
      const res = await apiRequest<{ count: number }>('/api/notifications/unread-count');
      setUnreadCount(res.count);
    } catch {
      // ignore
    }
  }, []);

  useEffect(() => {
    const init = async () => {
      const { accessToken } = getStoredTokens();
      if (!accessToken) {
        setLoading(false);
        return;
      }
      try {
        const me = await apiRequest<UserInfo>('/api/auth/me');
        setUser(me);
        await refreshUnreadCount();
      } catch {
        clearStoredAuth();
        setUser(null);
      } finally {
        setLoading(false);
      }
    };
    void init();
  }, [refreshUnreadCount]);

  useEffect(() => {
    const onExpired = () => {
      clearStoredAuth();
      setUser(null);
      setUnreadCount(0);
    };
    window.addEventListener('hr-auth-expired', onExpired);
    return () => window.removeEventListener('hr-auth-expired', onExpired);
  }, []);

  useEffect(() => {
    if (!user) return;
    const baseUrl = (import.meta.env.VITE_API_URL as string | undefined) ?? '';
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/notifications`, {
        accessTokenFactory: () => getStoredTokens().accessToken ?? '',
      })
      .withAutomaticReconnect()
      .build();

    connection.on('ReceiveNotification', (notif: NotificationItem) => {
      setLatestNotification(notif);
      setUnreadCount((c) => c + 1);
    });

    connection.start().catch(() => {
      // SignalR connection is best-effort in dev
    });

    return () => {
      void connection.stop();
    };
  }, [user]);

  const login = async (email: string, password: string) => {
    const auth = await apiRequest<AuthResponse>(
      '/api/auth/login',
      { method: 'POST', body: JSON.stringify({ email, password }) },
      false
    );
    setStoredAuth(auth);
    setUser(auth.user);
    await refreshUnreadCount();
  };

  const logout = async () => {
    const { refreshToken } = getStoredTokens();
    if (refreshToken) {
      try {
        await apiRequest<void>('/api/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken }),
        });
      } catch {
        // ignore
      }
    }
    clearStoredAuth();
    setUser(null);
    setUnreadCount(0);
  };

  return (
    <AuthContext.Provider
      value={{ user, loading, unreadCount, latestNotification, login, logout, refreshUnreadCount }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
