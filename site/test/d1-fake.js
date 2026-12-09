// In-memory stand-in for a Cloudflare D1 binding, backed by node:sqlite with the real schema.
import { DatabaseSync } from 'node:sqlite';
import { readFileSync } from 'node:fs';

const SCHEMA = readFileSync(new URL('../schema.sql', import.meta.url), 'utf8');

export function makeD1() {
  const db = new DatabaseSync(':memory:');
  db.exec(SCHEMA);
  const statement = (sql, params = []) => ({
    bind: (...p) => statement(sql, p),
    async run() { const r = db.prepare(sql).run(...params); return { success: true, meta: { last_row_id: Number(r.lastInsertRowid), changes: Number(r.changes) } }; },
    async first(col) { const r = db.prepare(sql).get(...params); const row = r ? { ...r } : null; return row && col ? row[col] : row; },
    async all() { return { results: db.prepare(sql).all(...params).map((r) => ({ ...r })) }; },
  });
  return { prepare: (sql) => statement(sql), raw: db };
}
