'use client';
import Link from 'next/link';
import { dateTime, useData } from '@/lib/api';
import { Failure, Loading } from '@/lib/ui';

interface Row { id: number; name: string; owner: string; bidAt: string; responseDeadline: string; outreachStartedAt: string | null; firms: number; bidding: number }

export default function Projects() {
  const { data, error } = useData<Row[]>('/api/admin/projects');
  return (
    <>
      <div className="head"><h1>Projects</h1><Link className="button primary" href="/admin/projects/new">New project</Link></div>
      <Failure>{error}</Failure>
      {!data ? !error && <Loading /> : data.length === 0 ? <p>No projects yet.</p> : (
        <div className="card scroll">
          <table>
            <thead><tr><th>Project</th><th>Answers due</th><th>Bids due</th><th className="num">Firms asked</th><th className="num">Bidding</th></tr></thead>
            <tbody>{data.map(p => (
              <tr key={p.id}>
                <td><Link href={`/admin/projects/${p.id}`}>{p.name}</Link><small>{p.owner}</small></td>
                <td>{dateTime(p.responseDeadline)}</td><td>{dateTime(p.bidAt)}</td>
                <td className="num">{p.outreachStartedAt ? p.firms : 'Not started'}</td><td className="num">{p.bidding}</td>
              </tr>))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
