import type { APIRoute } from 'astro';
import { escapeXml, localizedUrls, pageUrl, preventIndexing } from '../seo';

export const GET: APIRoute = ({ site }) => {
  const entries = preventIndexing ? '' : ['', 'privacy/'].map(path => {
    const pages = localizedUrls(site!, path);
    const alternates = [...pages.map(page => ({ lang: page.lang, url: page.url })), { lang: 'x-default', url: pageUrl('zh-cn', site!, path) }];
    return pages.map(page => `<url><loc>${escapeXml(page.url)}</loc>${alternates.map(alternate => `<xhtml:link rel="alternate" hreflang="${alternate.lang}" href="${escapeXml(alternate.url)}"/>`).join('')}</url>`).join('\n');
  }).join('\n');
  return new Response(`<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">\n${entries}\n</urlset>\n`, { headers: { 'Content-Type': 'application/xml; charset=utf-8' } });
};
