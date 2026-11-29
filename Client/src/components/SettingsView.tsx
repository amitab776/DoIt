import { useState } from 'react';
import { api, getUserTimeZone } from '../shared/api';
import type { UserDto } from '../shared/types';

interface SettingsViewProps {
  user: UserDto;
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  onImported: () => void;
  onLogout: () => Promise<void>;
}

export function SettingsView({ user, theme, onToggleTheme, onImported, onLogout }: SettingsViewProps) {
  const [message, setMessage] = useState<string | null>(null);

  async function handleExport() {
    const data = await api.exportJson();
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `doit-backup-${new Date().toISOString().slice(0, 10)}.json`;
    a.click();
    URL.revokeObjectURL(url);
    setMessage('Export downloaded.');
  }

  async function handleImport(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    const text = await file.text();
    const payload = JSON.parse(text);
    const res = await api.importJson(payload);
    setMessage(`Imported ${res.tasksImported} tasks, ${res.projectsImported} projects, ${res.labelsImported} labels.`);
    onImported();
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div className="task-row" style={{ flexDirection: 'column', gap: 6 }}>
        <strong>Account</strong>
        <span style={{ color: 'var(--text-muted)', fontSize: '0.88rem' }}>
          {user.displayName} ({user.email}) · Device TZ: {getUserTimeZone()}
        </span>
      </div>

      <div className="task-row" style={{ alignItems: 'center', justifyContent: 'space-between' }}>
        <div>
          <strong>Appearance</strong>
          <div style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>
            Current mode: {theme}
          </div>
        </div>
        <button type="button" className="btn-ghost" onClick={onToggleTheme}>
          Switch to {theme === 'light' ? 'Dark' : 'Light'}
        </button>
      </div>

      <div className="task-row" style={{ flexDirection: 'column', gap: 10 }}>
        <div>
          <strong>Backup & Restore (JSON)</strong>
          <div style={{ color: 'var(--text-muted)', fontSize: '0.85rem' }}>
            Download a portable copy of all projects, labels, and tasks, or restore from JSON.
          </div>
        </div>
        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          <button type="button" className="btn-primary" onClick={handleExport}>
            Export JSON
          </button>
          <label className="btn-ghost" style={{ cursor: 'pointer' }}>
            Import JSON
            <input type="file" accept="application/json" onChange={handleImport} hidden />
          </label>
        </div>
        {message && <span style={{ fontSize: '0.85rem', color: 'var(--accent-text)' }}>{message}</span>}
      </div>

      <div>
        <button type="button" className="btn-ghost" onClick={onLogout} style={{ color: 'var(--danger)' }}>
          Sign out
        </button>
      </div>
    </div>
  );
}
