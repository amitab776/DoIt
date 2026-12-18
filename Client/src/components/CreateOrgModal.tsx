import { useState } from 'react';

const PALETTE = ['#0F766E', '#3B82F6', '#D97706', '#6366F1', '#059669', '#64748B'];

interface CreateOrgModalProps {
  mode: 'project' | 'label' | null;
  onClose: () => void;
  onCreate: (mode: 'project' | 'label', name: string, colorHex: string) => Promise<void>;
}

export function CreateOrgModal({ mode, onClose, onCreate }: CreateOrgModalProps) {
  const [name, setName] = useState('');
  const [color, setColor] = useState(PALETTE[0]);
  const [busy, setBusy] = useState(false);

  if (!mode) return null;

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!name.trim() || !mode || busy) return;
    setBusy(true);
    try {
      await onCreate(mode, name.trim(), color);
      setName('');
      onClose();
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <form className="modal-card" onClick={(e) => e.stopPropagation()} onSubmit={handleSubmit}>
        <h3 style={{ margin: 0, fontSize: '1rem' }}>{mode === 'project' ? 'New Project' : 'New Label'}</h3>

        <label className="field">
          <span>Name</span>
          <input
            autoFocus
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder={mode === 'project' ? 'e.g. Health' : 'e.g. deep-work'}
            required
          />
        </label>

        <div className="field">
          <span>Color Accent</span>
          <div style={{ display: 'flex', gap: 10, paddingTop: 2 }}>
            {PALETTE.map((c) => (
              <button
                key={c}
                type="button"
                onClick={() => setColor(c)}
                aria-label={`Select color ${c}`}
                style={{
                  width: 24,
                  height: 24,
                  borderRadius: 999,
                  background: c,
                  cursor: 'pointer',
                  border: color === c ? '2px solid var(--text)' : '2px solid transparent',
                }}
              />
            ))}
          </div>
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
          <button type="button" className="btn-ghost" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="btn-primary" disabled={!name.trim() || busy}>
            {busy ? 'Creating...' : 'Create'}
          </button>
        </div>
      </form>
    </div>
  );
}
