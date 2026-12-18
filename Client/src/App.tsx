import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Calendar,
  CalendarDays,
  CheckCircle2,
  Inbox,
  Menu,
  Moon,
  Search,
  Settings,
  Sun,
} from 'lucide-react';
import { AuthScreen } from './components/AuthScreen';
import { CommandPalette, type CommandEntry } from './components/CommandPalette';
import { CreateOrgModal } from './components/CreateOrgModal';
import { QuickAddBar } from './components/QuickAddBar';
import { SettingsView } from './components/SettingsView';
import { TaskInspector } from './components/TaskInspector';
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
  | { kind: 'completed' }
  | { kind: 'project'; id: string; name: string }
  | { kind: 'label'; id: string; name: string }
  | { kind: 'search' }
  | { kind: 'settings' };

type TodayFilter = 'all' | 'high' | 'overdue';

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

function getLocalTodayYmd(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

function addDaysYmd(ymd: string, days: number): string {
  const [y, m, d] = ymd.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d + days));
  return `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`;
}

function formatReadableDate(ymd: string): string {
  const [y, m, d] = ymd.split('-').map(Number);
  return new Intl.DateTimeFormat(undefined, {
    weekday: 'long',
    month: 'short',
    day: 'numeric',
  }).format(new Date(y, m - 1, d));
}

export function App() {
  const queryClient = useQueryClient();
  const [user, setUser] = useState<UserDto | null>(() => loadUserHint());
  const [sessionReady, setSessionReady] = useState(false);
  const [view, setView] = useState<ActiveView>({ kind: 'today' });
  const [todayFilter, setTodayFilter] = useState<TodayFilter>('all');
  const [searchQuery, setSearchQuery] = useState('');
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const [wakingServer, setWakingServer] = useState(false);
  const [selectedTask, setSelectedTask] = useState<TaskDto | null>(null);
  const [cmdOpen, setCmdOpen] = useState(false);
  const [orgModalMode, setOrgModalMode] = useState<'project' | 'label' | null>(null);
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
  }, [user, sessionReady, invalidateAll]);

  useEffect(() => {
    window.addEventListener('online', flushOutbox);
    return () => window.removeEventListener('online', flushOutbox);
  }, [flushOutbox]);

  useEffect(() => {
    function onKeyDown(e: KeyboardEvent) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdOpen((v) => !v);
        return;
      }
      if (e.key === 'Escape') {
        setCmdOpen(false);
        setSelectedTask(null);
        return;
      }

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

  const completedQuery = useQuery({
    queryKey: ['views', 'completed'],
    queryFn: () => api.getCompleted(50),
    enabled: queriesEnabled && view.kind === 'completed',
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
    if (selectedTask?.id === task.id) setSelectedTask(null);
    await invalidateAll();
  }

  async function handleReschedule(taskId: string, newDate: string | null, labelText?: string) {
    const res = await api.rescheduleTask(taskId, newDate);
    if (res.undoActionId) {
      showUndo(res.undoActionId, `Rescheduled "${res.task.title}"${labelText ? ` to ${labelText}` : ''}`);
    }
    if (selectedTask?.id === taskId) setSelectedTask(res.task);
    await invalidateAll();
  }

  async function handleBulkMoveOverdueToToday(overdueTasks: TaskDto[], targetDate: string) {
    if (overdueTasks.length === 0) return;
    const res = await api.bulkReschedule(
      overdueTasks.map((t) => t.id),
      targetDate
    );
    showUndo(res.undoActionId, `Moved ${overdueTasks.length} overdue tasks to Today`);
    await invalidateAll();
  }

  async function handleReopen(task: TaskDto) {
    await api.reopenTask(task.id);
    await invalidateAll();
  }

  async function handleDelete(task: TaskDto) {
    const res = await api.deleteTask(task.id);
    showUndo(res.undoActionId, `Deleted "${task.title}"`);
    if (selectedTask?.id === task.id) setSelectedTask(null);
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

  const projects = projectsQuery.data ?? [];
  const labels = labelsQuery.data ?? [];
  const localToday = todayQuery.data?.localToday ?? getLocalTodayYmd();
  const tomorrow = addDaysYmd(localToday, 1);

  const selectView = useCallback((next: ActiveView) => {
    setView(next);
    setSidebarOpen(false);
  }, []);

  const commandEntries: CommandEntry[] = useMemo(
    () => [
      { id: 'v-today', label: 'Go to Today', hint: 'View', run: () => selectView({ kind: 'today' }) },
      { id: 'v-upcoming', label: 'Go to Upcoming', hint: 'View', run: () => selectView({ kind: 'upcoming' }) },
      { id: 'v-inbox', label: 'Go to Inbox', hint: 'View', run: () => selectView({ kind: 'inbox' }) },
      { id: 'v-completed', label: 'Go to Completed History', hint: 'View', run: () => selectView({ kind: 'completed' }) },
      { id: 'v-search', label: 'Search tasks', hint: '/', run: () => selectView({ kind: 'search' }) },
      { id: 'v-settings', label: 'Settings & Backup', hint: 'Prefs', run: () => selectView({ kind: 'settings' }) },
      ...projects
        .filter((p) => !p.isInbox)
        .map((p) => ({
          id: `p-${p.id}`,
          label: `Open #${p.name}`,
          hint: `${p.activeTaskCount}`,
          run: () => selectView({ kind: 'project', id: p.id, name: p.name }),
        })),
      ...labels.map((l) => ({
        id: `l-${l.id}`,
        label: `Filter @${l.name}`,
        hint: `${l.activeTaskCount}`,
        run: () => selectView({ kind: 'label', id: l.id, name: l.name }),
      })),
      { id: 'a-qa', label: 'Focus Quick Add', hint: 'Q', run: () => quickAddInputRef.current?.focus() },
      { id: 'a-proj', label: 'Create New Project', hint: 'Action', run: () => setOrgModalMode('project') },
      { id: 'a-lbl', label: 'Create New Label', hint: 'Action', run: () => setOrgModalMode('label') },
      {
        id: 'a-theme',
        label: `Switch to ${theme === 'light' ? 'Dark' : 'Light'} Mode`,
        hint: 'Theme',
        run: () => setTheme((t) => (t === 'light' ? 'dark' : 'light')),
      },
    ],
    [projects, labels, theme, selectView]
  );

  if (!user) {
    return <AuthScreen onAuthenticated={handleAuthenticated} />;
  }

  const overdueList = todayQuery.data?.overdue ?? [];
  const todayList = todayQuery.data?.today ?? [];
  const todayCount = overdueList.length + todayList.length;
  const completedTodayCount = todayQuery.data?.completedTodayCount ?? 0;
  const totalTodayUnits = completedTodayCount + todayCount;
  const progressPct = totalTodayUnits > 0 ? Math.round((completedTodayCount / totalTodayUnits) * 100) : 100;

  const filteredOverdue =
    todayFilter === 'high'
      ? overdueList.filter((t) => t.priority === 'P1' || t.priority === 'P2')
      : overdueList;
  const filteredToday =
    todayFilter === 'overdue'
      ? []
      : todayFilter === 'high'
      ? todayList.filter((t) => t.priority === 'P1' || t.priority === 'P2')
      : todayList;

  const viewTitle =
    view.kind === 'today'
      ? 'Today'
      : view.kind === 'upcoming'
      ? 'Upcoming'
      : view.kind === 'inbox'
      ? 'Inbox'
      : view.kind === 'completed'
      ? 'Completed History'
      : view.kind === 'project'
      ? `#${view.name}`
      : view.kind === 'label'
      ? `@${view.name}`
      : view.kind === 'search'
      ? 'Search'
      : 'Settings & Backup';

  return (
    <div>
      <header className="mobile-bar">
        <button type="button" className="icon-btn" onClick={() => setSidebarOpen((o) => !o)} aria-label="Menu">
          <Menu size={20} />
        </button>
        <strong style={{ fontSize: '0.95rem' }}>{viewTitle}</strong>
        <div style={{ display: 'flex', alignItems: 'center', gap: 4 }}>
          <button type="button" className="kbd-pill" onClick={() => setCmdOpen(true)}>
            Jump
          </button>
          <button
            type="button"
            className="icon-btn"
            onClick={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
            aria-label="Toggle theme"
          >
            {theme === 'light' ? <Moon size={18} /> : <Sun size={18} />}
          </button>
        </div>
      </header>

      <div className="layout">
        <aside className={`sidebar ${sidebarOpen ? 'open' : ''}`}>
          <div className="brand">
            <div className="brand-title">
              <img src="/icon.svg" alt="DoIt" width={24} height={24} />
              <span>DoIt</span>
            </div>
            <div className="brand-actions">
              <button type="button" className="kbd-pill" onClick={() => setCmdOpen(true)} title="Command Palette">
                Ctrl+K
              </button>
              <button
                type="button"
                className="icon-btn"
                onClick={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
                title="Toggle light/dark mode"
              >
                {theme === 'light' ? <Moon size={15} /> : <Sun size={15} />}
              </button>
            </div>
          </div>

          <nav className="nav-section">
            <button
              type="button"
              className={`nav-btn ${view.kind === 'today' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'today' })}
            >
              <span className="nav-btn-left">
                <Calendar size={15} />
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
                <CalendarDays size={15} />
                <span>Upcoming</span>
              </span>
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'inbox' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'inbox' })}
            >
              <span className="nav-btn-left">
                <Inbox size={15} />
                <span>Inbox</span>
              </span>
              {projects.find((p) => p.isInbox)?.activeTaskCount ? (
                <span className="count-pill">{projects.find((p) => p.isInbox)?.activeTaskCount}</span>
              ) : null}
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'completed' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'completed' })}
            >
              <span className="nav-btn-left">
                <CheckCircle2 size={15} />
                <span>Completed</span>
              </span>
            </button>

            <button
              type="button"
              className={`nav-btn ${view.kind === 'search' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'search' })}
            >
              <span className="nav-btn-left">
                <Search size={15} />
                <span>Search</span>
              </span>
            </button>
          </nav>

          <div className="nav-section">
            <div className="nav-heading-row">
              <span className="nav-heading">Projects</span>
              <button type="button" className="nav-add-btn" onClick={() => setOrgModalMode('project')}>
                + New
              </button>
            </div>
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
                    <span className="color-dot" style={{ background: p.colorHex }} />
                    <span>{p.name}</span>
                  </span>
                  {p.activeTaskCount > 0 && <span className="count-pill">{p.activeTaskCount}</span>}
                </button>
              ))}
          </div>

          <div className="nav-section">
            <div className="nav-heading-row">
              <span className="nav-heading">Labels</span>
              <button type="button" className="nav-add-btn" onClick={() => setOrgModalMode('label')}>
                + New
              </button>
            </div>
            {labels.length > 0 && (
              <div className="label-pills-wrap">
                {labels.map((l) => (
                  <button
                    key={l.id}
                    type="button"
                    className={`label-nav-pill ${view.kind === 'label' && view.id === l.id ? 'active' : ''}`}
                    onClick={() => selectView({ kind: 'label', id: l.id, name: l.name })}
                  >
                    @{l.name}
                  </button>
                ))}
              </div>
            )}
          </div>

          <div className="nav-section" style={{ marginTop: 'auto' }}>
            <button
              type="button"
              className={`nav-btn ${view.kind === 'settings' ? 'active' : ''}`}
              onClick={() => selectView({ kind: 'settings' })}
            >
              <span className="nav-btn-left">
                <Settings size={15} />
                <span>Settings & Backup</span>
              </span>
            </button>
          </div>
        </aside>

        <main className="main">
          <div className="topbar">
            <div>
              <h1 className="page-title">{viewTitle}</h1>
              <p className="page-subtitle">
                {formatReadableDate(localToday)} · Calm, focused daily capture
              </p>
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
              {wakingServer && <span className="status-pill">Waking server...</span>}
              {view.kind === 'today' && todayQuery.data && (
                <div className="progress-card">
                  <div>
                    <div className="tabular-nums" style={{ fontSize: '0.78rem', fontWeight: 500 }}>
                      {completedTodayCount} of {totalTodayUnits} completed
                    </div>
                    <div className="tabular-nums" style={{ fontSize: '0.72rem', color: 'var(--text-muted)' }}>
                      {progressPct}% daily progress
                    </div>
                  </div>
                  <div className="progress-track">
                    <div className="progress-fill" style={{ width: `${progressPct}%` }} />
                  </div>
                </div>
              )}
            </div>
          </div>

          {view.kind !== 'settings' && view.kind !== 'completed' && (
            <QuickAddBar onSubmit={handleQuickAdd} inputRef={quickAddInputRef} />
          )}

          {view.kind === 'today' && todayQuery.data && (
            <>
              <div className="toolbar-row">
                <div className="filter-pills">
                  {(['all', 'high', 'overdue'] as const).map((f) => (
                    <button
                      key={f}
                      type="button"
                      className={`filter-pill ${todayFilter === f ? 'active' : ''}`}
                      onClick={() => setTodayFilter(f)}
                    >
                      {f === 'all' ? 'All tasks' : f === 'high' ? 'High priority' : 'Overdue'}
                    </button>
                  ))}
                </div>
                {overdueList.length > 0 && (
                  <button
                    type="button"
                    className="btn-ghost"
                    onClick={() => handleBulkMoveOverdueToToday(overdueList, localToday)}
                  >
                    Move {overdueList.length} overdue to Today
                  </button>
                )}
              </div>

              {filteredOverdue.length > 0 && (
                <>
                  <div className="section-header-line">
                    <span className="section-header-text overdue">
                      Overdue · {filteredOverdue.length}
                    </span>
                    <div className="section-rule" />
                  </div>
                  <div className="task-list">
                    {filteredOverdue.map((t) => (
                      <TaskRow
                        key={t.id}
                        task={t}
                        isOverdue
                        isSelected={selectedTask?.id === t.id}
                        onComplete={handleComplete}
                        onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                        onDelete={handleDelete}
                        onSelect={setSelectedTask}
                      />
                    ))}
                  </div>
                </>
              )}

              <div className="section-header-line">
                <span className="section-header-text">Due Today · {filteredToday.length}</span>
                <div className="section-rule" />
              </div>
              {filteredToday.length === 0 && filteredOverdue.length === 0 ? (
                <div className="empty-state">Nothing left for today. Press Q to capture a thought.</div>
              ) : (
                <div className="task-list">
                  {filteredToday.map((t) => (
                    <TaskRow
                      key={t.id}
                      task={t}
                      isSelected={selectedTask?.id === t.id}
                      onComplete={handleComplete}
                      onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                      onDelete={handleDelete}
                      onSelect={setSelectedTask}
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
                    <div className="section-header-line">
                      <span className="section-header-text">
                        {g.date === localToday
                          ? `${g.date} · Today`
                          : g.date === tomorrow
                          ? `${g.date} · Tomorrow`
                          : g.date}
                      </span>
                      <div className="section-rule" />
                    </div>
                    <div className="task-list">
                      {g.tasks.map((t) => (
                        <TaskRow
                          key={t.id}
                          task={t}
                          isSelected={selectedTask?.id === t.id}
                          onComplete={handleComplete}
                          onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                          onDelete={handleDelete}
                          onSelect={setSelectedTask}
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
                    isSelected={selectedTask?.id === t.id}
                    onComplete={handleComplete}
                    onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                    onDelete={handleDelete}
                    onSelect={setSelectedTask}
                  />
                ))
              )}
            </div>
          )}

          {view.kind === 'completed' && (
            <div className="task-list">
              {(completedQuery.data ?? []).length === 0 ? (
                <div className="empty-state">No completed tasks yet.</div>
              ) : (
                completedQuery.data!.map((t) => (
                  <div key={t.id} className="task-row" style={{ alignItems: 'center', justifyContent: 'space-between' }}>
                    <div style={{ minWidth: 0 }}>
                      <div className="task-title" style={{ textDecoration: 'line-through', color: 'var(--text-muted)' }}>
                        {t.title}
                      </div>
                      <div className="task-meta">
                        {t.completedAtUtc && (
                          <span>Completed {new Date(t.completedAtUtc).toLocaleString()}</span>
                        )}
                        <span>#{t.project.name}</span>
                      </div>
                    </div>
                    <button type="button" className="btn-ghost" onClick={() => handleReopen(t)}>
                      Reopen
                    </button>
                  </div>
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
                    isSelected={selectedTask?.id === t.id}
                    onComplete={handleComplete}
                    onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                    onDelete={handleDelete}
                    onSelect={setSelectedTask}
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
                    isSelected={selectedTask?.id === t.id}
                    onComplete={handleComplete}
                    onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                    onDelete={handleDelete}
                    onSelect={setSelectedTask}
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
                    isSelected={selectedTask?.id === t.id}
                    onComplete={handleComplete}
                    onSnoozeTomorrow={(task) => handleReschedule(task.id, tomorrow, 'Tomorrow')}
                    onDelete={handleDelete}
                    onSelect={setSelectedTask}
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

      <nav className="mobile-bottom-nav" aria-label="Mobile navigation">
        <button
          type="button"
          className={`mobile-nav-btn ${view.kind === 'today' ? 'active' : ''}`}
          onClick={() => selectView({ kind: 'today' })}
        >
          Today
        </button>
        <button
          type="button"
          className={`mobile-nav-btn ${view.kind === 'upcoming' ? 'active' : ''}`}
          onClick={() => selectView({ kind: 'upcoming' })}
        >
          Upcoming
        </button>
        <button
          type="button"
          className="mobile-fab-btn"
          onClick={() => quickAddInputRef.current?.focus()}
        >
          + Add
        </button>
        <button
          type="button"
          className={`mobile-nav-btn ${view.kind === 'inbox' ? 'active' : ''}`}
          onClick={() => selectView({ kind: 'inbox' })}
        >
          Inbox
        </button>
        <button
          type="button"
          className={`mobile-nav-btn ${view.kind === 'completed' ? 'active' : ''}`}
          onClick={() => selectView({ kind: 'completed' })}
        >
          History
        </button>
      </nav>

      {selectedTask && (
        <TaskInspector
          task={selectedTask}
          projects={projects}
          labels={labels}
          localToday={localToday}
          onClose={() => setSelectedTask(null)}
          onReschedule={(id, date) => handleReschedule(id, date)}
          onComplete={handleComplete}
          onDelete={handleDelete}
          onSave={async (id, payload) => {
            const updated = await api.updateTask(id, payload);
            setSelectedTask(updated);
            await invalidateAll();
          }}
        />
      )}

      <CommandPalette open={cmdOpen} entries={commandEntries} onClose={() => setCmdOpen(false)} />

      <CreateOrgModal
        mode={orgModalMode}
        onClose={() => setOrgModalMode(null)}
        onCreate={async (mode, name, colorHex) => {
          if (mode === 'project') {
            await api.createProject(name, colorHex);
          } else {
            await api.createLabel(name, colorHex);
          }
          await invalidateAll();
        }}
      />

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
