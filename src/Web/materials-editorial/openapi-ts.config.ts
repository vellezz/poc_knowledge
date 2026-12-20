import { defineConfig } from '@hey-api/openapi-ts';

// The client of the Admin BFF, written from its committed document (`npm run api`): reads as `httpResource`,
// the rest as calls through Angular's `HttpClient`.
export default defineConfig({
  input: './openapi/admin-bff.json',
  output: 'src/app/api/generated',
  plugins: ['@hey-api/client-angular', '@hey-api/typescript', '@hey-api/sdk', '@angular/common'],
});
