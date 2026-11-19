
## 2026-11-19 15:47:58 +08:00 — Website positioning and Microsoft Store controls

- Lead the four localized homepages with native UWP, the original Edge PDF reading experience, and the ease of opening PDFs in macOS Preview. Describe touch scrolling and simple ink and highlighting with Surface Pen.
- Remove decorative link symbols and keep the localized search title and description aligned with the homepage.
- Give the Microsoft Store badge and its fallback one layout slot. Select visibility from the browser's custom-element registration state so only one control takes space.
- Verified Astro checks, the eight-page build, and SEO output. The Browser plugin was unavailable, so Playwright checked four locales at widths from 320 to 1448 pixels with the vendor request blocked and then with simulated element registration.
- Include the existing untracked website source as the baseline for this repository's website.

## 2026-11-19 16:04:28 +08:00 — Restore the previous website

Restored the previous homepage copy, SEO text, decorative symbols, and Microsoft Store badge layout. Returned the website to its prior untracked state without deleting local files. The production build and SEO checks passed.
