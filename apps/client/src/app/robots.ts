import type { MetadataRoute } from 'next';

import { absoluteUrl, siteUrl } from '@/lib/seo';

export default function robots(): MetadataRoute.Robots {
  return {
    host: siteUrl,
    rules: {
      disallow: ['/markets', '/shopping', '/evolution', '/auth', '/api'],
      userAgent: '*',
    },
    sitemap: absoluteUrl('/sitemap.xml'),
  };
}
