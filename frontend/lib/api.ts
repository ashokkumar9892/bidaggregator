'use client';
import { useCallback, useEffect, useState } from 'react';

export class ApiError extends Error {
  constructor(message: string, public status: number, public type?: string) { super(message); }
}

async function call<T>(method: string, path: string, body?: unknown, retry = true): Promise<T> {
  const headers: Record<string, string> = {};
  if (method !== 'GET') {
    if (!csrfToken()) await fetch('/api/auth/csrf');
    headers['X-XSRF-TOKEN'] = csrfToken();
  }
  const form = body instanceof FormData;
  if (body !== undefined && !form) headers['Content-Type'] = 'application/json';
  const response = await fetch(path, { method, headers, body: form ? body : body === undefined ? undefined : JSON.stringify(body) });
  const text = await response.text();
  const json = text && response.headers.get('content-type')?.includes('json') ? JSON.parse(text) : undefined;
  if (response.ok) return json as T;
  if (json?.type === 'csrf' && retry) {
    await fetch('/api/auth/csrf');
    return call(method, path, body, false);
  }
  const details = json?.errors ? Object.values(json.errors as Record<string, string[]>).flat().join(' ') : json?.title;
  throw new ApiError(
    response.status === 429 ? 'Too many tries. Please wait a minute.' : details || 'Something went wrong. Please try again.', response.status, json?.type);
}

const csrfToken = () => decodeURIComponent(document.cookie.match(/(?:^|; )XSRF-TOKEN=([^;]*)/)?.[1] ?? '');

export const get = <T>(path: string) => call<T>('GET', path);
export const post = <T = void>(path: string, body?: unknown) => call<T>('POST', path, body);
export const put = <T = void>(path: string, body?: unknown) => call<T>('PUT', path, body);

export const message = (e: unknown) => (e instanceof Error ? e.message : 'Something went wrong. Please try again.');

export function useData<T>(path: string) {
  const [data, setData] = useState<T>();
  const [error, setError] = useState<string>();
  const load = useCallback(async () => {
    try {
      setData(await get<T>(path));
      setError(undefined);
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) window.location.assign('/login');
      else setError(message(e));
    }
  }, [path]);
  useEffect(() => { void load(); }, [load]);
  return { data, error, reload: load };
}

/** Runs one change at a time and keeps its error for display. */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const run = async (action: () => Promise<unknown>) => {
    setBusy(true);
    setError(undefined);
    try {
      await action();
      return true;
    } catch (e) {
      setError(message(e));
      return false;
    } finally {
      setBusy(false);
    }
  };
  return { busy, error, run };
}

const zone = 'America/Los_Angeles';
const day = new Intl.DateTimeFormat('en-US', { timeZone: zone, month: 'short', day: 'numeric', year: 'numeric' });
const dayTime = new Intl.DateTimeFormat('en-US', { timeZone: zone, month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
export const date = (iso?: string | null) => (iso ? day.format(new Date(iso)) : '');
/** Everyone works on Oregon time, wherever the browser is. */
export const dateTime = (iso?: string | null) => (iso ? `${dayTime.format(new Date(iso))} PT` : '');
export const money = (n?: number | null) => (n == null ? '' : `$${n.toFixed(2)}`);

export type Answer = 'Bidding' | 'NotBidding' | 'NotSure';
export type ReportType = 'OutreachRecord' | 'SubList' | 'SupplierList';
export const answerText: Record<Answer, string> = { Bidding: 'Bidding', NotBidding: 'Not bidding', NotSure: 'Not sure' };
export const reportText: Record<ReportType, string> = { OutreachRecord: 'Outreach record', SubList: 'Bidding subs by trade', SupplierList: 'Supplier list, one trade' };
export interface Order {
  id: number; planRoom: string; project: string; responseDeadline: string; reportType: ReportType; trade: string | null; reference: string; fee: number;
  orderedAt: string; deliveredAt: string | null; emailedAt: string | null; cancelledAt: string | null; invoiceNumber: number | null;
}
