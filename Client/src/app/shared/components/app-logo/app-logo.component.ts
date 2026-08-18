import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { NgClass } from '@angular/common';

/**
 * The DMS mark.
 *
 * Three bars of increasing height on a baseline, inside a rounded frame: it
 * reads as stock levels and as depot bays at the same time, and stays legible
 * down to 20px where a pictorial logo would turn to mush.
 *
 * `animated` draws the frame, raises the bars, then settles — used by the splash
 * screen. Everywhere else the mark renders statically.
 */
@Component({
  selector: 'app-logo',
  standalone: true,
  imports: [NgClass],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="logo" [ngClass]="{ 'logo--animated': animated }">
      <svg
        class="logo__mark"
        [attr.width]="size"
        [attr.height]="size"
        viewBox="0 0 32 32"
        fill="none"
        aria-hidden="true"
      >
        <rect
          class="logo__frame"
          x="1.25"
          y="1.25"
          width="29.5"
          height="29.5"
          rx="7.5"
        />

        <g class="logo__bars">
          <rect class="logo__bar logo__bar--1" x="8"  y="17" width="4" height="7" rx="1.25" />
          <rect class="logo__bar logo__bar--2" x="14" y="13" width="4" height="11" rx="1.25" />
          <rect class="logo__bar logo__bar--3" x="20" y="8"  width="4" height="16" rx="1.25" />
        </g>
      </svg>

      @if (showWordmark) {
        <span class="logo__wordmark">
          <span class="logo__name">DMS</span>
          @if (showTagline) {
            <span class="logo__tagline">Depot Management</span>
          }
        </span>
      }
    </div>
  `,
  styleUrl: './app-logo.component.scss'
})
export class AppLogoComponent {
  @Input() size = 32;
  @Input() showWordmark = true;
  @Input() showTagline = false;
  @Input() animated = false;
}
