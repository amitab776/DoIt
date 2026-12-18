import { useEffect, useState } from 'react';
import { Repeat, Trash2, X } from 'lucide-react';
import type { LabelDto, Priority, ProjectDto, RecurrenceRule, TaskDto } from '../shared/types';

interface TaskInspectorProps {
  task: TaskDto;
  projects: ProjectDto[];
  labels: LabelDto[];
  localToday: string;
  onClose: () => void;
  onReschedule: (taskId: string, dueDate: string | null) => Promise<void>;
  onComplete: (task: TaskDto) => Promise<void>;
  onDelete: (task: TaskDto) => Promise<void>;
  onSave: (
    taskId: string,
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
  ) => Promise<void>;
}

function addDaysYmd(ymd: string, days: number): string {
  const [y, m, d] = ymd.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d + days));
  return `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`;
}

function nextMondayYmd(ymd: string): string {
  const [y, m, d] = ymd.split('-').map(Number);
  const day = new Date(Date.UTC(y, m - 1, d)).getUTCDay();
  const ahead = (1 - day + 7) % 7 || 7;
  return addDaysYmd(ymd, ahead);
}

export function TaskInspector({
  task,
  projects,
  labels,
  localToday,
  onClose,
  onReschedule,
  onComplete,
  onDelete,
  onSave,
}: TaskInspectorProps) {
  const [title, setTitle] = useState(task.title);
  const [note, setNote] = useState(task.note ?? '');
  const [priority, setPriority] = useState<Priority>(task.priority);
  const [projectId, setProjectId] = useState(task.projectId);
  const [selectedLabels, setSelectedLabels] = useState<string[]>(task.labels.map((l) => l.id));
  const [dueDate, setDueDate] = useState(task.dueDate ?? '');
  const [dueTime, setDueTime] = useState(task.dueTime ? task.dueTime.slice(0, 5) : '');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    setTitle(task.title);
    setNote(task.note ?? '');
    setPriority(task.priority);
    setProjectId(task.projectId);
    setSelectedLabels(task.labels.map((l) => l.id));
    setDueDate(task.dueDate ?? '');
    setDueTime(task.dueTime ? task.dueTime.slice(0, 5) : '');
  }, [task]);

  function toggleLabel(id: string) {
    setSelectedLabels((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!title.trim() || saving) return;
    setSaving(true);
    try {
      await onSave(task.id, {
        title: title.trim(),
        note: note.trim() ? note.trim() : null,
        priority,
        projectId,
        labelIds: selectedLabels,
        dueDate: dueDate || null,
        dueTime: dueDate && dueTime ? `${dueTime}:00` : null,
        recurrenceRule: task.recurrenceRule ?? null,
      });
      onClose();
    } finally {
      setSaving(false);
    }
  }

  const tomorrow = addDaysYmd(localToday, 1);
  const nextMon = nextMondayYmd(localToday);

  return (
    <>
      <div className="drawer-backdrop" onClick={onClose} />
      <form className="inspector-drawer" onSubmit={handleSubmit}>
        <div className="drawer-header">
          <span className="nav-heading">Task Details</span>
          <button type="button" className="icon-btn" onClick={onClose} aria-label="Close inspector">
            <X size={16} />
          </button>
        </div>

        <div className="drawer-body">
          <label className="field">
            <span>Title</span>
            <input value={title} onChange={(e) => setTitle(e.target.value)} required />
          </label>

          <label className="field">
            <span>Note</span>
            <textarea rows={3} value={note} onChange={(e) => setNote(e.target.value)} placeholder="Links or context..." />
          </label>

          <div className="field">
            <span>Quick Reschedule</span>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
              <button
                type="button"
                className="btn-ghost"
                onClick={async () => {
                  setDueDate(localToday);
                  await onReschedule(task.id, localToday);
                }}
              >
                Today
              </button>
              <button
                type="button"
                className="btn-ghost"
                onClick={async () => {
                  setDueDate(tomorrow);
                  await onReschedule(task.id, tomorrow);
                }}
              >
                Tomorrow
              </button>
              <button
                type="button"
                className="btn-ghost"
                onClick={async () => {
                  setDueDate(nextMon);
                  await onReschedule(task.id, nextMon);
                }}
              >
                Next Mon
              </button>
              {dueDate && (
                <button
                  type="button"
                  className="btn-ghost"
                  onClick={async () => {
                    setDueDate('');
                    setDueTime('');
                    await onReschedule(task.id, null);
                  }}
                >
                  Clear
                </button>
              )}
            </div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
            <label className="field">
              <span>Due Date</span>
              <input type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
            </label>
            <label className="field">
              <span>Due Time</span>
              <input type="time" value={dueTime} onChange={(e) => setDueTime(e.target.value)} disabled={!dueDate} />
            </label>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
            <label className="field">
              <span>Priority</span>
              <select value={priority} onChange={(e) => setPriority(e.target.value as Priority)}>
                <option value="P1">P1 (Urgent)</option>
                <option value="P2">P2 (High)</option>
                <option value="P3">P3 (Medium)</option>
                <option value="P4">P4 (Normal)</option>
              </select>
            </label>
            <label className="field">
              <span>Project</span>
              <select value={projectId} onChange={(e) => setProjectId(e.target.value)}>
                {projects.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </label>
          </div>

          {task.recurrenceRule && (
            <div className="chip accent" style={{ alignSelf: 'flex-start' }}>
              <Repeat size={12} />
              Repeats every {task.recurrenceRule.interval} {task.recurrenceRule.frequency.toLowerCase()}
            </div>
          )}

          {labels.length > 0 && (
            <div className="field">
              <span>Labels</span>
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                {labels.map((l) => {
                  const active = selectedLabels.includes(l.id);
                  return (
                    <button
                      key={l.id}
                      type="button"
                      className={`label-nav-pill ${active ? 'active' : ''}`}
                      onClick={() => toggleLabel(l.id)}
                    >
                      @{l.name}
                    </button>
                  );
                })}
              </div>
            </div>
          )}
        </div>

        <div className="drawer-footer">
          <div style={{ display: 'flex', gap: 6 }}>
            <button
              type="button"
              className="btn-ghost"
              onClick={async () => {
                await onComplete(task);
                onClose();
              }}
            >
              Complete
            </button>
            <button
              type="button"
              className="icon-btn"
              onClick={async () => {
                await onDelete(task);
                onClose();
              }}
              title="Delete task"
              style={{ color: 'var(--danger)' }}
            >
              <Trash2 size={15} />
            </button>
          </div>
          <button type="submit" className="btn-primary" disabled={saving}>
            {saving ? 'Saving...' : 'Save Changes'}
          </button>
        </div>
      </form>
    </>
  );
}
