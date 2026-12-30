import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  viewChild,
} from '@angular/core';
import { BounceState, RETRO_COLOURS, nextColourIndex, randomStart, stepBounce, withSpeed } from './bouncing-logo';

/** How long the logo celebrates a corner hit. */
const CORNER_CELEBRATION_MS = 1200;

/**
 * The kiosk screensaver's retro SSSKL logo, bouncing around the screen and changing colour on every edge it hits,
 * like the old DVD players' screensaver. Drawn over the live display; decoration only (hidden from screen readers,
 * no pointer events), so taps still reach the layer that wakes the kiosk.
 *
 * It runs on requestAnimationFrame and moves the element with a transform, outside change detection.
 */
@Component({
  selector: 'app-bouncing-logo',
  template: `
    <div #logo class="bouncing-logo" data-testid="bouncing-logo">
      <div class="bouncing-logo__mark"></div>
    </div>
  `,
  styles: `
    :host {
      position: fixed;
      inset: 0;
      /* Over the screensaver's black screen (2060), under the tap-to-order layer (2080). */
      z-index: 2070;
      pointer-events: none;
      overflow: hidden;
      contain: strict;
    }
    .bouncing-logo {
      position: absolute;
      top: 0;
      left: 0;
      width: clamp(180px, 30vmin, 440px);
      aspect-ratio: 520 / 152;
      color: #00a279;
      will-change: transform;
      /* On the parent: a filter on the masked element itself would be masked away. */
      filter: drop-shadow(0 4px 10px rgb(0 0 0 / 0.55));
    }
    .bouncing-logo__mark {
      width: 100%;
      height: 100%;
      background-color: currentColor;
      mask: url('/images/retro-logo.svg') center / contain no-repeat;
      -webkit-mask: url('/images/retro-logo.svg') center / contain no-repeat;
    }
    .bouncing-logo.corner .bouncing-logo__mark {
      animation: corner-hit 1200ms ease-out; /* CORNER_CELEBRATION_MS */
    }
    @keyframes corner-hit {
      0%, 100% { transform: scale(1); }
      15% { transform: scale(1.25) rotate(-4deg); }
      30% { transform: scale(1.1) rotate(3deg); }
      45% { transform: scale(1.2) rotate(-2deg); }
    }
  `,
  host: { 'aria-hidden': 'true' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BouncingLogoComponent {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly logo = viewChild.required<ElementRef<HTMLElement>>('logo');

  private state: BounceState | undefined;
  private colour = 0;
  private frame: number | undefined;
  private lastTime: number | undefined;
  private area = { width: 0, height: 0 };
  private cornerTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    afterNextRender(() => {
      this.frame = requestAnimationFrame((t) => this.tick(t));
    });
    inject(DestroyRef).onDestroy(() => {
      if (this.frame !== undefined) {
        cancelAnimationFrame(this.frame);
      }
      clearTimeout(this.cornerTimer);
    });
  }

  private tick(time: number) {
    const el = this.logo().nativeElement;
    const width = this.host.nativeElement.clientWidth;
    const height = this.host.nativeElement.clientHeight;
    const logoWidth = el.offsetWidth;
    const logoHeight = el.offsetHeight;

    if (!this.state) {
      this.state = randomStart(width, height, logoWidth, logoHeight);
    } else if (width !== this.area.width || height !== this.area.height) {
      this.state = withSpeed(this.state, width, height);
    }
    this.area = { width, height };

    // A hidden tab pauses requestAnimationFrame: don't jump across the screen when it comes back.
    const seconds = this.lastTime === undefined ? 0 : Math.min((time - this.lastTime) / 1000, 0.1);
    this.lastTime = time;

    const step = stepBounce(this.state, seconds, width, height, logoWidth, logoHeight);
    this.state = step.state;
    if (step.bounced) {
      this.colour = nextColourIndex(this.colour);
      el.style.color = RETRO_COLOURS[this.colour];
    }
    if (step.corner) {
      this.celebrateCorner(el);
    }
    el.style.transform = `translate3d(${step.state.x}px, ${step.state.y}px, 0)`;

    this.frame = requestAnimationFrame((t) => this.tick(t));
  }

  private celebrateCorner(el: HTMLElement) {
    el.classList.remove('corner');
    // Restart the animation when two corners come quickly after another.
    void el.offsetWidth;
    el.classList.add('corner');
    clearTimeout(this.cornerTimer);
    this.cornerTimer = setTimeout(() => el.classList.remove('corner'), CORNER_CELEBRATION_MS);
  }
}
