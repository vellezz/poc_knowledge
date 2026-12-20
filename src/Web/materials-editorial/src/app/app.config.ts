import { type ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withHashLocation } from '@angular/router';
import { routes } from './app.routes';
import { Config } from './core/config';
import { TokenBridge } from './core/token-bridge';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // The address of the panel is inside the frame, so the server never sees it: a hash needs no rewriting rules.
    provideRouter(routes, withHashLocation(), withComponentInputBinding()),
    provideAppInitializer(async () => {
      const config = inject(Config);
      const bridge = inject(TokenBridge);
      await config.load();
      bridge.start();
    }),
  ],
};
