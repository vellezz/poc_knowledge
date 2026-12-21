import { Injectable } from '@angular/core';

/** The settings of a deployment, from `config.json` served next to the panel. */
@Injectable({ providedIn: 'root' })
export class Config {
  /** Address of the Admin BFF. */
  apiUrl = '';
  /** Origins of the main applications that may show the panel and give it a token. */
  hostOrigins: readonly string[] = [];
  /** Address of the test token; only for running the panel without a main application. */
  devTokenUrl: string | null = null;

  async load(): Promise<void> {
    const response = await fetch('config.json', { cache: 'no-store' });
    if (!response.ok) throw new Error(`config.json: ${response.status}`);
    this.use(await response.json());
  }

  use(file: { apiUrl: string; hostOrigins: string; devTokenUrl?: string }): void {
    this.apiUrl = file.apiUrl.replace(/\/$/, '');
    this.hostOrigins = file.hostOrigins.split(/\s+/).filter(Boolean);
    this.devTokenUrl = file.devTokenUrl || null;
  }
}
