import { useMemo, useRef, useState } from 'react';
import { Calendar, Flag, Hash, Plus, Repeat, Tag } from 'lucide-react';
import { parseTaskPreview } from '../shared/parserPreview';
import { getUserTimeZone } from '../shared/api';

interface QuickAddBarProps {
  onSubmit: (rawInput: string, note: string | null) => Promise<void>;
  inputRef?: React.RefObject<HTMLInputElement>;
}

export function QuickAddBar({ onSubmit, inputRef }: QuickAddBarProps) {
  const [text, setText] = useState('');
  const [note, setNote] = useState('');
  const [showNote, setShowNote] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const fallbackRef = useRef<HTMLInputElement>(null);
  const activeRef = inputRef ?? fallbackRef;

  const preview = useMemo(() => {
    if (!text.trim()) return null;
    return parseTaskPreview(text, getUserTimeZone());
  }, [text]);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!text.trim() || submitting) return;
    setSubmitting(true);
    try {
      await onSubmit(text.trim(), note.trim() ? note.trim() : null);
      setText('');
      setNote('');
      setShowNote(false);
      activeRef.current?.focus();
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <form className="quick-add-card" onSubmit={handleSubmit}>
      <div className="quick-add-row">
        <Plus size={16} style={{ color: 'var(--accent)', flexShrink: 0 }} />
        <input
          ref={activeRef}
          className="quick-add-input"
          type="text"
          value={text}
          onChange={(e) => setText(e.target.value)}
          placeholder="Capture a task... e.g. Call mom tomorrow 6pm #Family @phone p2"
          aria-label="Quick add task"
        />
        <button
          type="button"
          className="btn-ghost"
          onClick={() => setShowNote((v) => !v)}
          title="Add note"
        >
          Note
        </button>
        <button type="submit" className="btn-primary" disabled={!text.trim() || submitting}>
          Add task
        </button>
      </div>

      {showNote && (
        <input
          className="quick-add-input"
          style={{ marginTop: 8, paddingTop: 8, borderTop: '1px solid var(--border)', fontSize: '0.84rem' }}
          type="text"
          value={note}
          onChange={(e) => setNote(e.target.value)}
          placeholder="Optional note or link..."
        />
      )}

      {preview && (
        <div className="chips-row" aria-label="Parsed preview">
          {preview.dueDate && (
            <span className="chip accent">
              <Calendar size={12} />
              {preview.dueDate}
              {preview.dueTime ? ` ${preview.dueTime}` : ''}
            </span>
          )}
          {preview.recurrenceSummary && (
            <span className="chip accent">
              <Repeat size={12} />
              {preview.recurrenceSummary}
            </span>
          )}
          {preview.projectName && (
            <span className="chip">
              <Hash size={12} />
              {preview.projectName}
            </span>
          )}
          {preview.labels.map((l) => (
            <span className="chip" key={l}>
              <Tag size={12} />
              {l}
            </span>
          ))}
          {preview.priority < 4 && (
            <span className="chip">
              <Flag size={12} />P{preview.priority}
            </span>
          )}
        </div>
      )}
    </form>
  );
}
