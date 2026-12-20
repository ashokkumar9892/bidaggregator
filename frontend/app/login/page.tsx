'use client';
import type { FormEvent } from 'react';
import { get, post, useAction } from '@/lib/api';
import { Failure, Field } from '@/lib/ui';

export default function Login() {
  const { busy, error, run } = useAction();
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    void run(async () => {
      await post('/api/auth/login', { email: form.get('email'), password: form.get('password') });
      await get('/api/auth/csrf'); // the token belongs to the signed-in user
      window.location.assign((await get<{ isAdmin: boolean }>('/api/auth/me')).isAdmin ? '/admin' : '/planroom');
    });
  };
  return (
    <main className="narrow">
      <p className="eyebrow">BidAggregator</p>
      <h1>Sign in</h1>
      <p className="muted">For plan rooms and BidAggregator staff. Firms answer from the link in their email and need no account.</p>
      <form className="card" onSubmit={submit}>
        <fieldset><Field label="Email"><input name="email" type="email" autoComplete="username" required /></Field></fieldset>
        <fieldset><Field label="Password"><input name="password" type="password" autoComplete="current-password" required /></Field></fieldset>
        <Failure>{error}</Failure>
        <button className="primary" disabled={busy}>Sign in</button>
      </form>
    </main>
  );
}
