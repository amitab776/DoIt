import { Calendar, Clock, Repeat, Trash2 } from 'lucide-react';
import type { TaskDto } from '../shared/types';

interface TaskRowProps {
  task: TaskDto;
  isOverdue?: boolean;
  isSelected?: boolean;
  onComplete: (task: TaskDto) => void;
  onSnoozeTomorrow: (task: TaskDto) => void;
  onDelete: (task: TaskDto) => void;
  onSelect: (task: TaskDto) => void;
}

const URL_SPLIT_REGEX = /(https?:\/\/[^\s]+)/g;

function renderNoteWithLinks(note: string) {
  return note.split(URL_SPLIT_REGEX).map((part, idx) =>
    part.startsWith('http://') || part.startsWith('https://') ? (
      <a
        key={idx}
        href={part}
        target="_blank"
        rel="noopener noreferrer"
        onClick={(e) => e.stopPropagation()}
      >
        {part}
      </a>
    ) : (
      <span key={idx}>{part}</span>
    )
  );
}

export function TaskRow({
  task,
  isOverdue,
  isSelected,
  onComplete,
  onSnoozeTomorrow,
  onDelete,
  onSelect,
}: TaskRowProps) {
  const priorityClass = task.priority.toLowerCase();

  return (
    <div className={`task-row ${isSelected ? 'selected' : ''}`} onClick={() => onSelect(task)}>
      <button
        type="button"
        className={`check-circle ${priorityClass}`}
        onClick={(e) => {
          e.stopPropagation();
          onComplete(task);
        }}
        aria-label={`Complete ${task.title}`}
        title="Complete task"
      />
      <div className="task-body">
        <div className="task-title-row">
          <span className="task-title">{task.title}</span>
          {task.priority !== 'P4' && (
            <span className={`priority-badge ${priorityClass}`}>{task.priority}</span>
          )}
        </div>
        {task.note && <div className="task-note-preview">{renderNoteWithLinks(task.note)}</div>}
        <div className="task-meta">
          {task.dueDate && (
            <span
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 4,
                color: isOverdue ? 'var(--danger)' : 'var(--accent-text)',
                fontWeight: isOverdue ? 500 : 400,
              }}
            >
              <Calendar size={12} />
              {task.dueDate}
              {task.dueTime ? ` · ${task.dueTime.slice(0, 5)}` : ''}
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
          {!task.project.isInbox && (
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}>
              <span className="color-dot" style={{ background: task.project.colorHex }} />
              {task.project.name}
            </span>
          )}
          {task.labels.map((label) => (
            <span key={label.id}>@{label.name}</span>
          ))}
        </div>
      </div>
      <div className="task-inline-actions" onClick={(e) => e.stopPropagation()}>
        <button
          type="button"
          className="snooze-btn"
          onClick={() => onSnoozeTomorrow(task)}
          title="Reschedule to tomorrow"
        >
          <Clock size={12} />
          Tomorrow
        </button>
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
