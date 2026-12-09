import { test } from 'node:test';
import assert from 'node:assert/strict';
import { checkName, checkMachineCode, formatMachineCode } from '../lib/validate.js';
import { REF_CODE, REF_BYTES } from './fixtures.js';

test('formatMachineCode matches the C# MachineCode.Format', async () => {
  assert.equal(await formatMachineCode(REF_BYTES), REF_CODE);
});

test('checkMachineCode accepts the reference code as is', async () => {
  assert.deepEqual(await checkMachineCode(REF_CODE), { ok: true, code: REF_CODE });
});

test('checkMachineCode forgives case, dashes, spaces and O for 0', async () => {
  for (const v of [REF_CODE.toLowerCase(), REF_CODE.replace(/-/g, ''), ' ' + REF_CODE.replace(/-/g, ' ') + ' ', REF_CODE.replace(/0/g, 'O')]) {
    assert.deepEqual(await checkMachineCode(v), { ok: true, code: REF_CODE }, v);
  }
});

test('checkMachineCode catches a single typo by the checksum', async () => {
  const typo = REF_CODE.replace('3GG28', '3GG29');
  assert.deepEqual(await checkMachineCode(typo), { ok: false, error: "Код комп'ютера введено з помилкою (не збігається контрольна сума)" });
});

test('checkMachineCode rejects a wrong prefix', async () => {
  assert.deepEqual(await checkMachineCode('XYZ-12345'), { ok: false, error: "Код комп'ютера має починатися з WA1-" });
});

test('checkMachineCode rejects a short code', async () => {
  assert.deepEqual(await checkMachineCode('WA1-ZZZZZ'), { ok: false, error: "Код комп'ютера неповний або задовгий" });
});

test('checkMachineCode names a bad character', async () => {
  const r = await checkMachineCode('WA1-ABCDU');
  assert.equal(r.ok, false);
  assert.ok(r.error.startsWith("Код комп'ютера містить помилку: Неприпустимий символ «U»"), r.error);
});

test('checkName trims and accepts letters, digits and the LicenseTool punctuation', () => {
  assert.deepEqual(checkName('  Yuri Marchenko '), { ok: true, name: 'Yuri Marchenko' });
  assert.equal(checkName("О'Коннор Іван").ok, true);
  assert.equal(checkName('Іван Петренко-Мельник (ФОП)').ok, true);
});

test('checkName rejects markup, a leading dash, empty and too long names', () => {
  for (const v of ['<b>x</b>', '-x', '', '   ', 'a'.repeat(61)]) assert.equal(checkName(v).ok, false, JSON.stringify(v));
  assert.equal(checkName('a'.repeat(60)).ok, true);
});
