import type { NextConfig } from 'next';

const api = process.env.API_INTERNAL_URL ?? 'http://localhost:5080';

const config: NextConfig = {
  poweredByHeader: false,
  // The API is served from the website's own address, so sign-in cookies stay first-party and the API can stay private.
  rewrites: async () => [{ source: '/api/:path*', destination: `${api}/api/bid/:path*` }],
  headers: async () => [{
    source: '/:path*',
    headers: [
      // Answer links carry their token in the address, so it must not leak to other sites or search engines.
      { key: 'Referrer-Policy', value: 'no-referrer' },
      { key: 'X-Robots-Tag', value: 'noindex, nofollow' },
      { key: 'X-Content-Type-Options', value: 'nosniff' },
      { key: 'X-Frame-Options', value: 'DENY' },
    ],
  }],
};

export default config;
