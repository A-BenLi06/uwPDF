import messages from './messages.json';

export const languages = [
  { locale: 'zh-cn', label: '简体中文', lang: 'zh-CN' },
  { locale: 'zh-tw', label: '繁體中文', lang: 'zh-TW' },
  { locale: 'ja', label: '日本語', lang: 'ja' },
  { locale: 'en', label: 'English', lang: 'en' },
] as const;
export type Locale = (typeof languages)[number]['locale'];

export function translator(locale: Locale) {
  return (source: string): string => {
    if (locale === 'zh-cn') return source;
    const entry = messages[source as keyof typeof messages];
    if (!entry) throw new Error(`Missing translation: ${source}`);
    return entry[locale];
  };
}

export function localeUrl(locale: Locale, path = '') {
  const base = import.meta.env.BASE_URL.replace(/\/$/, '');
  return `${base}/${locale === 'zh-cn' ? '' : locale + '/'}${path}`;
}
