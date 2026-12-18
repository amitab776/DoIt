import { useCallback, useEffect, useRef, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Calendar,
  CalendarDays,
  Hash,
  Inbox,
  Menu,
  Moon,
  Search,
  Settings,
  Sun,
  Tag,
} from 'lucide-react';
import { AuthScreen } from './components/AuthScreen';
import { QuickAddBar } from './components/QuickAddBar';
import { SettingsView } from './components/SettingsView';
import { TaskEditModal } from './components/TaskEditModal';
import { TaskRow } from './components/TaskRow';
import { api, registerWakeListener } from './shared/api';
import {
  enqueueQuickAdd,
  listQueuedQuickAdds,
  loadSnapshot,
  removeQueuedQuickAdd,
  saveSnapshot,
} from './shared/offlineCache';
import type {
  AuthResponse,
  TaskDto,
  TodayViewResponse,
  UserDto,
} from './shared/types';

type ActiveView =
  | { kind: 'today' }
  | { kind: 'upcoming' }
  | { kind: 'inbox' }
  | { kind: 'project'; id: string; name: string }
  | { kind: 'label'; id: string; name: string }
  | { kind: 'search' }
  | { kind: 'settings' };

interface UndoToastState {
  actionId: string;
  label: string;
}

const USER_HINT_KEY = 'doit_user_hint';

function loadUserHint(): UserDto | null {
  try {
    const raw = localStorage.getItem(USER_HINT_KEY);
    return raw ? (JSON.parse(raw) as UserDto) : null;
  } catch {
    return null;
  }
}

function saveUserHint(user: UserDto | null) {
  try {
    if (user) localStorage.setItem(USER_HINT_KEY, JSON.stringify(user));
    else localStorage.removeItem(USER_HINT_KEY);
  } catch {
    // ignore storage errors
  }
}

export function App() {
  const queryClient = useQueryClient();
  const [user, setUser] = useState<UserDto | null>(() => loadUserHint());
  const [sessionReady, setSessionReady] = useState(false);
  const [view, setView] = useState<ActiveView>({ kind: 'today' });
  const [searchQuery, setSearchQuery] = useState('');
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const [wakingServer, setWakingServer] = useState(false);
  const [editingTask, setEditingTask] = useState<TaskDto | null>(null);
  const [undoToast, setUndoToast] = useState<UndoToastState | null>(null);
  const [cachedToday, setCachedToday] = useState<TodayViewResponse | undefined>(undefined);
  const quickAddInputRef = useRef<HTMLInputElement>(null);
  const searchInputRef = useRef<HTMLInputElement>(null);

  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    const saved = localStorage.getItem('doit_theme');
    if (saved === 'light' || saved === 'dark') return saved;
    return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  });

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    localStorage.setItem('doit_theme', theme);
  }, [theme]);

  useEffect(() => {
    registerWakeListener(setWakingServer);
    void api.wakeHealth();
    void loadSnapshot<TodayViewResponse>('today').then(setCachedToday);

    const hasHint = Boolean(loadUserHint());
    if (!hasHint) {
      return;
    }

    void api.tryRestoreSession().then((res) => {
      if (res) {
        setUser(res.user);
        saveUserHint(res.user);
        setSessionReady(true);
      } else {
        setUser(null);
        saveUserHint(null);
        setSessionReady(false);
      }
    });
  }, []);

  const invalidateAll = useCallback(async () => {
    await queryClient.invalidateQueries();
  }, [queryClient]);

  // Flush queued offline Quick Adds when online
  const flushOutbox = useCallback(async () => {
    if (!user || !sessionReady) return;
    const queued = await listQueuedQuickAdds();
    if (queued.length === 0) return;
    for (const item of queued) {
      try {
        await api.quickAdd(item.rawInput, item.note, item.clientRequestId);
        await removeQueuedQuickAdd(item.clientRequestId);
      } catch {
        break;
      }
    }
    await invalidateAll();
  }, [user, invalidateAll]);

  useEffect(() => {
    window.addEventListener('online', flushOutbox);
    return () => window.removeEventListener('online', flushOutbox);
  }, [flushOutbox]);

  // Keyboard shortcuts: 'q' focuses Quick Add, '/' focuses Search
  useEffect(() => {
    function onKeyDown(e: KeyboardEvent) {
      const target = e.target as HTMLElement | null;
      const isTyping =
        target?.tagName === 'INPUT' || target?.tagName === 'TEXTAREA' || target?.tagName === 'SELECT';
      if (isTyping || e.metaKey || e.ctrlKey || e.altKey) return;

      if (e.key === 'q') {
        e.preventDefault();
        quickAddInputRef.current?.focus();
      } else if (e.key === '/') {
        e.preventDefault();
        setView({ kind: 'search' });
        setTimeout(() => searchInputRef.current?.focus(), 0);
      }
    }
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  const queriesEnabled = Boolean(user) && sessionReady;

  const todayQuery = useQuery({
    queryKey: ['views', 'today'],
    queryFn: async () => {
      const data = await api.getToday();
      void saveSnapshot('today', data);
      return data;
    },
    enabled: queriesEnabled,
    placeholderData: cachedToday,
  });

  const upcomingQuery = useQuery({
    queryKey: ['views', 'upcoming'],
    queryFn: () => api.getUpcoming(14),
    enabled: queriesEnabled && view.kind === 'upcoming',
  });

  const inboxQuery = useQuery({
    queryKey: ['views', 'inbox'],
    queryFn: () => api.getInbox(),
    enabled: queriesEnabled && view.kind === 'inbox',
  });

  const projectTasksQuery = useQuery({
    queryKey: ['views', 'project', view.kind === 'project' ? view.id : null],
    queryFn: () => api.getProjectTasks((view as { kind: 'project'; id: string }).id),
    enabled: queriesEnabled && view.kind === 'project',
  });

  const labelTasksQuery = useQuery({
    queryKey: ['views', 'label', view.kind === 'label' ? view.id : null],
    queryFn: () => api.getLabelTasks((view as { kind: 'label'; id: string }).id),
    enabled: queriesEnabled && view.kind === 'label',
  });

  const searchQueryRes = useQuery({
    queryKey: ['views', 'search', searchQuery],
    queryFn: () => api.searchTasks(searchQuery),
    enabled: queriesEnabled && view.kind === 'search' && searchQuery.trim().length > 0,
  });

  const projectsQuery = useQuery({
    queryKey: ['projects'],
    queryFn: () => api.getProjects(),
    enabled: queriesEnabled,
  });

  const labelsQuery = useQuery({
    queryKey: ['labels'],
    queryFn: () => api.getLabels(),
    enabled: queriesEnabled,
  });

  function showUndo(actionId: string, label: string) {
    setUndoToast({ actionId, label });
    setTimeout(() => {
      setUndoToast((cur) => (cur?.actionId === actionId ? null : cur));
    }, 8000);
  }

  async function handleQuickAdd(rawInput: string, note: string | null) {
    const clientRequestId = crypto.randomUUID();
    try {
      await api.quickAdd(rawInput, note, clientRequestId);
      await invalidateAll();
    } catch {
      await enqueueQuickAdd({
        clientRequestId,
        rawInput,
        note,
        createdAt: new Date().toISOString(),
      });
    }
  }

  async function handleComplete(task: TaskDto) {
    const res = await api.completeTask(task.id);
    if (res.undoActionId) {
      showUndo(res.undoActionId, `Completed "${task.title}"`);
    }
    await invalidateAll();
  }

  async function handleDelete(task: TaskDto) {
    const res = await api.deleteTask(task.id);
    showUndo(res.undoActionId, `Deleted "${task.title}"`);
    await invalidateAll();
  }

  async function handleUndo() {
    if (!undoToast) return;
    const id = undoToast.actionId;
    setUndoToast(null);
    await api.undo(id);
    await invalidateAll();
  }

  function handleAuthenticated(auth: AuthResponse) {
    setUser(auth.user);
    saveUserHint(auth.user);
    setSessionReady(true);
    void invalidateAll();
  }

  if (!user) {
    return <AuthScreen onAuthenticated={handleAuthenticated} />;
  }

  const projects = projectsQuery.data ?? [];
  const labels = labelsQuery.data ?? [];
  const todayCount = (todayQuery.data?.overdue.length ?? 0) + (todayQuery.data?.today.length ?? 0);

  const viewTitle =
    view.kind === 'today'
      ? 'Today'
      : view.kind === 'upcoming'
      ? 'Upcoming'
      : view.kind === 'inbox'
      ? 'Inbox'
      : view.kind === 'project'
      ? `#${view.name}`
      : view.kind === 'label'
      ? `@${view.name}`
      : view.kind === 'search'
      ? 'Search'
      : 'Settings & Backup';

  function selectView(next: ActiveView) {
    setView(next);
    setSidebarOpen(false);
  }

  return (
    <div>
      <header className="mobile-bar">
        <button type="button" className="icon-btn" onClick={() => setSidebarOpen((o) => !o)} aria-label="Menu">
          <Menu size={20} />
        </button>
        <strong>DoIt</strong>
        <button
          type="button"
          className="icon-btn"
          onClick={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
          aria-label="Toggle theme"
        >
          {theme === 'light' ? <Moon size={18} /> : <Sun size={18} />}
        </button>
      </header>

      <div className="layout">
        <aside className={`sidebar ${sidebarOpen ? 'open' : ''}`}>
          <div className="brand">
            <div className="brand-title">
              <img src="/icon.svg" alt="DoIt" width={24} height={24} />
              <span>DoIt</span>
            </div>
            <button
              type="button"
              className="icon-btn"
              onClick={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
              title="Toggle light/dark mode"
            >
              {theme === 'light' ? <Moon size={16} /> : <Sun size={16} />}
            </button>
          </div>

          <nav className="nav-section">
            <button
              type="button"
              className={`nav-btn ${view.kind === 'today' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'today' })}
            >
              <span className="nav-btn-left">
                <Calendar size={16} />
                <span>Today</span>
              </span>
              {todayCount > 0 && <span className="count-pill">{todayCount}</span>}
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'upcoming' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'upcoming' })}
            >
              <span className="nav-btn-left">
                <CalendarDays size={16} />
                <span>Upcoming</span>
              </span>
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'inbox' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'inbox' })}
            >
              <span className="nav-btn-left">
                <Inbox size={16} />
                <span>Inbox</span>
              </span>
              {projects.find((p) => p.isInbox)?.activeTaskCount ? (
                <span className="count-pill">{projects.find((p) => p.isInbox)?.activeTaskCount}</span>
              ) : null}
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'search' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'search' })}
            >
              <span className="nav-btn-left">
                <Search size={16} />
                <span>Search</span>
              </span>
            </button>
          </nav>

          {projects.some((p) => !p.isInbox) && (
            <div className="nav-section">
              <div className="nav-heading">Projects</div>
              {projects
                .filter((p) => !p.isInbox)
                .map((p) => (
                  <button
                    key={p.id}
                    type="button"
                    className={`nav-btn ${view.kind === 'project' && view.id === p.id ? 'active' : ''}`}
                    onClick={() => selectView({ kind: 'project', id: p.id, name: p.name })}
                  >
                    <span className="nav-btn-left">
                      <Hash size={15} />
                      <span>{p.name}</span>
                    </span>
                    {p.activeTaskCount > 0 && <span className="count-pill">{p.activeTaskCount}</span>}
                  </button>
                ))}
            </div>
          )}

          {labels.length > 0 && (
            <div className="nav-section">
              <div className="nav-heading">Labels</div>
              {labels.map((l) => (
                <button
                  key={l.id}
                  type="button"
                  className={`nav-btn ${view.kind === 'label' && view.id === l.id ? 'active' : ''}`}
                  onClick={() => selectView({ kind: 'label', id: l.id, name: l.name })}
                >
                  <span className="nav-btn-left">
                    <Tag size={15} />
                    <span>{l.name}</span>
                  </span>
                  {l.activeTaskCount > 0 && <span className="count-pill">{l.activeTaskCount}</span>}
                </button>
              ))}
            </div>
          )}

          <div className="nav-section" style={{ marginTop: 'auto' }}>
            <button
              type="button"
              className={`nav-btn ${view.kind === 'settings' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'settings' })}
            >
              <span className="nav-btn-left">
                <Settings size={16} />
                <span>Settings & Backup</span>
              </span>
            </button>
          </div>
        </aside>

        <main className="main">
          <div className="topbar">
            <h1 className="page-title">{viewTitle}</h1>
            {wakingServer && <span className="status-pill">Waking server...</span>}
          </div>

          {view.kind !== 'settings' && (
            <QuickAddBar onSubmit={handleQuickAdd} inputRef={quickAddInputRef} />
          )}

          {view.kind === 'today' && todayQuery.data && (
            <>
              {todayQuery.data.overdue.length > 0 && (
                <>
                  <div className="section-header overdue">
                    <span>Overdue ({todayQuery.data.overdue.length})</span>
                  </div>
                  <div className="task-list">
                    {todayQuery.data.overdue.map((t) => (
                      <TaskRow
                        key={t.id}
                        task={t}
                        isOverdue
                        onComplete={handleComplete}
                        onDelete={handleDelete}
                        onEdit={setEditingTask}
                      />
                    ))}
                  </div>
                </>
              )}

              <div className="section-header">
                <span>Today ({todayQuery.data.today.length})</span>
              </div>
              {todayQuery.data.today.length === 0 && todayQuery.data.overdue.length === 0 ? (
                <div className="empty-state">Nothing due today. Press Q to capture a task.</div>
              ) : (
                <div className="task-list">
                  {todayQuery.data.today.map((t) => (
                    <TaskRow
                      key={t.id}
                      task={t}
                      onComplete={handleComplete}
                      onDelete={handleDelete}
                      onEdit={setEditingTask}
                    />
                  ))}
                </div>
              )}
            </>
          )}

          {view.kind === 'upcoming' && upcomingQuery.data && (
            <>
              {upcomingQuery.data.days.length === 0 ? (
                <div className="empty-state">No upcoming tasks in the next 14 days.</div>
              ) : (
                upcomingQuery.data.days.map((g) => (
                  <div key={g.date}>
                    <div className="section-header">
                      <span>{g.date}</span>
                    </div>
                    <div className="task-list">
                      {g.tasks.map((t) => (
                        <TaskRow
                          key={t.id}
                          task={t}
                          onComplete={handleComplete}
                          onDelete={handleDelete}
                          onEdit={setEditingTask}
                        />
                      ))}
                    </div>
                  </div>
                ))
              )}
            </>
          )}

          {view.kind === 'inbox' && (
            <div className="task-list">
              {(inboxQuery.data ?? []).length === 0 ? (
                <div className="empty-state">Inbox is clear.</div>
              ) : (
                inboxQuery.data!.map((t) => (
                  <TaskRow
                    key={t.id}
                    task={t}
                    onComplete={handleComplete}
                    onDelete={handleDelete}
                    onEdit={setEditingTask}
                  />
                ))
              )}
            </div>
          )}

          {view.kind === 'project' && (
            <div className="task-list">
              {(projectTasksQuery.data ?? []).length === 0 ? (
                <div className="empty-state">No active tasks in #{view.name}.</div>
              ) : (
                projectTasksQuery.data!.map((t) => (
                  <TaskRow
                    key={t.id}
                    task={t}
                    onComplete={handleComplete}
                    onDelete={handleDelete}
                    onEdit={setEditingTask}
                  />
                ))
              )}
            </div>
          )}

          {view.kind === 'label' && (
            <div className="task-list">
              {(labelTasksQuery.data ?? []).length === 0 ? (
                <div className="empty-state">No active tasks with @{view.name}.</div>
              ) : (
                labelTasksQuery.data!.map((t) => (
                  <TaskRow
                    key={t.id}
                    task={t}
                    onComplete={handleComplete}
                    onDelete={handleDelete}
                    onEdit={setEditingTask}
                  />
                ))
              )}
            </div>
          )}

          {view.kind === 'search' && (
            <>
              <div className="field" style={{ marginBottom: 16 }}>
                <input
                  ref={searchInputRef}
                  type="search"
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  placeholder="Search tasks by title or note..."
                />
              </div>
              <div className="task-list">
                {(searchQueryRes.data ?? []).map((t) => (
                  <TaskRow
                    key={t.id}
                    task={t}
                    onComplete={handleComplete}
                    onDelete={handleDelete}
                    onEdit={setEditingTask}
                  />
                ))}
              </div>
            </>
          )}

          {view.kind === 'settings' && (
            <SettingsView
              user={user}
              theme={theme}
              onToggleTheme={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
              onImported={invalidateAll}
              onLogout={async () => {
                await api.logout();
                saveUserHint(null);
                setSessionReady(false);
                setUser(null);
              }}
            />
          )}
        </main>
      </div>

      {editingTask && (
        <TaskEditModal
          task={editingTask}
          projects={projects}
          labels={labels}
          onClose={() => setEditingTask(null)}
          onSave={async (id, payload) => {
            await api.updateTask(id, payload);
            await invalidateAll();
          }}
        />
      )}

      {undoToast && (
        <div className="undo-toast" role="status">
          <span>{undoToast.label}</span>
          <button type="button" className="undo-btn" onClick={handleUndo}>
            Undo
          </button>
        </div>
      )}
    </div>
  );
}
