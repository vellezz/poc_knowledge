// The client of the Admin BFF from its committed document (`npm run api`). The document allows a number to come as a
// string, because the server reads both; it always writes numbers, so the panel sees numbers only.
import { execSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';

const types = 'src/app/api/generated/types.gen.ts';
execSync('npx openapi-ts', { stdio: 'inherit' });
writeFileSync(types, readFileSync(types, 'utf8').replaceAll('number | string', 'number'));
