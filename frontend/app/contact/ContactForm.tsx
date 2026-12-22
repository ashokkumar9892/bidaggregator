'use client';
import Script from 'next/script';
import { useActionState, useEffect, useRef } from 'react';
import { sendContact, type ContactState } from './send';

declare global {
  interface Window {
    turnstile?: {
      render: (el: HTMLElement, options: { sitekey: string; theme?: string }) => string;
      reset: (id?: string) => void;
    };
  }
}

// Cloudflare's published test site key (always passes) keeps the form usable on a developer's computer.
const siteKey = process.env.NEXT_PUBLIC_TURNSTILE_SITE_KEY ?? '1x00000000000000000000AA';

export function ContactForm() {
  const [state, action, busy] = useActionState<ContactState, FormData>(sendContact, {});
  const box = useRef<HTMLDivElement>(null);
  const widget = useRef<string>(undefined);

  const renderWidget = () => {
    if (box.current && window.turnstile && widget.current === undefined) {
      widget.current = window.turnstile.render(box.current, { sitekey: siteKey, theme: 'light' });
    }
  };
  useEffect(renderWidget, []);
  // A Turnstile token works once, so a failed send needs a fresh check.
  useEffect(() => { if (state.error && widget.current !== undefined) window.turnstile?.reset(widget.current); }, [state]);

  if (state.ok) {
    return (
      <div className="card site-form" role="status">
        <h3>Thank you</h3>
        <p className="muted">Your message is on its way. We&apos;ll get back to you soon.</p>
      </div>
    );
  }

  return (
    <form className="card site-form" action={action}>
      <Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit" onReady={renderWidget} />
      <h3>Contact us</h3>
      <div className="site-fields">
        <label className="field"><span>Your name</span><input name="name" autoComplete="name" required maxLength={120} /></label>
        <label className="field"><span>Company or plan room</span><input name="company" autoComplete="organization" maxLength={160} /></label>
        <label className="field"><span>Email</span><input name="email" type="email" autoComplete="email" required maxLength={200} /></label>
        <label className="field"><span>I&apos;m with a</span>
          <select name="role" defaultValue="planroom">
            <option value="planroom">Plan room or builders exchange</option>
            <option value="firm">Certified firm</option>
            <option value="contractor">Contractor</option>
            <option value="other">Other</option>
          </select>
        </label>
        <label className="field site-span"><span>Message</span><textarea name="message" rows={5} required maxLength={5000} /></label>
      </div>
      <label className="site-trap" aria-hidden="true">Website <input name="website" tabIndex={-1} autoComplete="off" /></label>
      {state.error && <p className="error" role="alert">{state.error}</p>}
      <div className="site-send">
        <div ref={box} />
        <button className="primary" disabled={busy}>{busy ? 'Sending…' : 'Send message'}</button>
      </div>
    </form>
  );
}
