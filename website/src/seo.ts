import { languages, localeUrl, type Locale } from './i18n';

export function absoluteUrl(path: string, site: URL) {
  return new URL(path, site).href;
}

export function localizedUrls(site: URL, path = '') {
  return languages.map(language => ({
    ...language,
    url: absoluteUrl(localeUrl(language.locale, path), site),
  }));
}

export function pageUrl(locale: Locale, site: URL, path = '') {
  return absoluteUrl(localeUrl(locale, path), site);
}

export const preventIndexing = import.meta.env.DEV || import.meta.env.SEO_NOINDEX === 'true';

export function escapeXml(value: string) {
  return value.replace(/[&<>"']/g, character => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&apos;',
  })[character]!);
}
