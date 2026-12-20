'use client';
import { useState } from 'react';
import { date, dateTime, money, post, reportText, useAction, useData, type Order } from '@/lib/api';
import { Failure, Field, Loading, OrderStatus } from '@/lib/ui';

export default function Orders() {
  const [month, setMonth] = useState('');
  const { data, error, reload } = useData<Order[]>(`/api/admin/orders?month=${month}`);
  const { busy, error: failed, run } = useAction();
  const [note, setNote] = useState<string>();
  const deliver = async (o: Order) => {
    setNote(undefined);
    await run(async () => {
      const { emailed } = await post<{ emailed: boolean }>(`/api/admin/orders/${o.id}/deliver`);
      setNote(emailed ? `Delivered to ${o.planRoom} by email.` : `The report and invoice are ready for ${o.planRoom} to download, but the email failed. Press Resend email to try again.`);
    });
    await reload();
  };
  const cancel = async (o: Order) => {
    if (confirm(`Cancel this order from ${o.planRoom}?`)) {
      await run(() => post(`/api/admin/orders/${o.id}/cancel`));
      await reload();
    }
  };
  const delivered = data?.filter(o => o.deliveredAt) ?? [];
  const totals = [...new Set(delivered.map(o => o.planRoom))].sort().map(room => ({ room, orders: delivered.filter(o => o.planRoom === room) }));
  return (
    <>
      <div className="head">
        <h1>Orders</h1>
        <div className="row"><Field label="Month"><input type="month" value={month} onChange={e => setMonth(e.target.value)} /></Field><a className="button" href={`/api/admin/orders.csv?month=${month}`}>Download spreadsheet</a></div>
      </div>
      <Failure>{failed ?? error}</Failure>
      {note && <p className="notice" role="status">{note}</p>}
      {!data ? !error && <Loading /> : data.length === 0 ? <p>No orders{month && ' in this month'}.</p> : (
        <>
          {totals.length > 0 && (
            <section className="card">
              <h2>Delivered, by plan room{month && `, ${month}`}</h2>
              <table><tbody>{totals.map(t => <tr key={t.room}><td>{t.room}</td><td className="num">{t.orders.length} {t.orders.length === 1 ? 'report' : 'reports'}</td><td className="num">{money(t.orders.reduce((sum, o) => sum + o.fee, 0))}</td></tr>)}</tbody></table>
            </section>)}
          <div className="card scroll">
            <table>
              <thead><tr><th>Plan room</th><th>Report</th><th>Status</th><th className="num">Fee</th><th>Action</th></tr></thead>
              <tbody>{data.map(o => {
                const early = new Date(o.responseDeadline) > new Date();
                return (
                  <tr key={o.id}>
                    <td>{o.planRoom}<small>{o.reference || 'No reference'} · {date(o.orderedAt)}</small></td>
                    <td>{reportText[o.reportType]}<small>{o.project}{o.trade && ` · ${o.trade}`}</small></td>
                    <td><OrderStatus o={o} /><small>{o.invoiceNumber ? `Invoice BA-${o.invoiceNumber}, ${date(o.deliveredAt)}` : !o.cancelledAt && early ? `Answers due ${dateTime(o.responseDeadline)}` : ''}</small></td>
                    <td className="num">{money(o.fee)}</td>
                    <td><div className="row">
                      {!o.cancelledAt && !o.emailedAt && <button className="primary" disabled={busy || (!o.deliveredAt && early)} onClick={() => deliver(o)}>{o.deliveredAt ? 'Resend email' : 'Deliver'}</button>}
                      {!o.cancelledAt && !o.deliveredAt && <button disabled={busy} onClick={() => cancel(o)}>Cancel</button>}
                    </div></td>
                  </tr>);
              })}</tbody>
            </table>
          </div>
        </>
      )}
    </>
  );
}
