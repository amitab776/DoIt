import type {
  AuthResponse,
  BulkRescheduleResponse,
  DeleteTaskResponse,
  LabelDto,
  Priority,
  ProjectDto,
  RecurrenceRule,
  TaskDto,
  TaskMutationResponse,
  TodayViewResponse,
  UpcomingViewResponse,
  UserDto,
} from './types';

const API_BASE = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/+$/, '');
const apiUrl = (path: string) => `${API_BASE}${path}`;

let accessToken: string | null = null;
let refreshPromise: Promise<string | null> | null = null;
let onWakeStateChange: ((waking: boolean) => void) | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

export function getAccessToken() {
  return accessToken;
}

export function registerWakeListener(cb: (waking: boolean) => void) {
  onWakeStateChange = cb;
}

export function getUserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function refreshAccessToken(): Promise<string | null> {
  if (!refreshPromise) {
    refreshPromise = (async () => {
      try {
        const res = await fetch(apiUrl('/api/v1/auth/refresh'), {
          method: 'POST',
          credentials: 'include',
        });
        if (!res.ok) {
          accessToken = null;
          return null;
        }
        const data = (await res.json()) as AuthResponse;
        accessToken = data.accessToken;
        return accessToken;
      } catch {
        return null;
      } finally {
        refreshPromise = null;
      }
    })();
  }
  return refreshPromise;
}

async function request<T>(path: string, init: RequestInit = {}, retryOnAuth = true): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('X-Timezone', getUserTimeZone());
  if (init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  if (accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`);
  }

  // Show subtle cold-start wake indicator if response takes longer than 900ms
  const wakeTimer = setTimeout(() => onWakeStateChange?.(true), 900);
  let res: Response;
  try {
    res = await fetch(apiUrl(path), {
      ...init,
      headers,
      credentials: 'include',
    });
  } finally {
    clearTimeout(wakeTimer);
    onWakeStateChange?.(false);
  }

  if (res.status === 401 && retryOnAuth && !path.startsWith('/api/v1/auth/')) {
    const newToken = await refreshAccessToken();
    if (newToken) {
      return request<T>(path, init, false);
    }
  }

  if (!res.ok) {
    let message = `Request failed (${res.status})`;
    try {
      const problem = await res.json();
      message = problem.detail || problem.title || message;
    } catch {
      // ignore non-JSON error body
    }
    throw new ApiError(res.status, message);
  }

  if (res.status === 204) {
    return undefined as T;
  }

  return (await res.json()) as T;
}

export const api = {
  wakeHealth: () => fetch(apiUrl('/api/v1/health/ready')).catch(() => undefined),

  register: async (email: string, password: string, displayName: string) => {
    const data = await request<AuthResponse>('/api/v1/auth/register', {
      method: 'POST',
      body: JSON.stringify({ email, password, displayName, defaultTimeZone: getUserTimeZone() }),
    });
    accessToken = data.accessToken;
    return data;
  },

  login: async (email: string, password: string) => {
    const data = await request<AuthResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
    accessToken = data.accessToken;
    return data;
  },

  tryRestoreSession: async (): Promise<AuthResponse | null> => {
    const wakeTimer = setTimeout(() => onWakeStateChange?.(true), 900);
    try {
      const res = await fetch(apiUrl('/api/v1/auth/refresh'), {
        method: 'POST',
        credentials: 'include',
      });
      if (!res.ok) return null;
      const data = (await res.json()) as AuthResponse;
      accessToken = data.accessToken;
      return data;
    } catch {
      return null;
    } finally {
      clearTimeout(wakeTimer);
      onWakeStateChange?.(false);
    }
  },

  logout: async () => {
    await request<void>('/api/v1/auth/logout', { method: 'POST' }, false);
    accessToken = null;
  },

  me: () => request<UserDto>('/api/v1/auth/me'),

  getToday: () => request<TodayViewResponse>('/api/v1/views/today'),
  getUpcoming: (days = 14) => request<UpcomingViewResponse>(`/api/v1/views/upcoming?days=${days}`),
  getInbox: () => request<TaskDto[]>('/api/v1/views/inbox'),
  getCompleted: (limit = 50) => request<TaskDto[]>(`/api/v1/views/completed?limit=${limit}`),
  getProjectTasks: (id: string) => request<TaskDto[]>(`/api/v1/projects/${id}/tasks`),
  getLabelTasks: (id: string) => request<TaskDto[]>(`/api/v1/labels/${id}/tasks`),
  searchTasks: (q: string) => request<TaskDto[]>(`/api/v1/tasks/search?q=${encodeURIComponent(q)}`),

  quickAdd: (rawInput: string, note: string | null, clientRequestId: string) =>
    request<TaskDto>('/api/v1/tasks/quick-add', {
      method: 'POST',
      body: JSON.stringify({ rawInput, note, clientRequestId }),
    }),

  updateTask: (
    id: string,
    payload: {
      title: string;
      note: string | null;
      priority: Priority;
      projectId: string;
      labelIds: string[];
      dueDate: string | null;
      dueTime: string | null;
      recurrenceRule: RecurrenceRule | null;
    }
  ) =>
    request<TaskDto>(`/api/v1/tasks/${id}`, {
      method: 'PATCH',
      body: JSON.stringify(payload),
    }),

  completeTask: (id: string) =>
    request<TaskMutationResponse>(`/api/v1/tasks/${id}/complete`, { method: 'POST' }),

  reopenTask: (id: string) =>
    request<TaskDto>(`/api/v1/tasks/${id}/reopen`, { method: 'POST' }),

  rescheduleTask: (id: string, dueDate: string | null, dueTime: string | null = null) =>
    request<TaskMutationResponse>(`/api/v1/tasks/${id}/reschedule`, {
      method: 'POST',
      body: JSON.stringify({ dueDate, dueTime }),
    }),

  bulkReschedule: (taskIds: string[], newDueDate: string) =>
    request<BulkRescheduleResponse>('/api/v1/tasks/bulk-reschedule', {
      method: 'POST',
      body: JSON.stringify({ taskIds, newDueDate }),
    }),

  deleteTask: (id: string) =>
    request<DeleteTaskResponse>(`/api/v1/tasks/${id}`, { method: 'DELETE' }),

  undo: (actionId: string) =>
    request<TaskDto>(`/api/v1/undo/${actionId}`, { method: 'POST' }),

  getProjects: () => request<ProjectDto[]>('/api/v1/projects'),
  createProject: (name: string, colorHex?: string) =>
    request<ProjectDto>('/api/v1/projects', {
      method: 'POST',
      body: JSON.stringify({ name, colorHex }),
    }),
  deleteProject: (id: string) =>
    request<void>(`/api/v1/projects/${id}`, { method: 'DELETE' }),

  getLabels: () => request<LabelDto[]>('/api/v1/labels'),
  createLabel: (name: string, colorHex?: string) =>
    request<LabelDto>('/api/v1/labels', {
      method: 'POST',
      body: JSON.stringify({ name, colorHex }),
    }),
  deleteLabel: (id: string) =>
    request<void>(`/api/v1/labels/${id}`, { method: 'DELETE' }),

  exportJson: () => request<unknown>('/api/v1/export'),
  importJson: (payload: unknown) =>
    request<{ projectsImported: number; labelsImported: number; tasksImported: number }>('/api/v1/import', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
};
