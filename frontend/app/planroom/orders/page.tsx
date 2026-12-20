'use client';
import { date, dateTime, money, reportText, useData, type Order } from '@/lib/api';
import { Failure, Loading, OrderStatus } from '@/lib/ui';

export default function Orders() {
  const { data, error } = useData<Order[]>('/api/planroom/orders');
  return (
    <>
      <h1>Your orders</h1>
      <Failure>{error}</Failure>
      {!data ? !error && <Loading /> : data.length === 0 ? <p>No orders yet.</p> : (
        <div className="card scroll">
          <table>
            <thead><tr><th>Report</th><th>Reference</th><th>Status</th><th className="num">Fee</th><th>Download</th></tr></thead>
            <tbody>{data.map(o => (
              <tr key={o.id}>
                <td>{reportText[o.reportType]}<small>{o.project}{o.trade && ` · ${o.trade}`}</small></td>
                <td>{o.reference || '-'}<small>Ordered {date(o.orderedAt)}</small></td>
                <td><OrderStatus o={o} /><small>{o.deliveredAt ? `${date(o.deliveredAt)}, invoice BA-${o.invoiceNumber}` : !o.cancelledAt && `Delivered after ${dateTime(o.responseDeadline)}`}</small></td>
                <td className="num">{money(o.fee)}</td>
                <td>{o.deliveredAt && <><a href={`/api/planroom/orders/${o.id}/Report`}>Report</a> · <a href={`/api/planroom/orders/${o.id}/Data`}>Spreadsheet</a> · <a href={`/api/planroom/orders/${o.id}/Invoice`}>Invoice</a></>}</td>
              </tr>))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
