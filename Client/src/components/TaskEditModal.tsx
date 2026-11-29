import { useState } from 'react';
import type { LabelDto, Priority, ProjectDto, RecurrenceRule, TaskDto } from '../shared/types';

interface TaskEditModalProps {
  task: TaskDto;
  projects: ProjectDto[];
  labels: LabelDto[];
  onClose: () => void;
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

export function TaskEditModal({ task, projects, labels, onClose, onSave }: TaskEditModalProps) {
  const [title, setTitle] = useState(task.title);
  const [note, setNote] = useState(task.note ?? '');
  const [priority, setPriority] = useState<Priority>(task.priority);
  const [projectId, setProjectId] = useState(task.projectId);
  const [selectedLabels, setSelectedLabels] = useState<string[]>(task.labels.map((l) => l.id));
  const [dueDate, setDueDate] = useState(task.dueDate ?? '');
  const [dueTime, setDueTime] = useState(task.dueTime ? task.dueTime.slice(0, 5) : '');
  const [saving, setSaving] = useState(false);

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

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <form className="modal-card" onClick={(e) => e.stopPropagation()} onSubmit={handleSubmit}>
        <h3 style={{ margin: 0 }}>Edit Task</h3>

        <label className="field">
          <span>Title</span>
          <input value={title} onChange={(e) => setTitle(e.target.value)} required />
        </label>

        <label className="field">
          <span>Note</span>
          <textarea rows={2} value={note} onChange={(e) => setNote(e.target.value)} />
        </label>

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
                    className={`chip ${active ? 'accent' : ''}`}
                    style={{ cursor: 'pointer' }}
                    onClick={() => toggleLabel(l.id)}
                  >
                    @{l.name}
                  </button>
                );
              })}
            </div>
          </div>
        )}

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 6 }}>
          <button type="button" className="btn-ghost" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="btn-primary" disabled={saving}>
            Save
          </button>
        </div>
      </form>
    </div>
  );
}
