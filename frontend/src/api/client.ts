import type { AuthResponse } from '../types/api';

const BASE_URL = (import.meta.env.VITE_API_URL as string | undefined) ?? '';

const ACCESS_KEY = 'hr_access_token';
const REFRESH_KEY = 'hr_refresh_token';
const USER_KEY = 'hr_user';

export function getStoredTokens() {
  return {
    accessToken: localStorage.getItem(ACCESS_KEY),
    refreshToken: localStorage.getItem(REFRESH_KEY),
  };
}

export function setStoredAuth(auth: AuthResponse) {
  localStorage.setItem(ACCESS_KEY, auth.accessToken);
  localStorage.setItem(REFRESH_KEY, auth.refreshToken);
  localStorage.setItem(USER_KEY, JSON.stringify(auth.user));
}

export function clearStoredAuth() {
  localStorage.removeItem(ACCESS_KEY);
  localStorage.removeItem(REFRESH_KEY);
  localStorage.removeItem(USER_KEY);
}

export class ApiError extends Error {
  status: number;
  details?: Record<string, string[]>;

  constructor(message: string, status: number, details?: Record<string, string[]>) {
    super(message);
    this.status = status;
    this.details = details;
  }
}

let refreshPromise: Promise<string | null> | null = null;

async function tryRefreshToken(): Promise<string | null> {
  if (refreshPromise) return refreshPromise;

  refreshPromise = (async () => {
    const { refreshToken } = getStoredTokens();
    if (!refreshToken) return null;

    const res = await fetch(`${BASE_URL}/api/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    });

    if (!res.ok) {
      clearStoredAuth();
      return null;
    }

    const data = (await res.json()) as AuthResponse;
    setStoredAuth(data);
    return data.accessToken;
  })();

  try {
    return await refreshPromise;
  } finally {
    refreshPromise = null;
  }
}

async function parseError(res: Response): Promise<ApiError> {
  try {
    const body = await res.json();
    if (body?.errors && typeof body.errors === 'object') {
      const flat = Object.entries(body.errors as Record<string, string[]>)
        .map(([k, v]) => `${k}: ${v.join(', ')}`)
        .join(' | ');
      return new ApiError(flat || body.title || 'Validation failed', res.status, body.errors);
    }
    return new ApiError(body?.detail || body?.title || `HTTP ${res.status}`, res.status);
  } catch {
    return new ApiError(`HTTP ${res.status} ${res.statusText}`, res.status);
  }
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit = {},
  retryOn401 = true
): Promise<T> {
  const { accessToken } = getStoredTokens();
  const headers = new Headers(options.headers);
  if (accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`);
  }
  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const res = await fetch(`${BASE_URL}${path}`, { ...options, headers });

  if (res.status === 401 && retryOn401 && !path.startsWith('/api/auth/login') && !path.startsWith('/api/auth/refresh')) {
    const newToken = await tryRefreshToken();
    if (newToken) {
      return apiRequest<T>(path, options, false);
    }
    window.dispatchEvent(new Event('hr-auth-expired'));
  }

  if (!res.ok) {
    throw await parseError(res);
  }

  if (res.status === 204) {
    return undefined as T;
  }

  return (await res.json()) as T;
}

export async function apiDownload(path: string, fallbackFileName: string): Promise<void> {
  const { accessToken } = getStoredTokens();
  const headers = new Headers();
  if (accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`);
  }

  const res = await fetch(`${BASE_URL}${path}`, { headers });
  if (!res.ok) {
    throw await parseError(res);
  }

  const blob = await res.blob();
  const disposition = res.headers.get('content-disposition');
  const match = disposition?.match(/filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/i);
  const fileName = match?.[1]?.replace(/['"]/g, '') || fallbackFileName;

  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
