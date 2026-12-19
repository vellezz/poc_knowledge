// Types of the API from the committed document (`npm run api`). The document allows a number to come as a string,
// because the server reads both; it always writes numbers, so the panel sees numbers only.
import { execSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';

const out = 'src/app/api/schema.ts';
execSync(`npx -y openapi-typescript@7.13.0 openapi/admin-bff.json -o ${out}`, { stdio: 'inherit' });
writeFileSync(out, readFileSync(out, 'utf8').replaceAll('number | string', 'number'));
