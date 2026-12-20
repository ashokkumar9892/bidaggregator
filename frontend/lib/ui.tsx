'use client';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { useEffect, type ReactNode } from 'react';
import { answerText, post, useData, type Answer, type Order } from './api';

export const Failure = ({ children }: { children?: ReactNode }) => (children ? <p className="error" role="alert">{children}</p> : null);
export const Loading = () => <p className="muted" role="status">Loading…</p>;

export function Pill({ answer, undeliverable }: { answer: Answer | null; undeliverable?: boolean }) {
  if (answer) return <span className={`pill ${answer}`}>{answerText[answer]}</span>;
  return <span className={`pill ${undeliverable ? 'bad' : ''}`}>{undeliverable ? 'Undeliverable' : 'No reply yet'}</span>;
}

export const OrderStatus = ({ o }: { o: Order }) => (
  <span className={`pill ${o.deliveredAt ? 'Bidding' : o.cancelledAt ? '' : 'NotSure'}`}>{o.deliveredAt ? 'Delivered' : o.cancelledAt ? 'Cancelled' : 'Open'}</span>
);

export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactNode }) {
  return <label className="field"><span>{label}</span>{children}{hint && <small>{hint}</small>}</label>;
}

/** Signed-in frame. The API enforces access; this only sends people to the right place. */
export function Shell({ admin, links, children }: { admin: boolean; links: [string, string][]; children: ReactNode }) {
  const { data: me, error } = useData<{ email: string; planRoom: string | null; isAdmin: boolean }>('/api/auth/me');
  const path = usePathname();
  const wrongPlace = me && me.isAdmin !== admin;
  useEffect(() => { if (wrongPlace) window.location.replace(me.isAdmin ? '/admin' : '/planroom'); }, [wrongPlace, me]);
  const signOut = async () => { await post('/api/auth/logout'); window.location.assign('/login'); };
  return (
    <>
      <header className="top">
        <strong>BidAggregator</strong>
        <nav>{links.map(([href, label]) => <Link key={href} href={href} aria-current={path === href ? 'page' : undefined}>{label}</Link>)}</nav>
        <span className="who">{me?.planRoom ?? me?.email}</span>
        <button className="link" onClick={signOut}>Sign out</button>
      </header>
      <main className="wide"><Failure>{error}</Failure>{me && !wrongPlace ? children : !error && <Loading />}</main>
    </>
  );
}
