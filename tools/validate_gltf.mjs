// Runs the official Khronos glTF validator over GLB files.
// Usage: node tools/validate_gltf.mjs file1.glb [file2.glb ...]
// Needs: npm install gltf-validator   (exit code 1 on any error or warning)
import { readFileSync } from "node:fs";
import { createRequire } from "node:module";

const require = createRequire(import.meta.url);
const validator = require("gltf-validator");

let failed = 0;
for (const file of process.argv.slice(2)) {
  const report = await validator.validateBytes(new Uint8Array(readFileSync(file)));
  const { numErrors, numWarnings, messages } = report.issues;
  const ok = numErrors === 0 && numWarnings === 0;
  if (!ok) failed++;
  console.log(`[${ok ? "OK" : "FAIL"}] ${file}: ${numErrors} errors, ${numWarnings} warnings`);
  for (const m of messages.filter((m) => m.severity <= 1)) console.log(`    ${m.code} ${m.pointer ?? ""} ${m.message}`);
}
process.exit(failed ? 1 : 0);
