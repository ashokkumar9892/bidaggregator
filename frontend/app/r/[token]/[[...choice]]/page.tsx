'use client';
import { useParams } from 'next/navigation';
import { useEffect, useState, type FormEvent } from 'react';
import { answerText, dateTime, get, message, post, useAction, type Answer } from '@/lib/api';
import { Failure, Loading } from '@/lib/ui';

interface Page {
  firmName: string; projectName: string; owner: string; bidAt: string; responseDeadline: string; plansUrl: string | null; shareWithSuppliers: boolean;
  trades: { id: number; label: string; answer: Answer | null }[];
}

const tapped: Record<string, Answer> = { yes: 'Bidding', no: 'NotBidding', unsure: 'NotSure' };
const labels: Record<Answer, string> = { Bidding: 'Yes, we’re bidding', NotBidding: 'No', NotSure: 'Not sure' };

export default function Respond() {
  const params = useParams<{ token: string; choice?: string[] }>();
  const token = params.token;
  const choice = params.choice?.[0] ?? '';
  const [page, setPage] = useState<Page>();
  const [loadError, setLoadError] = useState<string>();
  const [answers, setAnswers] = useState<Record<number, Answer>>({});
  const [share, setShare] = useState(true);
  const [saved, setSaved] = useState(false);
  const { busy, error, run } = useAction();

  // The tapped answer is only filled in. Mail scanners open links on their own, so nothing is recorded until the button is pressed.
  useEffect(() => {
    get<Page>(`/api/r/${token}`).then(p => {
      setPage(p);
      setShare(p.shareWithSuppliers);
      setAnswers(Object.fromEntries(p.trades.map(t => [t.id, tapped[choice] ?? t.answer]).filter(([, a]) => a)));
    }, e => setLoadError(message(e)));
  }, [token, choice]);

  if (!page) return <main className="narrow"><p className="eyebrow">BidAggregator</p>{loadError ? <><h1>This link does not work</h1><p>{loadError}</p></> : <Loading />}</main>;

  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const comment = new FormData(e.currentTarget).get('comment');
    if (await run(() => post(`/api/r/${token}`, { answers, shareWithSuppliers: share, comment }))) {
      setSaved(true);
      window.scrollTo(0, 0);
    }
  };
  if (saved) return (
    <main className="narrow">
      <p className="eyebrow">BidAggregator</p>
      <h1>Thank you. Your answer is recorded.</h1>
      <div className="card">
        <dl>{page.trades.map(t => <div key={t.id} style={{ display: 'contents' }}><dt>{t.label}</dt><dd>{answerText[answers[t.id]]}</dd></div>)}</dl>
        <p>You can change it until {dateTime(page.bidAt)} with the same link.</p>
        <button onClick={() => setSaved(false)}>Change my answer</button>
      </div>
    </main>
  );
  return (
    <main className="narrow">
      <p className="eyebrow">BidAggregator</p>
      <h1>Are you bidding {page.projectName}?</h1>
      <p className="muted">For {page.firmName}</p>
      <form className="card" onSubmit={submit}>
        <dl>
          <dt>Owner</dt><dd>{page.owner}</dd><dt>Bids due</dt><dd>{dateTime(page.bidAt)}</dd><dt>Answer by</dt><dd>{dateTime(page.responseDeadline)}</dd>
          {page.plansUrl && <><dt>Plans</dt><dd><a href={page.plansUrl} target="_blank" rel="noreferrer">View plans</a></dd></>}
        </dl>
        {page.trades.map(t => (
          <fieldset key={t.id}>
            <legend>{t.label}</legend>
            <div className="choices">{(Object.keys(labels) as Answer[]).map(a => (
              <label key={a}><input type="radio" name={`trade-${t.id}`} checked={answers[t.id] === a} onChange={() => setAnswers(x => ({ ...x, [t.id]: a }))} />{labels[a]}</label>))}</div>
          </fieldset>))}
        <label className="field"><span>Anything to add? (optional)</span><textarea name="comment" rows={2} maxLength={2000} /><small>Please do not include prices. Send quotes directly to contractors.</small></label>
        <label className="check" style={{ margin: '12px 0' }}><input type="checkbox" checked={share} onChange={e => setShare(e.target.checked)} />If we’re bidding, supply houses in our trade may see our contact details</label>
        <p className="muted">Contractors bidding this job may see your answer.</p>
        <Failure>{error}</Failure>
        <button className="primary" style={{ width: '100%', padding: 14 }} disabled={busy || !page.trades.every(t => answers[t.id])}>Send answer</button>
      </form>
    </main>
  );
}
