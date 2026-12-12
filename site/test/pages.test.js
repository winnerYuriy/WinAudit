import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const read = (p) => readFileSync(new URL('../public/' + p, import.meta.url), 'utf8');
const UK = read('index.html');
const EN = existsSync(new URL('../public/en/index.html', import.meta.url)) ? read('en/index.html') : '';
const CYRILLIC = /[Ѐ-ӿ]/;

/** What a visitor reads: no scripts, styles or tags; attributes people see (alt, aria-label, title, content of description/og) included. */
function visibleText(html) {
  const attrs = [...html.matchAll(/\s(?:alt|aria-label|title|placeholder)="([^"]*)"/g)].map((m) => m[1]);
  const metas = [...html.matchAll(/<meta\s+(?:name|property)="(?:description|og:[a-z:]+|twitter:[a-z]+)"\s+content="([^"]*)"/g)].map((m) => m[1]);
  const title = (html.match(/<title>([^<]*)<\/title>/) ?? [])[1] ?? '';
  const body = html.replace(/<script[\s\S]*?<\/script>/g, ' ').replace(/<style[\s\S]*?<\/style>/g, ' ').replace(/<[^>]+>/g, ' ');
  return [title, ...metas, ...attrs, body].join(' ').replace(/&nbsp;/g, ' ').replace(/\s+/g, ' ');
}

test('both pages use site.css and have no inline style block', () => {
  for (const [name, html] of [['uk', UK], ['en', EN]]) {
    assert.ok(html.includes('<link rel="stylesheet" href="/site.css">'), name);
    assert.doesNotMatch(html, /<style[\s>]/, name);
  }
  assert.ok(existsSync(new URL('../public/site.css', import.meta.url)));
});

test('both pages link the uk, en and x-default alternates', () => {
  for (const [name, html] of [['uk', UK], ['en', EN]]) {
    assert.ok(html.includes('<link rel="alternate" hreflang="uk" href="https://winaudit.pages.dev/">'), name);
    assert.ok(html.includes('<link rel="alternate" hreflang="en" href="https://winaudit.pages.dev/en/">'), name);
    assert.ok(html.includes('<link rel="alternate" hreflang="x-default" href="https://winaudit.pages.dev/en/">'), name);
  }
});

test('English page: lang, canonical, card image, no Cyrillic a visitor can see', () => {
  assert.match(EN, /<html lang="en">/);
  assert.ok(EN.includes('<link rel="canonical" href="https://winaudit.pages.dev/en/">'));
  assert.ok(EN.includes('<meta property="og:url" content="https://winaudit.pages.dev/en/">'));
  assert.ok(EN.includes('<meta property="og:image" content="https://winaudit.pages.dev/og-en.png">'));
  assert.ok(EN.includes('<meta property="og:locale" content="en_US">'));
  assert.ok(existsSync(new URL('../public/og-en.png', import.meta.url)));
  const text = visibleText(EN);
  const bad = text.match(new RegExp(`.{0,30}${CYRILLIC.source}.{0,30}`, 'g'));
  assert.equal(bad, null, (bad ?? []).join(' | '));
});

test('English page: Pro is $25, no promo line, JSON-LD Pro price 25 USD without priceValidUntil', () => {
  assert.match(EN, /<div class="price" id="pro-price">\$25<\/div>/);
  assert.doesNotMatch(EN, /pro-promo|promo|free until|Ukraine/i);
  const ld = JSON.parse(EN.match(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/)[1]);
  assert.equal(ld.inLanguage, 'en');
  const pro = ld.offers.find((o) => o.name === 'WinAudit Pro');
  assert.deepEqual(pro, { '@type': 'Offer', name: 'WinAudit Pro', price: '25', priceCurrency: 'USD' });
});

test('every bot link on the English page opens the English conversation', () => {
  const links = [...EN.matchAll(/href="(https:\/\/t\.me\/[^"]*)"/g)].map((m) => m[1]);
  assert.ok(links.length >= 2, links.join());
  for (const l of links) assert.equal(l, 'https://t.me/WinAuditProBot?start=en');
});

test('English page uses the English app labels', () => {
  for (const label of ['⚙ Settings', 'License', 'Copy', 'Load license file…', 'Windows protected your PC', 'More info', 'Run anyway']) {
    assert.ok(EN.includes(label), label);
  }
});

test('Ukrainian page: switch to /en/ and the hidden English banner', () => {
  assert.match(UK, /<a [^>]*href="\/en\/"[^>]*data-lang="en"[^>]*>EN<\/a>/);
  assert.match(UK, /<div id="en-banner"[^>]* hidden>/);
  assert.match(EN, /<a [^>]*href="\/"[^>]*data-lang="uk"[^>]*>UA<\/a>/);
  assert.doesNotMatch(EN, /en-banner/);
});

test('Ukrainian page still offers the promo', () => {
  assert.ok(UK.includes('id="pro-promo"'));
});

test('every bot link on the Ukrainian page opens the Ukrainian conversation, whatever the Telegram language', () => {
  const links = [...UK.matchAll(/href="(https:\/\/t\.me\/[^"]*)"/g)].map((m) => m[1]);
  assert.ok(links.length >= 2, links.join());
  for (const l of links) assert.equal(l, 'https://t.me/WinAuditProBot?start=uk');
});

test('FAQ mentions the optional online version table', () => {
  const uk = visibleText(UK), en = visibleText(EN);
  assert.match(uk, /таблиці свіжих версій програм/);
  assert.match(uk, /За замовчуванням вимкнено/);
  assert.match(en, /table of current program versions/);
  assert.match(en, /Off by default/);
});
