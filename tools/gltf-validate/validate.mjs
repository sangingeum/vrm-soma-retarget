// Validates every .vrma file in the repository with the Khronos glTF Validator and
// fails on any error or warning. Run from anywhere: paths resolve from this file.
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import validator from 'gltf-validator';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const skip = new Set(['.git', 'node_modules', 'bin', 'obj', 'artifacts', 'Library', 'Logs', 'TestResults']);

async function findVrma(dir, out = []) {
  const entries = await readdir(dir, { withFileTypes: true });
  for (const entry of entries) {
    if (entry.name.startsWith('.') && entry.name !== '.github') continue;
    if (entry.isDirectory()) {
      if (skip.has(entry.name)) continue;
      await findVrma(path.join(dir, entry.name), out);
    } else if (entry.name.endsWith('.vrma')) {
      out.push(path.join(dir, entry.name));
    }
  }
  return out;
}

const severity = ['error', 'warning', 'info', 'hint'];
const files = (await findVrma(root)).sort();
let totalErrors = 0;
let totalWarnings = 0;
let failed = 0;

for (const file of files) {
  const relative = path.relative(root, file).split(path.sep).join('/');
  let report;
  try {
    const bytes = await readFile(file);
    report = await validator.validateBytes(new Uint8Array(bytes), { uri: relative, maxIssues: 1000 });
  } catch (error) {
    failed += 1;
    console.log(`FAIL  ${relative}  (${error.message})`);
    continue;
  }

  const { numErrors, numWarnings, numInfos, numHints, messages } = report.issues;
  totalErrors += numErrors;
  totalWarnings += numWarnings;
  const ok = numErrors === 0 && numWarnings === 0;
  if (!ok) failed += 1;
  console.log(`${ok ? 'ok  ' : 'FAIL'}  ${relative}  (errors ${numErrors}, warnings ${numWarnings}, infos ${numInfos}, hints ${numHints})`);
  for (const message of messages) {
    if (message.severity > 1) continue;
    const pointer = message.pointer ? ` ${message.pointer}` : '';
    console.log(`      [${severity[message.severity]}]${pointer} ${message.code}: ${message.message}`);
  }
}

console.log(`${files.length} files validated, ${totalErrors} errors, ${totalWarnings} warnings`);
if (files.length === 0) {
  console.log('no .vrma files found');
  process.exitCode = 1;
} else if (failed > 0) {
  process.exitCode = 1;
}
