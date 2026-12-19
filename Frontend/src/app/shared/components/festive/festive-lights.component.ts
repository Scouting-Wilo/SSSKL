import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Enough bulbs (28 px apart) for a 4K-wide header; the ones past the edge are clipped. */
const BULB_COUNT = 140;

/**
 * A string of Christmas lights hanging from the header's bottom edge. Decoration only: hidden from screen readers,
 * never in the way of a click, and without twinkling when the system asks for reduced motion.
 */
@Component({
  selector: 'app-festive-lights',
  template: `
    <svg class="wire" width="100%" height="14" focusable="false">
      <defs>
        <pattern id="festive-wire" width="28" height="14" patternUnits="userSpaceOnUse">
          <path d="M0 2 Q14 12 28 2" fill="none" stroke="currentColor" stroke-width="1.25" />
        </pattern>
      </defs>
      <rect width="100%" height="14" fill="url(#festive-wire)" />
    </svg>
    <div class="bulbs">
      @for (bulb of bulbs; track bulb) {
        <span class="bulb"></span>
      }
    </div>
  `,
  styles: `
    :host {
      position: absolute;
      left: 0;
      right: 0;
      bottom: -14px;
      height: 22px;
      overflow: hidden;
      pointer-events: none;
      z-index: 5;
      color: var(--p-surface-400);
    }
    :host-context(.dark) {
      color: var(--p-surface-600);
    }
    .wire {
      position: absolute;
      top: 0;
      left: 0;
      display: block;
    }
    .bulbs {
      position: absolute;
      top: 6px;
      left: 0;
      display: flex;
    }
    .bulb {
      flex: 0 0 28px;
      position: relative;
      height: 14px;
    }
    /* The cap and the glass, centred under the lowest point of each loop. */
    .bulb::before {
      content: '';
      position: absolute;
      left: 11px;
      top: 0;
      width: 6px;
      height: 4px;
      border-radius: 1px;
      background: var(--p-surface-500);
    }
    .bulb::after {
      content: '';
      position: absolute;
      left: 10px;
      top: 3px;
      width: 8px;
      height: 11px;
      border-radius: 50% 50% 50% 50% / 40% 40% 60% 60%;
      background: var(--bulb);
      box-shadow: 0 0 6px 1px var(--bulb);
      animation: twinkle 2.4s ease-in-out infinite;
      animation-delay: var(--delay, 0s);
    }
    .bulb:nth-child(4n + 1) { --bulb: #ef4444; --delay: 0s; }
    .bulb:nth-child(4n + 2) { --bulb: #facc15; --delay: 0.6s; }
    .bulb:nth-child(4n + 3) { --bulb: #22c55e; --delay: 1.2s; }
    .bulb:nth-child(4n + 4) { --bulb: #3b82f6; --delay: 1.8s; }
    .bulb:nth-child(3n)::after { animation-duration: 3.1s; }
    @keyframes twinkle {
      0%, 100% { opacity: 1; }
      50% { opacity: 0.45; box-shadow: none; }
    }
    @media (prefers-reduced-motion: reduce) {
      .bulb::after { animation: none; }
    }
  `,
  host: { 'aria-hidden': 'true' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FestiveLightsComponent {
  protected readonly bulbs = Array.from({ length: BULB_COUNT }, (_, i) => i);
}
