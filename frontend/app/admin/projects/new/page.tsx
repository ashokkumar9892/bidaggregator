'use client';
import { useRouter } from 'next/navigation';
import type { FormEvent } from 'react';
import { post, useAction, useData } from '@/lib/api';
import { Failure, Field } from '@/lib/ui';

export default function NewProject() {
  const router = useRouter();
  const { data: trades, error: loadError } = useData<{ id: number; label: string }[]>('/api/admin/trades');
  const { busy, error, run } = useAction();
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    const text = (name: string) => String(form.get(name) ?? '').trim() || null;
    void run(async () => {
      const { id } = await post<{ id: number }>('/api/admin/projects', {
        name: text('name'), owner: text('owner'), county: text('county'), bidAt: text('bidAt'), responseDeadline: text('responseDeadline'), fundingProgram: text('fundingProgram'),
        goalPercent: text('goalPercent') && Number(text('goalPercent')), estimateBracket: text('estimateBracket'), plansUrl: text('plansUrl'), tradeIds: form.getAll('trade').map(Number),
      });
      router.push(`/admin/projects/${id}`);
    });
  };
  return (
    <>
      <p className="eyebrow">Step 1</p>
      <h1>Post a project</h1>
      <p className="muted">Nothing is sent yet. You will see how many firms match before outreach starts.</p>
      <form className="card" onSubmit={submit}>
        <div className="grid">
          <Field label="Project name"><input name="name" maxLength={200} required /></Field>
          <Field label="Owner"><input name="owner" maxLength={200} required /></Field>
          <Field label="County" hint="Firms that chose other counties are left out."><input name="county" maxLength={80} /></Field>
          <Field label="Plans link"><input name="plansUrl" type="url" maxLength={1000} placeholder="https://" /></Field>
          <Field label="Bids due" hint="Pacific time"><input name="bidAt" type="datetime-local" required /></Field>
          <Field label="Firms must answer by" hint="Pacific time. A reminder goes out in the last 24 hours."><input name="responseDeadline" type="datetime-local" required /></Field>
          <Field label="Funding program"><input name="fundingProgram" maxLength={120} placeholder="Federal (FAA), DBE goal" /></Field>
          <Field label="Goal, percent"><input name="goalPercent" type="number" min={0} max={100} step="0.01" /></Field>
          <Field label="Engineer's estimate bracket" hint="A public range only. Never enter bid prices."><input name="estimateBracket" maxLength={60} /></Field>
        </div>
        <fieldset style={{ marginTop: 20 }}>
          <legend>Trades to contact</legend>
          <div className="grid" style={{ gap: 0 }}>{trades?.map(t => <label key={t.id} className="check"><input type="checkbox" name="trade" value={t.id} />{t.label}</label>)}</div>
        </fieldset>
        <Failure>{error ?? loadError}</Failure>
        <button className="primary" disabled={busy}>Save project</button>
      </form>
    </>
  );
}
