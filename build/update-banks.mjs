#!/usr/bin/env node
// ADR-0004: gera o catálogo de bancos (src/budgetplus.account.domain/Banks/banks.json) a partir da lista oficial do
// Banco Central: os participantes do STR, com o código COMPE, o ISPB e o nome de cada instituição.
//
//   node build/update-banks.mjs              baixa a lista e regrava o banks.json
//   node build/update-banks.mjs arquivo.csv  usa um CSV já baixado
//
// Entram só as instituições com código COMPE de três dígitos, que é o que a conta guarda. A lista muda pouco (banco
// novo, fusão): rode quando alguém sentir falta de um banco e abra um PR com o arquivo novo. Uma conta com um código
// que saiu da lista continua com ele; só não aparece mais o nome.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const SOURCE = 'https://www.bcb.gov.br/content/estabilidadefinanceira/str1/ParticipantesSTR.csv';
const target = join(dirname(fileURLToPath(import.meta.url)), '../src/budgetplus.account.domain/Banks/banks.json');

const text = process.argv[2]
  ? readFileSync(process.argv[2], 'utf8')
  : await fetch(SOURCE).then((response) => {
      if (!response.ok) throw new Error(`${SOURCE} respondeu ${response.status}`);
      return response.text();
    });

// CSV com aspas nos campos que têm vírgula ("BANCO X, S.A.") e aspas dobradas dentro deles.
function parse(csv) {
  const rows = [];
  let row = [];
  let field = '';
  let quoted = false;
  for (let i = 0; i < csv.length; i++) {
    const c = csv[i];
    if (quoted) {
      if (c === '"' && csv[i + 1] === '"') { field += '"'; i++; }
      else if (c === '"') quoted = false;
      else field += c;
    } else if (c === '"') quoted = true;
    else if (c === ',') { row.push(field); field = ''; }
    else if (c === '\n' || c === '\r') {
      if (c === '\r' && csv[i + 1] === '\n') i++;
      row.push(field); rows.push(row); row = []; field = '';
    } else field += c;
  }
  if (field || row.length) { row.push(field); rows.push(row); }
  return rows.filter((r) => r.some((value) => value.trim()));
}

const [header, ...rows] = parse(text.replace(/^﻿/, ''));
const column = (prefix) => {
  const index = header.findIndex((name) => name.normalize('NFD').replace(/[̀-ͯ]/g, '').startsWith(prefix));
  if (index < 0) throw new Error(`coluna ${prefix} não encontrada no CSV (${header.join(', ')})`);
  return index;
};
const [ispb, shortName, code, name] = ['ISPB', 'Nome_Reduzido', 'Numero_Codigo', 'Nome_Extenso'].map(column);

const banks = rows
  .map((r) => ({ code: r[code].trim(), ispb: r[ispb].trim(), name: r[name].trim(), shortName: r[shortName].trim() }))
  .filter((bank) => /^\d{3}$/.test(bank.code))
  .sort((a, b) => a.code.localeCompare(b.code));

const duplicated = banks.filter((bank, i) => i > 0 && banks[i - 1].code === bank.code).map((bank) => bank.code);
if (duplicated.length) throw new Error(`código COMPE repetido na lista: ${duplicated.join(', ')}`);
if (banks.length < 100) throw new Error(`só ${banks.length} bancos na lista: o formato do CSV mudou?`);

const catalog = { source: SOURCE, downloadedOn: new Date().toISOString().slice(0, 10), banks };
writeFileSync(target, `${JSON.stringify(catalog, null, 2)}\n`);
console.log(`${banks.length} bancos em ${target}`);
