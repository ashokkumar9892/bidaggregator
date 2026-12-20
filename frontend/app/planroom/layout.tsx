import type { ReactNode } from 'react';
import { Shell } from '@/lib/ui';

export default function Layout({ children }: { children: ReactNode }) {
  return <Shell admin={false} links={[['/planroom', 'Order a report'], ['/planroom/orders', 'Your orders']]}>{children}</Shell>;
}
