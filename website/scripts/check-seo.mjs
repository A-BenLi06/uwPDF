import assert from 'node:assert/strict';
import { readFile, access } from 'node:fs/promises';
import { resolve } from 'node:path';

const origin = new URL(process.env.SITE_URL || 'https://uwpdf.benli06.site').origin;
const base = (process.env.BASE_PATH || '/').replace(/\/$/, '');
const noindex = process.env.SEO_NOINDEX === 'true';
const routes = ['', 'zh-tw/', 'ja/', 'en/'];
const langs = ['zh-CN', 'zh-TW', 'ja', 'en'];
const allUrls = ['', 'privacy/'].flatMap(suffix => routes.map(route => origin + base + '/' + route + suffix));
const decode = value => value.replaceAll('&amp;', '&').replaceAll('&quot;', '"').replaceAll('&#39;', "'");
const attribute = (tag, name) => decode(tag.match(new RegExp('(?:^|\\s)' + name + '="([^"]*)"'))?.[1] || '');
const titles = new Set();

for (const suffix of ['', 'privacy/']) {
const expected = routes.map(route => origin + base + '/' + route + suffix);
for (const [index, route] of routes.entries()) {
  const html = await readFile(resolve('dist', route, suffix, 'index.html'), 'utf8');
  const tags = html.match(/<(?:meta|link)\b[^>]*>/g) || [];
  const meta = name => attribute(tags.find(tag => attribute(tag, 'name') === name || attribute(tag, 'property') === name) || '', 'content');
  assert.equal(attribute(html.match(/<html\b[^>]*>/)?.[0] || '', 'lang'), langs[index]);
  const canonical = tags.filter(tag => attribute(tag, 'rel') === 'canonical');
  assert.equal(canonical.length, 1);
  assert.equal(attribute(canonical[0], 'href'), expected[index]);
  const alternates = tags.filter(tag => attribute(tag, 'rel') === 'alternate');
  assert.equal(alternates.length, 5);
  for (const [i, lang] of langs.entries()) assert.equal(attribute(alternates.find(tag=>attribute(tag,'hreflang')===lang) || '', 'href'), expected[i]);
  assert.equal(attribute(alternates.find(tag=>attribute(tag,'hreflang')==='x-default') || '', 'href'), expected[0]);
  assert.equal(meta('og:url'), expected[index]);
  assert.equal(meta('robots').includes('noindex'), noindex);
  assert.equal(meta('twitter:card'), 'summary_large_image');
  assert.ok(meta('description').length > 30);
  assert.equal(meta('og:description'), meta('description'));
  assert.equal(meta('twitter:image'), meta('og:image'));
  const image = new URL(meta('og:image'));
  assert.equal(image.origin, origin);
  assert.equal(meta('og:image:width'), '1200');
  assert.equal(meta('og:image:height'), '630');
  await access(resolve('dist', decodeURIComponent(image.pathname.slice(base.length + 1))));
  const title = decode(html.match(/<title>(.*?)<\/title>/s)?.[1] || '');
  assert.ok(title.includes('PDF'));
  titles.add(title);
  const schema = JSON.parse(html.match(/<script type="application\/ld\+json">(.*?)<\/script>/s)?.[1] || 'null');
  assert.equal(schema['@context'], 'https://schema.org');
  const app = schema['@graph'].find(item=>item['@type']===(suffix ? 'WebPage' : 'SoftwareApplication'));
  assert.ok(app);
  if (suffix) {
    assert.equal((html.match(/<article\b/g) || []).length, 1);
    assert.equal((html.match(/<section id=/g) || []).length, 8);
    assert.ok(html.includes('datetime="2026-10-28"'));
  }
  assert.ok(html.includes('href="' + base + '/' + route + 'privacy/"'));
  assert.equal(app.url, expected[index]);
  assert.equal(app.inLanguage, langs[index]);
  assert.ok(!app.aggregateRating && !app.offers);
  if (!suffix) {
    assert.equal(app.downloadUrl, 'https://apps.microsoft.com/detail/9PP3QW43QJ77');
    assert.equal(app.installUrl, app.downloadUrl);
    const webpage = schema['@graph'].find(item=>item['@type']==='WebPage');
    assert.equal(webpage.mainEntity['@id'], app['@id']);
    assert.equal(webpage.isPartOf['@id'], origin + base + '/#website');
  }
  assert.equal((html.match(/<h1\b/g) || []).length, 1);
}
}
assert.equal(titles.size, 8);
const sitemap = await readFile('dist/sitemap.xml', 'utf8');
const robots = await readFile('dist/robots.txt', 'utf8');
const locations = [...sitemap.matchAll(/<loc>(.*?)<\/loc>/g)].map(match=>decode(match[1]));
assert.deepEqual(locations, noindex ? [] : allUrls);
if (noindex) assert.ok(robots.includes('Disallow: /'));
else {
  assert.ok(robots.includes('Sitemap: ' + origin + base + '/sitemap.xml'));
  assert.equal((sitemap.match(/<xhtml:link /g) || []).length, 40);
}
assert.ok(!sitemap.includes('localhost') && !sitemap.includes('127.0.0.1'));
console.log('SEO checks passed: 8 localized pages (home and privacy), canonical/hreflang, metadata, JSON-LD, share image, sitemap and robots' + (noindex ? ' (noindex preview)' : '') + '.');
