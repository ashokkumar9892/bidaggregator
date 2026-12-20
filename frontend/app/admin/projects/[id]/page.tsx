'use client';
import { useParams } from 'next/navigation';
import { useState } from 'react';
import { dateTime, post, useAction, useData, type Answer } from '@/lib/api';
import { Failure, Field, Loading, Pill } from '@/lib/ui';

interface Detail {
  name: string; owner: string; county: string | null; bidAt: string; fundingProgram: string | null; goalPercent: number | null; estimateBracket: string | null; plansUrl: string | null;
  responseDeadline: string; outreachStartedAt: string | null; matchedWithEmail: number | null; withoutEmail: string[] | null;
  trades: { id: number; label: string; matched: number | null }[];
  coverage: { trade: string; asked: number; bidding: number; notBidding: number; notSure: number; noReply: number }[];
  firms: {
    id: number; firmName: string; email: string; certifications: string; sentAt: string | null; sendError: string | null; remindedAt: string | null; deliveredAt: string | null;
    openedAt: string | null; bouncedAt: string | null; trades: { label: string; answer: Answer | null; answeredAt: string | null }[];
  }[];
}

export default function Project() {
  const { id } = useParams<{ id: string }>();
  const { data: p, error, reload } = useData<Detail>(`/api/admin/projects/${id}`);
  const action = useAction();
  const [supplierTrade, setSupplierTrade] = useState('');
  if (!p) return error ? <Failure>{error}</Failure> : <Loading />;
  const start = async () => {
    if (confirm(`Email ${p.matchedWithEmail} firms now? This cannot be undone.`) && await action.run(() => post(`/api/admin/projects/${id}/start`))) await reload();
  };
  const preview = (type: string, format: string, query = '') => `/api/admin/projects/${id}/preview/${type}.${format}${query}`;
  const trade = supplierTrade || String(p.trades[0]?.id);
  return (
    <>
      <div className="head">
        <div>
          <p className="eyebrow">{p.outreachStartedAt ? 'Responses' : 'Ready to send'}</p>
          <h1>{p.name}</h1>
          <p className="muted">{[p.owner, p.county && `${p.county} County`, p.fundingProgram, p.goalPercent != null && `Goal ${p.goalPercent}%`, p.estimateBracket].filter(Boolean).join(' · ')}</p>
        </div>
        <button onClick={reload}>Refresh</button>
      </div>
      <dl><dt>Answers due</dt><dd>{dateTime(p.responseDeadline)}</dd><dt>Bids due</dt><dd>{dateTime(p.bidAt)}</dd>{p.plansUrl && <><dt>Plans</dt><dd><a href={p.plansUrl} target="_blank" rel="noreferrer">{p.plansUrl}</a></dd></>}</dl>
      <Failure>{action.error ?? error}</Failure>

      {!p.outreachStartedAt ? (
        <section className="card">
          <h2>Firms that will be asked</h2>
          <table><tbody>{p.trades.map(t => <tr key={t.id}><td>{t.label}</td><td className="num">{t.matched}</td></tr>)}</tbody></table>
          <p className="muted">A firm in several trades gets one email covering all of them.</p>
          {!!p.withoutEmail?.length && <p>No email address, so they cannot be asked: {p.withoutEmail.join(', ')}. Add one under Firms.</p>}
          <button className="primary" disabled={action.busy || !p.matchedWithEmail} onClick={start}>Email {p.matchedWithEmail} firms</button>
        </section>
      ) : (
        <>
          <section className="card scroll">
            <h2>Coverage by trade</h2>
            <table>
              <thead><tr><th>Trade</th><th className="num">Asked</th><th className="num">Bidding</th><th className="num">Not bidding</th><th className="num">Not sure</th><th className="num">No reply</th></tr></thead>
              <tbody>{p.coverage.map(c => <tr key={c.trade}><td>{c.trade}</td><td className="num">{c.asked}</td><td className="num">{c.bidding}</td><td className="num">{c.notBidding}</td><td className="num">{c.notSure}</td><td className="num">{c.noReply}</td></tr>)}</tbody>
            </table>
          </section>
          <section className="card scroll">
            <h2>Firms</h2>
            <table>
              <thead><tr><th>Firm</th><th>Trade</th><th>Answer</th><th>Notice</th></tr></thead>
              <tbody>{p.firms.flatMap(f => f.trades.map((t, n) => (
                <tr key={`${f.id}-${t.label}`}>
                  <td>{n === 0 && <>{f.firmName}<small>{f.certifications} · {f.email}</small></>}</td>
                  <td>{t.label}</td>
                  <td><Pill answer={t.answer} undeliverable={!!f.bouncedAt} />{t.answeredAt && <small>{dateTime(t.answeredAt)}{t.answeredAt > p.responseDeadline && ', late'}</small>}</td>
                  <td>{n === 0 && <small>
                    {f.sentAt ? `Sent ${dateTime(f.sentAt)}` : f.sendError ? `Not sent yet: ${f.sendError}` : 'Waiting to send'}
                    {f.deliveredAt && <><br />Delivered {dateTime(f.deliveredAt)}</>}{f.openedAt && <><br />Opened {dateTime(f.openedAt)}</>}{f.remindedAt && <><br />Reminded {dateTime(f.remindedAt)}</>}
                  </small>}</td>
                </tr>)))}
              </tbody>
            </table>
          </section>
          <section className="card">
            <h2>Preview reports</h2>
            <p className="muted">As they would look if delivered now. Deliver ordered reports under Orders.</p>
            <p>Outreach record: <a href={preview('OutreachRecord', 'pdf')}>PDF</a> · <a href={preview('OutreachRecord', 'csv')}>Spreadsheet</a></p>
            <p>Bidding subs by trade: <a href={preview('SubList', 'pdf')}>PDF</a> · <a href={preview('SubList', 'csv')}>Spreadsheet</a></p>
            <div style={{ maxWidth: 360 }}><Field label="Supplier list for"><select value={trade} onChange={e => setSupplierTrade(e.target.value)}>{p.trades.map(t => <option key={t.id} value={t.id}>{t.label}</option>)}</select></Field></div>
            <p style={{ marginTop: 8 }}><a href={preview('SupplierList', 'pdf', `?tradeId=${trade}`)}>PDF</a> · <a href={preview('SupplierList', 'csv', `?tradeId=${trade}`)}>Spreadsheet</a></p>
          </section>
        </>
      )}
    </>
  );
}
