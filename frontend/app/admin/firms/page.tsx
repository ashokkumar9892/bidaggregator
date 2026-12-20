'use client';
import { useState, type FormEvent } from 'react';
import { date, post, put, useAction, useData } from '@/lib/api';
import { Failure, Field, Loading } from '@/lib/ui';

interface Firm {
  id: number; cobidId: string; legalName: string; contactName: string | null; email: string | null; emailOverride: string | null; phone: string | null; phoneOverride: string | null;
  county: string | null; optedOutAt: string | null; certifications: string[];
}

function Row({ firm, done }: { firm: Firm; done: () => void }) {
  const [editing, setEditing] = useState(false);
  const { busy, error, run } = useAction();
  const save = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = new FormData(e.currentTarget);
    if (await run(() => put(`/api/admin/firms/${firm.id}`, { emailOverride: form.get('email'), phoneOverride: form.get('phone') }))) {
      setEditing(false);
      done();
    }
  };
  return (
    <tr>
      <td>{firm.legalName}<small>{[firm.cobidId, firm.contactName, firm.county].filter(Boolean).join(' · ')}</small></td>
      <td>{firm.certifications.join(', ') || 'None active'}{firm.optedOutAt && <small>Opted out {date(firm.optedOutAt)}</small>}</td>
      <td>
        {editing ? (
          <form onSubmit={save}>
            <Field label="Corrected email" hint={`Directory: ${firm.email ?? 'none'}`}><input name="email" type="email" defaultValue={firm.emailOverride ?? ''} /></Field>
            <Field label="Corrected phone" hint={`Directory: ${firm.phone ?? 'none'}`}><input name="phone" defaultValue={firm.phoneOverride ?? ''} /></Field>
            <Failure>{error}</Failure>
            <div className="row" style={{ marginTop: 8 }}><button className="primary" disabled={busy}>Save</button><button type="button" onClick={() => setEditing(false)}>Cancel</button></div>
          </form>
        ) : <>{firm.emailOverride ?? firm.email ?? 'No email address'}{firm.emailOverride && ' (corrected)'}<small>{firm.phoneOverride ?? firm.phone}{firm.phoneOverride && ' (corrected)'}</small></>}
      </td>
      <td>{!editing && <button onClick={() => setEditing(true)} aria-label={`Correct contact details for ${firm.legalName}`}>Correct</button>}</td>
    </tr>
  );
}

export default function Firms() {
  const [query, setQuery] = useState('');
  const { data, error, reload } = useData<{ total: number; firms: Firm[]; directoryDate: string | null }>(`/api/admin/firms?q=${encodeURIComponent(query)}`);
  const upload = useAction();
  const [result, setResult] = useState<{ firms: number; lostCertification: number; warnings: string[] }>();
  const send = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    const body = new FormData(form);
    setResult(undefined);
    void upload.run(async () => {
      setResult(await post('/api/admin/firms/import', body));
      form.reset();
      await reload();
    });
  };
  return (
    <>
      <h1>Firms</h1>
      <p className="muted">{data && (data.directoryDate ? `From the COBID directory of ${date(`${data.directoryDate}T20:00:00Z`)}.` : 'No directory imported yet.')}</p>
      <form className="card" onSubmit={send}>
        <h2>Import the COBID directory</h2>
        <p className="muted">Use the complete directory as a CSV file. Firms missing from it lose their active certification. Corrections, opt-outs and history are kept.</p>
        <div className="grid">
          <Field label="CSV file"><input type="file" name="file" accept=".csv,text/csv" required /></Field>
          <Field label="Directory date" hint="Printed on reports as the certification check date."><input type="date" name="checkedOn" required /></Field>
        </div>
        <label className="check"><input type="checkbox" name="allowLargeDrop" value="true" />Allow a large drop in certified firms</label>
        <Failure>{upload.error}</Failure>
        {result && <div className="notice" role="status">Imported {result.firms} firms. {result.lostCertification} lost certification.
          {result.warnings.length > 0 && <details><summary>{result.warnings.length} rows need a look</summary><ul>{result.warnings.map((w, n) => <li key={n}>{w}</li>)}</ul></details>}</div>}
        <p style={{ margin: '12px 0 0' }}><button className="primary" disabled={upload.busy}>{upload.busy ? 'Importing…' : 'Import'}</button></p>
      </form>
      <form className="row" style={{ marginBottom: 16 }} onSubmit={e => { e.preventDefault(); setQuery(String(new FormData(e.currentTarget).get('q'))); }}>
        <input name="q" aria-label="Firm name or certification ID" placeholder="Firm name or certification ID" style={{ maxWidth: 360 }} /><button>Search</button>
      </form>
      <Failure>{error}</Failure>
      {!data ? !error && <Loading /> : (
        <div className="card scroll">
          <p className="muted">{data.total} firms{data.total > data.firms.length && `, first ${data.firms.length} shown`}</p>
          <table><thead><tr><th>Firm</th><th>Certifications</th><th>Contact</th><th>Action</th></tr></thead><tbody>{data.firms.map(f => <Row key={f.id} firm={f} done={reload} />)}</tbody></table>
        </div>
      )}
    </>
  );
}
