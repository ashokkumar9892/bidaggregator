import Link from 'next/link';
import type { ReactNode } from 'react';

/** Header and footer of the public pages. */
export function SiteHeader() {
  return (
    <header className="site-top">
      <div className="site-wrap">
        <Link href="/" className="site-brand">BidAggregator</Link>
        <nav aria-label="Main">
          <a href="/#how">How it works</a>
          <a href="/#who">Who it&apos;s for</a>
          <a href="/#contact">Contact</a>
          <Link href="/login" className="site-signin">Plan room sign in</Link>
        </nav>
      </div>
    </header>
  );
}

export function SiteFooter() {
  return (
    <footer className="site-foot">
      <div className="site-wrap">
        <p>© {new Date().getFullYear()} BidAggregator. The outreach record documents contacts and responses; it is not by itself a complete good faith effort submission.</p>
        <nav aria-label="Legal">
          <Link href="/privacy">Privacy</Link>
          <Link href="/terms">Terms</Link>
          <Link href="/unsubscribe">Unsubscribe</Link>
        </nav>
      </div>
    </footer>
  );
}

/** A public page whose wording is still being written. */
export function Placeholder({ title, children }: { title: string; children: ReactNode }) {
  return (
    <>
      <SiteHeader />
      <main className="site site-wrap site-section site-placeholder">
        <h1>{title}</h1>
        {children}
        <p><Link href="/">Back to the home page</Link></p>
      </main>
      <SiteFooter />
    </>
  );
}
