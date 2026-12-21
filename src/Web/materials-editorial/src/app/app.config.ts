import { type ApplicationConfig, inject, Injector, provideAppInitializer, runInInjectionContext, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withHashLocation, withNavigationErrorHandler } from '@angular/router';
import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';
import { providePrimeNG } from 'primeng/config';
import { routes } from './app.routes';
import { provideApi, startApi } from './core/api';
import { Config } from './core/config';
import { LostScreen } from './core/lost-screen';
import { TokenBridge } from './core/token-bridge';

/** Aura with the ink of the panel as the main colour, where Aura has green. */
const PanelTheme = definePreset(Aura, {
  semantic: {
    colorScheme: {
      light: {
        primary: { color: '{zinc.950}', contrastColor: '#ffffff', hoverColor: '{zinc.800}', activeColor: '{zinc.700}' },
      },
    },
  },
  // Aura's grey on its secondary buttons is too pale to read as something to press.
  components: {
    button: {
      colorScheme: {
        light: {
          outlined: { secondary: { borderColor: '{surface.300}', color: '{surface.900}' } },
          text: { secondary: { color: '{surface.900}' } },
        },
      },
    },
  },
});

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // The address of the panel is inside the frame, so the server never sees it: a hash needs no rewriting rules.
    provideRouter(routes, withHashLocation(), withComponentInputBinding(), withNavigationErrorHandler(error => inject(LostScreen).lost(error))),
    provideApi(),
    // The same components as the main application; the panel is always light, whatever the system says.
    providePrimeNG({ theme: { preset: PanelTheme, options: { darkModeSelector: 'none' } } }),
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
