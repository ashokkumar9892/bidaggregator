'use client';
import { useParams } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { get, message, post, useAction } from '@/lib/api';
import { Failure, Loading } from '@/lib/ui';

interface Preferences { legalName: string; optedOut: boolean; preferredTradeIds: number[] | null; preferredCounties: string[] | null; trades: { id: number; label: string }[] }

export default function PreferencesPage() {
  const { token } = useParams<{ token: string }>();
  const [p, setP] = useState<Preferences>();
  const [loadError, setLoadError] = useState<string>();
  const [saved, setSaved] = useState<string>();
  const { busy, error, run } = useAction();
  useEffect(() => { get<Preferences>(`/api/u/${token}`).then(setP, e => setLoadError(message(e))); }, [token]);
  if (!p) return <main className="narrow"><p className="eyebrow">BidAggregator</p>{loadError ? <><h1>This link does not work</h1><p>{loadError}</p></> : <Loading />}</main>;

  const save = async (body: object, text: string) => {
    setSaved(undefined);
    if (!await run(() => post(`/api/u/${token}`, body))) return;
    setSaved(text);
    setP(await get(`/api/u/${token}`));
  };
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    void save({ optOut: false, tradeIds: form.getAll('trade').map(Number), counties: String(form.get('counties')).split(',') }, 'Saved. We will only ask you about these jobs.');
  };
  return (
    <main className="narrow">
      <p className="eyebrow">BidAggregator</p>
      <h1>Choose what we ask you about</h1>
      <p className="muted">For {p.legalName}</p>
      {saved && <p className="notice" role="status">{saved}</p>}
      <Failure>{error}</Failure>
      {p.optedOut && <p><strong>You are not getting any emails from us.</strong> Save your choices below to start again.</p>}
      <form className="card" onSubmit={submit}>
        <fieldset>
          <legend>Trades</legend>
          {p.trades.map(t => <label key={t.id} className="check"><input type="checkbox" name="trade" value={t.id} defaultChecked={!p.preferredTradeIds || p.preferredTradeIds.includes(t.id)} />{t.label}</label>)}
        </fieldset>
        <label className="field"><span>Oregon counties</span><input name="counties" defaultValue={p.preferredCounties?.join(', ')} placeholder="Lane, Linn" /><small>Separate with commas. Leave empty for all counties.</small></label>
        <p style={{ margin: '16px 0 0' }}><button className="primary" disabled={busy}>Save choices</button></p>
      </form>
      {!p.optedOut && (
        <section className="card">
          <h2>Stop all emails</h2>
          <p className="muted">You will not be asked about any job.</p>
          <button disabled={busy} onClick={() => save({ optOut: true }, 'Done. We will not email you again.')}>Stop all emails</button>
        </section>
      )}
    </main>
  );
}
