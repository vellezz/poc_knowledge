import { type ApplicationConfig, inject, Injector, provideAppInitializer, runInInjectionContext, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withHashLocation, withNavigationErrorHandler } from '@angular/router';
import { routes } from './app.routes';
import { provideApi, startApi } from './core/api';
import { Config } from './core/config';
import { LostScreen } from './core/lost-screen';
import { TokenBridge } from './core/token-bridge';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // The address of the panel is inside the frame, so the server never sees it: a hash needs no rewriting rules.
    provideRouter(routes, withHashLocation(), withComponentInputBinding(), withNavigationErrorHandler(error => inject(LostScreen).lost(error))),
    provideApi(),
    provideAppInitializer(async () => {
      const config = inject(Config);
      const bridge = inject(TokenBridge);
      const injector = inject(Injector);
      await config.load();
      runInInjectionContext(injector, startApi);
      bridge.start();
    }),
  ],
};
