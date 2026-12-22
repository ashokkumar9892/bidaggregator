import { ContactForm } from './contact/ContactForm';
import { SiteFooter, SiteHeader } from './site';

const coverage: [string, string, string, boolean?][] = [
  ['Div 26 · Electrical', '3 bidding', '· 1 declined · 1 no reply'],
  ['Div 32 · Asphalt paving', '1 bidding', '· 1 not sure'],
  ['Div 32 · Hydroseeding', '2 bidding', '· 2 declined'],
  ['Div 09 · Striping', 'No one bidding yet', '· follow-up sent', true],
];

const steps: [string, string][] = [
  ['The plan room registers the job', "Project, bid date, trades to survey and who's bidding as prime. If another plan room has the same job, they share one outreach."],
  ['We ask certified firms by trade', 'One email per firm per trade, naming the contractors bidding the job, with a link to the plans.'],
  ['Firms answer with one tap', "Yes, no or not sure. Firms that don't answer get a follow-up, and every contact is dated and logged."],
  ['Contractors order the record', "Through their plan room: who was contacted, who's bidding, who declined and who didn't reply, plus coverage by trade."],
];

const audiences: [string, string, string[]][] = [
  ['Plan rooms', 'accent', [
    'A new product to offer members, priced and billed by you',
    'No extra data entry beyond registering the job',
    'Overlapping plan rooms share one outreach at the same price',
    'Your name and members stay yours',
  ]],
  ['Certified firms', 'teal', [
    "Invitations to public jobs in your trade, naming who's bidding",
    'Answer with one click, no account needed',
    'We never ask for your prices',
    'Unsubscribe any time',
  ]],
  ['Contractors', 'ink', [
    'Subs: see which primes are bidding the job',
    'Suppliers: see which subs are bidding, by trade',
    'Primes: a dated record of outreach, by trade',
    "Find certified firms you haven't worked with before",
    'Order through your plan room',
  ]],
];

const trust: [string, string][] = [
  ['No prices, ever', "We record who's bidding, not what anyone bids."],
  ['Information walls', 'Suppliers see subs only. Primes never see suppliers or other primes.'],
  ['Built by a bidder', 'Designed by an Oregon contractor with 50 years of public bidding.'],
];

export default function Home() {
  return (
    <>
      <SiteHeader />
      <section className="site-hero">
        <div className="site-wrap site-hero-grid">
          <div>
            <p className="eyebrow site-gold">For plan rooms and builders exchanges</p>
            <h1>Who&apos;s bidding, by discipline.</h1>
            <p className="site-lead">
              BidAggregator asks certified subcontractors and suppliers, trade by trade, whether they&apos;re bidding your members&apos;
              public jobs. Their one-tap answers become a dated outreach record your contractors can keep with their bid.
            </p>
            <div className="row">
              <a className="button primary" href="#contact">Talk to us about a pilot</a>
              <a className="button site-ghost" href="#how">See how it works</a>
            </div>
          </div>
          <div className="card site-sample" aria-label="Sample bid coverage">
            <p className="eyebrow">Sample · Bid coverage</p>
            <strong className="site-sample-title">Riverbend Airport — Taxiway C</strong>
            <small>Bids open Jan 28 · 22 certified firms asked</small>
            <ul>
              {coverage.map(([trade, lead, rest, gap]) => (
                <li key={trade} className={gap ? 'gap' : undefined}>
                  <strong>{trade}</strong>
                  <span><b>{lead}</b> {rest}</span>
                </li>
              ))}
            </ul>
          </div>
        </div>
      </section>

      <main className="site">
        <section id="how" className="site-wrap site-section">
          <p className="eyebrow">How it works</p>
          <h2>Four steps, and no prices ever change hands</h2>
          <ol className="site-steps">
            {steps.map(([title, text], i) => (
              <li key={title} className="card">
                <span className="site-num">{i + 1}</span>
                <h3>{title}</h3>
                <p className="muted">{text}</p>
              </li>
            ))}
          </ol>
        </section>

        <section id="who" className="site-wrap site-section">
          <p className="eyebrow">Who it&apos;s for</p>
          <h2>Everyone on the job sees only what they should</h2>
          <div className="site-audiences">
            {audiences.map(([title, color, points]) => (
              <div key={title} className={`card site-${color}`}>
                <h3>{title}</h3>
                <ul>{points.map((p) => <li key={p}>{p}</li>)}</ul>
              </div>
            ))}
          </div>
        </section>

        <section className="site-trust">
          <div className="site-wrap">
            {trust.map(([title, text]) => (
              <div key={title}>
                <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="10" /><path d="m7.5 12.5 3 3 6-6.5" /></svg>
                <div><strong>{title}</strong><p className="muted">{text}</p></div>
              </div>
            ))}
          </div>
        </section>

        <section id="contact" className="site-wrap site-section site-contact">
          <div>
            <h2 className="site-big">Now looking for pilot plan rooms</h2>
            <p className="site-lead muted">
              We&apos;re looking for Oregon plan rooms and builders exchanges to pilot BidAggregator with their members. Certified firms
              with questions about our emails are welcome to write too. Send us a note and we&apos;ll get back to you.
            </p>
          </div>
          <ContactForm />
        </section>
      </main>
      <SiteFooter />
    </>
  );
}

export const metadata = { title: "BidAggregator — Who's bidding, by discipline" };
