// Validates case files (and optionally result directories) against the JSON schemas.
// Usage: node validate.mjs [--cases <dir>] [--results <dir>]...   (exit code 1 on any violation)
import { readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { conformanceRoot, formatErrors, loadCases, loadSchemas } from './lib.mjs';

const argv = process.argv.slice(2);
let casesDir = join(conformanceRoot, 'cases');
const resultDirs = [];
for (let i = 0; i < argv.length; i += 2) {
  if (argv[i] === '--cases') casesDir = resolve(argv[i + 1]);
  else if (argv[i] === '--results') resultDirs.push(resolve(argv[i + 1]));
  else { console.error(`unknown argument ${argv[i]}`); process.exit(2); }
}

let bad = 0;
try {
  const cases = loadCases(casesDir);
  console.log(`cases valid: ${cases.length}`);
} catch (e) {
  console.error(e.message);
  bad++;
}
const { validateResult } = loadSchemas();
for (const dir of resultDirs) {
  const before = bad;
  const files = readdirSync(dir).filter((f) => f.endsWith('.json')).sort();
  for (const f of files) {
    const doc = JSON.parse(readFileSync(join(dir, f), 'utf8'));
    if (!validateResult(doc)) { console.error(`${dir}/${f}: ${formatErrors(validateResult.errors)}`); bad++; }
  }
  console.log(`results in ${dir}: ${files.length} file(s) checked, ${bad - before} invalid`);
}
process.exit(bad > 0 ? 1 : 0);
