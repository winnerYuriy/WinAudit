import { test } from 'node:test';
import assert from 'node:assert/strict';
import { priceAt, kyivDay } from '../lib/pricing.js';

const config = { PROMO_UNTIL: '2026-12-31T22:00:00Z', PRICE_UAH: '1050', PRICE_USD: '25' };

test('Pro is free until midnight of 31.12.2026 Kyiv time', () => {
  assert.deepEqual(priceAt(new Date('2026-12-31T21:59:59Z'), config), { promo: true, uah: 0, usd: 0 });
});

test('Pro costs 1050 UAH / $25 from 01.01.2027 Kyiv time', () => {
  assert.deepEqual(priceAt(new Date('2026-12-31T22:00:00Z'), config), { promo: false, uah: 1050, usd: 25 });
});

test('kyivDay uses the Kyiv calendar date in winter (UTC+2)', () => {
  assert.equal(kyivDay(new Date('2026-12-31T22:30:00Z')), '2027-01-01');
});

test('kyivDay uses the Kyiv calendar date in summer (UTC+3)', () => {
  assert.equal(kyivDay(new Date('2026-07-01T21:30:00Z')), '2026-07-02');
});

test('English conversations pay $25 even during the Ukrainian promo', () => {
  assert.deepEqual(priceAt(new Date('2026-12-09T10:00:00Z'), config, 'en'), { promo: false, uah: 0, usd: 25 });
  assert.deepEqual(priceAt(new Date('2027-01-02T10:00:00Z'), config, 'en'), { promo: false, uah: 0, usd: 25 });
});
