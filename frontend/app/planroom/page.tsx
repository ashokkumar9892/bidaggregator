'use client';
import { useRouter } from 'next/navigation';
import { useState, type FormEvent } from 'react';
import { dateTime, money, post, useAction, useData, type ReportType } from '@/lib/api';
import { Failure, Field, Loading } from '@/lib/ui';

interface Offer { id: number; name: string; owner: string; bidAt: string; responseDeadline: string; trades: { id: number; label: string }[] }
interface Report { reportType: ReportType; title: string; amount: number }

const about: Record<ReportType, string> = {
  OutreachRecord: 'Every certified firm asked, when, and what it answered. For a bidder’s good faith effort file.',
  SubList: 'Certified subs that confirmed they are bidding, by trade, with contact details. For contractors.',
  SupplierList: 'Confirmed bidding subs in one trade. For a supply house.',
};

function OrderForm({ offer, reports }: { offer: Offer; reports: Report[] }) {
  const router = useRouter();
  const [type, setType] = useState<ReportType>(reports[0].reportType);
  const { busy, error, run } = useAction();
  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    const tradeId = form.get('tradeId');
    if (await run(() => post('/api/planroom/orders', { projectId: offer.id, reportType: type, tradeId: tradeId ? Number(tradeId) : null, reference: form.get('reference') }))) router.push('/planroom/orders');
  };
  return (
    <form onSubmit={submit}>
      <fieldset>
        <legend>Report</legend>
        <div className="choices">{reports.map(r => (
          <label key={r.reportType}><input type="radio" name={`type-${offer.id}`} checked={type === r.reportType} onChange={() => setType(r.reportType)} />
            <span>{r.title} · {money(r.amount)}<small style={{ fontWeight: 400 }}>{about[r.reportType]}</small></span></label>))}
        </div>
      </fieldset>
      <div className="grid">
        {type === 'SupplierList' && <Field label="Trade"><select name="tradeId" required>{offer.trades.map(t => <option key={t.id} value={t.id}>{t.label}</option>)}</select></Field>}
        <Field label="Your reference" hint="Optional, such as a job number. Printed on the invoice."><input name="reference" maxLength={100} /></Field>
      </div>
      <Failure>{error}</Failure>
      <p style={{ margin: '12px 0 0' }}><button className="primary" disabled={busy}>Order for {money(reports.find(r => r.reportType === type)?.amount)}</button></p>
    </form>
  );
}

export default function Offers() {
  const { data, error } = useData<{ projects: Offer[]; reports: Report[] }>('/api/planroom/offers');
  const [open, setOpen] = useState<number>();
  return (
    <>
      <h1>Order a report</h1>
      <p className="muted">Reports are delivered by email and here, with an invoice, after firms’ answers are due.</p>
      <Failure>{error}</Failure>
      {!data ? !error && <Loading /> : data.projects.length === 0 ? <p>No projects are open for orders right now.</p>
        : data.reports.length === 0 ? <p>No reports can be ordered yet.</p> : data.projects.map(p => (
        <section key={p.id} className="card">
          <h2>{p.name}</h2>
          <dl><dt>Owner</dt><dd>{p.owner}</dd><dt>Bids due</dt><dd>{dateTime(p.bidAt)}</dd><dt>Answers due</dt><dd>{dateTime(p.responseDeadline)}</dd><dt>Trades asked</dt><dd>{p.trades.map(t => t.label).join('; ')}</dd></dl>
          {open === p.id ? <OrderForm offer={p} reports={data.reports} /> : <button className="primary" onClick={() => setOpen(p.id)}>Choose a report</button>}
        </section>))}
    </>
  );
}
