import { useEffect, useMemo, useRef, useState } from 'react';
import { Search } from 'lucide-react';

export interface CommandEntry {
  id: string;
  label: string;
  hint?: string;
  run: () => void;
}

interface CommandPaletteProps {
  open: boolean;
  entries: CommandEntry[];
  onClose: () => void;
}

export function CommandPalette({ open, entries, onClose }: CommandPaletteProps) {
  const [query, setQuery] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (open) {
      setQuery('');
      setTimeout(() => inputRef.current?.focus(), 0);
    }
  }, [open]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return entries;
    return entries.filter((e) => e.label.toLowerCase().includes(q));
  }, [entries, query]);

  if (!open) return null;

  return (
    <div className="modal-backdrop top-aligned" onClick={onClose}>
      <div className="cmd-card" onClick={(e) => e.stopPropagation()}>
        <div className="cmd-input-row">
          <Search size={15} style={{ color: 'var(--text-muted)' }} />
          <input
            ref={inputRef}
            className="cmd-input"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Jump to view, project, or action..."
            onKeyDown={(e) => {
              if (e.key === 'Enter' && filtered.length > 0) {
                e.preventDefault();
                filtered[0].run();
                onClose();
              } else if (e.key === 'Escape') {
                onClose();
              }
            }}
          />
          <button type="button" className="kbd-pill" onClick={onClose}>
            Esc
          </button>
        </div>
        <div className="cmd-list">
          {filtered.length === 0 ? (
            <div style={{ padding: '14px 10px', fontSize: '0.84rem', color: 'var(--text-muted)' }}>
              No matching commands.
            </div>
          ) : (
            filtered.map((entry) => (
              <button
                key={entry.id}
                type="button"
                className="cmd-item"
                onClick={() => {
                  entry.run();
                  onClose();
                }}
              >
                <span>{entry.label}</span>
                {entry.hint && (
                  <span style={{ fontSize: '0.74rem', color: 'var(--text-muted)' }}>{entry.hint}</span>
                )}
              </button>
            ))
          )}
        </div>
      </div>
    </div>
  );
}
