// Shared helpers for the conformance Node tools: case discovery, metadata parsing, schema validation.
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import Ajv2020 from 'ajv/dist/2020.js';

export const here = dirname(fileURLToPath(import.meta.url));
export const conformanceRoot = resolve(here, '..');

const metaPattern = /<script\s+type="application\/json"\s+id="kweb-case"\s*>([\s\S]*?)<\/script>/;

/** Recursively lists *.html files below dir, sorted by relative path (ordinal) so runs are reproducible. */
export function findCaseFiles(dir) {
  const out = [];
  const walk = (d) => {
    for (const name of readdirSync(d).sort()) {
      const p = join(d, name);
      if (statSync(p).isDirectory()) walk(p);
      else if (name.endsWith('.html')) out.push(p);
    }
  };
  walk(dir);
  return out;
}

/** Extracts and parses the kweb-case metadata block; throws with the file name on any problem. */
export function readCaseMetadata(file) {
  const html = readFileSync(file, 'utf8');
  const m = metaPattern.exec(html);
  if (!m) throw new Error(`${file}: no <script type="application/json" id="kweb-case"> block`);
  try {
    return JSON.parse(m[1]);
  } catch (e) {
    throw new Error(`${file}: kweb-case JSON is invalid: ${e.message}`);
  }
}

export function loadSchemas() {
  const ajv = new Ajv2020({ strict: true, allErrors: true });
  const read = (n) => JSON.parse(readFileSync(join(conformanceRoot, 'schema', n), 'utf8'));
  const caseSchema = read('case.schema.json');
  const resultSchema = read('result.schema.json');
  return { validateCase: ajv.compile(caseSchema), validateResult: ajv.compile(resultSchema) };
}

export function formatErrors(errors) {
  return (errors ?? []).map((e) => `${e.instancePath || '/'} ${e.message}${e.params ? ' ' + JSON.stringify(e.params) : ''}`).join('; ');
}

/**
 * Loads every case below casesDir, validates the metadata and checks cross-file rules
 * (unique ids, the file lives below casesDir). Returns [{ file, rel, meta }]; throws an Error listing all problems.
 */
export function loadCases(casesDir) {
  const { validateCase } = loadSchemas();
  const problems = [];
  const seen = new Map();
  const cases = [];
  for (const file of findCaseFiles(casesDir)) {
    const rel = relative(casesDir, file).split(sep).join('/');
    let meta;
    try {
      meta = readCaseMetadata(file);
    } catch (e) {
      problems.push(e.message);
      continue;
    }
    if (!validateCase(meta)) {
      problems.push(`${rel}: ${formatErrors(validateCase.errors)}`);
      continue;
    }
    if (seen.has(meta.id)) problems.push(`${rel}: duplicate id ${meta.id} (also in ${seen.get(meta.id)})`);
    seen.set(meta.id, rel);
    cases.push({ file, rel, meta });
  }
  if (problems.length > 0) throw new Error(problems.join('\n'));
  return cases;
}

export function parseArgs(argv) {
  const args = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (!a.startsWith('--')) throw new Error(`unexpected argument ${a}`);
    const key = a.slice(2);
    const next = argv[i + 1];
    if (next === undefined || next.startsWith('--')) args[key] = true;
    else { args[key] = next; i++; }
  }
  return args;
}
