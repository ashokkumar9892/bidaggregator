'use client';
import { useState, type FormEvent } from 'react';
import { post, put, useAction, useData, type ReportType } from '@/lib/api';
import { Failure, Field, Loading } from '@/lib/ui';

interface Room { id: number; name: string; contactName: string | null; email: string; billingAddress: string; isActive: boolean; users: string[] }
interface Price { reportType: ReportType; title: string; amount: number | null }

function RoomForm({ room, done }: { room?: Room; done: () => void }) {
  const { busy, error, run } = useAction();
  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    const data = new FormData(form);
    const body = { ...Object.fromEntries(data), isActive: room ? data.has('isActive') : true };
    if (await run(() => (room ? put(`/api/admin/planrooms/${room.id}`, body) : post('/api/admin/planrooms', body)))) {
      if (!room) form.reset();
      done();
    }
  };
  return (
    <form onSubmit={submit}>
      <div className="grid">
        <Field label="Name"><input name="name" defaultValue={room?.name} maxLength={150} required /></Field>
        <Field label="Contact"><input name="contactName" defaultValue={room?.contactName ?? ''} maxLength={150} /></Field>
        <Field label="Email for reports and invoices"><input name="email" type="email" defaultValue={room?.email} required /></Field>
        <Field label="Billing address"><textarea name="billingAddress" rows={2} defaultValue={room?.billingAddress} maxLength={500} required /></Field>
      </div>
      {room && <label className="check"><input type="checkbox" name="isActive" defaultChecked={room.isActive} />Active (staff can sign in and order)</label>}
      <Failure>{error}</Failure>
      <p style={{ margin: '12px 0 0' }}><button className={room ? '' : 'primary'} disabled={busy}>{room ? 'Save changes' : 'Add plan room'}</button></p>
    </form>
  );
}

function Accounts({ room, done }: { room: Room; done: () => void }) {
  const { busy, error, run } = useAction();
  const [created, setCreated] = useState<{ email: string; password: string }>();
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    const email = String(new FormData(form).get('email'));
    if (room.users.includes(email.trim().toLowerCase()) && !confirm(`Give ${email} a new password? The old one stops working.`)) return;
    void run(async () => {
      const { password } = await post<{ password: string }>(`/api/admin/planrooms/${room.id}/accounts`, { email });
      setCreated({ email, password });
      form.reset();
      done();
    });
  };
  return (
    <div style={{ marginTop: 20 }}>
      <p>Sign-ins: {room.users.join(', ') || 'none yet'}</p>
      <form className="row" onSubmit={submit}>
        <input name="email" type="email" required aria-label={`Staff email for ${room.name}`} placeholder="Staff email" style={{ maxWidth: 300 }} />
        <button disabled={busy}>Create sign-in or reset password</button>
      </form>
      <Failure>{error}</Failure>
      {created && <p className="notice" role="status">Password for {created.email}: <code>{created.password}</code><br />Pass it on now. It is not shown again.</p>}
    </div>
  );
}

function PriceForm({ price, done }: { price: Price; done: () => void }) {
  const { busy, error, run } = useAction();
  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const amount = String(new FormData(e.currentTarget).get('amount'));
    if (await run(() => put(`/api/admin/prices/${price.reportType}`, { amount: amount ? Number(amount) : null }))) done();
  };
  return (
    <form onSubmit={submit}>
      <label className="field"><span>{price.title}</span>
        <div className="row" style={{ flexWrap: 'nowrap' }}>$<input name="amount" type="number" min={0} step="0.01" defaultValue={price.amount ?? ''} /><button disabled={busy}>Save</button></div>
        {price.amount == null && <small>No price yet, so it cannot be ordered.</small>}
      </label>
      <Failure>{error}</Failure>
    </form>
  );
}

export default function PlanRooms() {
  const rooms = useData<Room[]>('/api/admin/planrooms');
  const prices = useData<Price[]>('/api/admin/prices');
  return (
    <>
      <h1>Plan rooms</h1>
      <p className="muted">Each plan room sees only its own orders.</p>
      <Failure>{rooms.error ?? prices.error}</Failure>
      <section className="card">
        <h2>Report prices</h2>
        <p className="muted">The same for every plan room. A change applies to new orders.</p>
        <div className="grid">{prices.data?.map(p => <PriceForm key={p.reportType} price={p} done={prices.reload} />)}</div>
      </section>
      {!rooms.data ? !rooms.error && <Loading /> : rooms.data.map(r => (
        <section key={r.id} className="card"><h2>{r.name}{!r.isActive && ' (inactive)'}</h2><RoomForm room={r} done={rooms.reload} /><Accounts room={r} done={rooms.reload} /></section>))}
      <section className="card"><h2>Add a plan room</h2><RoomForm done={rooms.reload} /></section>
    </>
  );
}
