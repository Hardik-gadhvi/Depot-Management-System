import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';

import { ThemeService } from './core/services/theme.service';
import { SplashScreenComponent } from './shared/components/splash-screen/splash-screen.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, SplashScreenComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="skip-link" href="#main-content">Skip to main content</a>
    <app-splash-screen />
    <router-outlet />
  `,
  styleUrl: './app.component.scss'
})
export class AppComponent {
  // Injected for its side effect: the service reflects the resolved theme onto
  // <html data-theme> and must be alive for the whole application lifetime.
  private readonly theme = inject(ThemeService);
}
