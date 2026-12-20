import type { ReactNode } from 'react';
import { Shell } from '@/lib/ui';

export default function Layout({ children }: { children: ReactNode }) {
  return <Shell admin links={[['/admin', 'Projects'], ['/admin/replies', 'Replies to review'], ['/admin/orders', 'Orders'], ['/admin/firms', 'Firms'], ['/admin/planrooms', 'Plan rooms']]}>{children}</Shell>;
}
