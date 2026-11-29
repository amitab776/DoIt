import { Calendar, Repeat, Trash2 } from 'lucide-react';
import type { TaskDto } from '../shared/types';

interface TaskRowProps {
  task: TaskDto;
  isOverdue?: boolean;
  onComplete: (task: TaskDto) => void;
  onDelete: (task: TaskDto) => void;
  onEdit: (task: TaskDto) => void;
}

export function TaskRow({ task, isOverdue, onComplete, onDelete, onEdit }: TaskRowProps) {
  const priorityClass = task.priority.toLowerCase();

  return (
    <div className="task-row">
      <button
        type="button"
        className={`check-circle ${priorityClass}`}
        onClick={() => onComplete(task)}
        aria-label={`Complete ${task.title}`}
        title="Complete task"
      />
      <div className="task-body" onClick={() => onEdit(task)}>
        <div className="task-title">{task.title}</div>
        {task.note && (
          <div style={{ fontSize: '0.82rem', color: 'var(--text-muted)', marginTop: 2 }}>
            {task.note}
          </div>
        )}
        <div className="task-meta">
          {task.dueDate && (
            <span
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 4,
                color: isOverdue ? 'var(--danger)' : 'var(--accent-text)',
                fontWeight: isOverdue ? 600 : 400,
              }}
            >
              <Calendar size={12} />
              {task.dueDate}
              {task.dueTime ? ` ${task.dueTime.slice(0, 5)}` : ''}
            </span>
          )}
          {task.recurrenceRule && (
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
              <Repeat size={12} />
              {task.recurrenceRule.interval > 1
                ? `Every ${task.recurrenceRule.interval} ${task.recurrenceRule.frequency.toLowerCase()}`
                : task.recurrenceRule.frequency}
            </span>
          )}
          {!task.project.isInbox && <span>#{task.project.name}</span>}
          {task.labels.map((label) => (
            <span key={label.id}>@{label.name}</span>
          ))}
        </div>
      </div>
      <div className="task-actions">
        <button
          type="button"
          className="icon-btn"
          onClick={() => onDelete(task)}
          aria-label={`Delete ${task.title}`}
          title="Delete task"
        >
          <Trash2 size={15} />
        </button>
      </div>
    </div>
  );
}
