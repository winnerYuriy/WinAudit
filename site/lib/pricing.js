// Price of Pro at a moment and in a conversation language.
// Ukrainian: free during the promo, then the configured price. English: always the dollar price, no promo.
export function priceAt(now, config, lang = 'uk') {
  if (lang === 'en') return { promo: false, uah: 0, usd: Number(config.PRICE_USD) };
  if (now.getTime() < Date.parse(config.PROMO_UNTIL)) return { promo: true, uah: 0, usd: 0 };
  return { promo: false, uah: Number(config.PRICE_UAH), usd: Number(config.PRICE_USD) };
}

const KYIV = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Kyiv', year: 'numeric', month: '2-digit', day: '2-digit' });

/** Calendar date in Kyiv as YYYY-MM-DD. */
export function kyivDay(now) {
  return KYIV.format(now);
}
