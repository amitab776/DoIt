import { useState } from 'react';
import { api, ApiError } from '../shared/api';
import type { AuthResponse } from '../shared/types';

interface AuthScreenProps {
  onAuthenticated: (auth: AuthResponse) => void;
}

export function AuthScreen({ onAuthenticated }: AuthScreenProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [wakingHint, setWakingHint] = useState(false);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    const timer = setTimeout(() => setWakingHint(true), 2000);
    try {
      const auth =
        mode === 'login'
          ? await api.login(email, password)
          : await api.register(email, password, displayName);
      onAuthenticated(auth);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Unable to reach server.');
    } finally {
      clearTimeout(timer);
      setWakingHint(false);
      setBusy(false);
    }
  }

  return (
    <div className="auth-wrap">
      <form className="auth-card" onSubmit={handleSubmit}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
          <img src="/icon.svg" alt="DoIt" width={30} height={30} />
          <h2 style={{ margin: 0 }}>DoIt</h2>
        </div>
        <p style={{ margin: 0, fontSize: '0.9rem', color: 'var(--text-muted)' }}>
          {mode === 'login'
            ? 'Sign in to access your tasks across phone and laptop.'
            : 'Create your personal DoIt account.'}
        </p>

        {error && (
          <div style={{ color: 'var(--danger)', fontSize: '0.86rem' }}>{error}</div>
        )}

        {mode === 'register' && (
          <label className="field">
            <span>Name</span>
            <input
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
              placeholder="Your name"
              required
            />
          </label>
        )}

        <label className="field">
          <span>Email</span>
          <input
            type="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            placeholder="you@example.com"
            required
          />
        </label>

        <label className="field">
          <span>Password</span>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            minLength={8}
            required
          />
        </label>

        <button type="submit" className="btn-primary" disabled={busy}>
          {busy ? 'Working...' : mode === 'login' ? 'Sign In' : 'Create Account'}
        </button>

        {wakingHint && (
          <span style={{ fontSize: '0.82rem', color: 'var(--text-muted)', textAlign: 'center' }}>
            Waking free-tier server (cold start can take ~30s)...
          </span>
        )}

        <button
          type="button"
          className="btn-ghost"
          onClick={() => {
            setMode((m) => (m === 'login' ? 'register' : 'login'));
            setError(null);
          }}
        >
          {mode === 'login' ? 'First time? Create account' : 'Already have an account? Sign in'}
        </button>
      </form>
    </div>
  );
}
