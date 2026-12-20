'use client';
import { useState } from 'react';
import { answerText, dateTime, post, useAction, useData, type Answer } from '@/lib/api';
import { Failure, Loading } from '@/lib/ui';

interface Reply { id: number; body: string; source: 'AnswerPage' | 'Email'; receivedAt: string; firm: string; project: string; trades: { id: number; label: string; answer: Answer | null; ai: string | null }[] }

function Review({ reply, done }: { reply: Reply; done: () => void }) {
  const [answers, setAnswers] = useState<Record<number, Answer>>({});
  const { busy, error, run } = useAction();
  return (
    <section className="card">
      <h2>{reply.firm}</h2>
      <p className="muted">{reply.project} · {reply.source === 'Email' ? 'Email reply' : 'Comment on the answer page'} · {dateTime(reply.receivedAt)}</p>
      <p style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{reply.body}</p>
      {reply.trades.map(t => (
        <fieldset key={t.id}>
          <label className="field"><span>{t.label}</span>
            <select value={answers[t.id] ?? ''} onChange={e => setAnswers(a => {
              const { [t.id]: _, ...rest } = a;
              return e.target.value ? { ...rest, [t.id]: e.target.value as Answer } : rest;
            })}>
              <option value="">Keep: {t.answer ? answerText[t.answer] : 'No reply'}</option>
              {Object.entries(answerText).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
            {t.ai && <small>AI read this as: {t.ai === 'NotBidding' ? 'not bidding' : t.ai.toLowerCase()}</small>}
          </label>
        </fieldset>))}
      <Failure>{error}</Failure>
      <button className="primary" disabled={busy} onClick={async () => { if (await run(() => post(`/api/admin/replies/${reply.id}`, { answers }))) done(); }}>Save and remove from list</button>
    </section>
  );
}

export default function Replies() {
  const { data, error, reload } = useData<Reply[]>('/api/admin/replies');
  return (
    <>
      <h1>Replies to review</h1>
      <p className="muted">Written replies that were unclear, or that disagree with an answer the firm already gave. Dollar amounts are removed automatically.</p>
      <Failure>{error}</Failure>
      {!data ? !error && <Loading /> : data.length === 0 ? <p>Nothing to review.</p> : data.map(r => <Review key={r.id} reply={r} done={reload} />)}
    </>
  );
}
