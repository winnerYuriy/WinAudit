// In-memory stand-in for a Cloudflare D1 binding, backed by node:sqlite with the real migrations applied in order.
import { DatabaseSync } from 'node:sqlite';
import { readFileSync, readdirSync } from 'node:fs';

const DIR = new URL('../migrations/', import.meta.url);
const MIGRATIONS = readdirSync(DIR).filter((f) => f.endsWith('.sql')).sort().map((f) => readFileSync(new URL(f, DIR), 'utf8'));

export function makeD1() {
  const db = new DatabaseSync(':memory:');
  for (const sql of MIGRATIONS) db.exec(sql);
  const statement = (sql, params = []) => ({
    bind: (...p) => statement(sql, p),
    async run() { const r = db.prepare(sql).run(...params); return { success: true, meta: { last_row_id: Number(r.lastInsertRowid), changes: Number(r.changes) } }; },
    async first(col) { const r = db.prepare(sql).get(...params); const row = r ? { ...r } : null; return row && col ? row[col] : row; },
    async all() { return { results: db.prepare(sql).all(...params).map((r) => ({ ...r })) }; },
  });
  return { prepare: (sql) => statement(sql), raw: db };
}
