import { defineConfig } from 'astro/config';
const site = new URL(process.env.SITE_URL || 'https://uwpdf.benli06.site');
if (!['https:', 'http:'].includes(site.protocol) || site.username || site.password || site.search || site.hash || site.pathname !== '/') {
  throw new Error('SITE_URL must be an HTTP(S) origin. Use BASE_PATH for a deployment subpath.');
}
export default defineConfig({
  site: site.origin,
  trailingSlash: 'always',
  output: 'static',
  base: process.env.BASE_PATH || '/',
  devToolbar: { enabled: false },
});
