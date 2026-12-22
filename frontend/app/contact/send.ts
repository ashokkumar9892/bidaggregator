'use server';

/**
 * Sends a home-page contact message to the owner's inbox. The address lives only in CONTACT_TO_EMAIL on the server,
 * so it never reaches the browser. Every message must pass a Cloudflare Turnstile check first.
 */

export type ContactState = { ok?: boolean; error?: string };

const dev = process.env.NODE_ENV !== 'production';
// Cloudflare's published test secret: always passes. Used only on a developer's computer when no key is set.
const turnstileSecret = process.env.TURNSTILE_SECRET_KEY ?? (dev ? '1x0000000000000000000000000000000AA' : undefined);

const roles: Record<string, string> = {
  planroom: 'Plan room or builders exchange',
  firm: 'Certified firm',
  contractor: 'Contractor',
  other: 'Other',
};

const text = (form: FormData, key: string, max: number) => String(form.get(key) ?? '').trim().slice(0, max);
const oneLine = (s: string) => s.replace(/[\r\n\t]+/g, ' ');

async function passedTurnstile(token: string) {
  if (!turnstileSecret || !token) return false;
  const response = await fetch('https://challenges.cloudflare.com/turnstile/v0/siteverify', {
    method: 'POST',
    body: new URLSearchParams({ secret: turnstileSecret, response: token }),
  });
  return response.ok && ((await response.json()) as { success?: boolean }).success === true;
}

export async function sendContact(_: ContactState, form: FormData): Promise<ContactState> {
  // Bots fill every field, people never see this one.
  if (text(form, 'website', 200)) return { ok: true };

  const name = oneLine(text(form, 'name', 120));
  const company = oneLine(text(form, 'company', 160));
  const email = oneLine(text(form, 'email', 200));
  const role = roles[text(form, 'role', 20)] ?? roles.other;
  const message = text(form, 'message', 5000);

  if (!name || !email || !message) return { error: 'Please fill in your name, email and message.' };
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) return { error: 'Please check your email address.' };
  if (!(await passedTurnstile(text(form, 'cf-turnstile-response', 4096)))) {
    return { error: 'Please complete the "I\'m not a robot" check and try again.' };
  }

  const body = [`Name: ${name}`, `Company: ${company || '(not given)'}`, `Email: ${email}`, `I'm with a: ${role}`, '', message].join('\n');
  const to = process.env.CONTACT_TO_EMAIL;
  // Optional: people copied on every message, separated by commas.
  const cc = (process.env.CONTACT_CC_EMAIL ?? '').split(',').map((a) => a.trim()).filter(Boolean);
  const apiKey = process.env.RESEND_API_KEY;

  if (!to || !apiKey) {
    if (dev) {
      console.log(`[contact form] Email is not set up, so the message is shown here instead:\n${body}`);
      return { ok: true };
    }
    console.error('[contact form] CONTACT_TO_EMAIL or RESEND_API_KEY is not set');
    return { error: 'Sorry, the message could not be sent. Please try again later.' };
  }

  const response = await fetch('https://api.resend.com/emails', {
    method: 'POST',
    headers: { Authorization: `Bearer ${apiKey}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({
      from: process.env.CONTACT_FROM_EMAIL ?? 'BidAggregator <onboarding@resend.dev>',
      to: [to],
      ...(cc.length ? { cc } : {}),
      reply_to: email,
      subject: `Website message from ${name}${company ? `, ${company}` : ''}`,
      text: body,
    }),
  });
  if (!response.ok) {
    console.error(`[contact form] Resend refused the message: ${response.status} ${await response.text()}`);
    return { error: 'Sorry, the message could not be sent. Please try again later.' };
  }
  return { ok: true };
}
