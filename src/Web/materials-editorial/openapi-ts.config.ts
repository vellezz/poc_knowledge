import { defineConfig } from '@hey-api/openapi-ts';

// The client of the Admin BFF, written from its committed document (`npm run api`).
export default defineConfig({
  input: './openapi/admin-bff.json',
  output: 'src/app/api/generated',
  plugins: ['@hey-api/client-fetch', '@hey-api/typescript', '@hey-api/sdk'],
});
