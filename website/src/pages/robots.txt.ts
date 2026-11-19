import type { APIRoute } from 'astro';
import { absoluteUrl, preventIndexing } from '../seo';

export const GET: APIRoute = ({ site }) => {
  const sitemap = absoluteUrl(import.meta.env.BASE_URL.replace(/\/$/, '') + '/sitemap.xml', site!);
  return new Response(
    preventIndexing ? 'User-agent: *\nDisallow: /\n' : `User-agent: *\nAllow: /\n\nSitemap: ${sitemap}\n`,
    { headers: { 'Content-Type': 'text/plain; charset=utf-8' } },
  );
};
