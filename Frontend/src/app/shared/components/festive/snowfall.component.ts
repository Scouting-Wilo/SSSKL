import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, inject, input, viewChild } from '@angular/core';

interface Flake {
  x: number;
  y: number;
  radius: number;
  speed: number;
  drift: number;
  phase: number;
  opacity: number;
}

/** Flakes per 100,000 square pixels, so a phone and a TV look equally snowy. */
const FLAKE_DENSITY = 6;
const MAX_FLAKES = 220;

/** Flakes for a canvas of this size; `density` scales the default. */
export function flakeCount(width: number, height: number, density = 1): number {
  return Math.min(MAX_FLAKES, Math.round(((width * height) / 100_000) * FLAKE_DENSITY * density));
}

/**
 * Gentle snow falling over its parent (position it with a class, e.g. `absolute inset-0`). Decoration only: hidden
 * from screen readers and clicks pass through it. With reduced motion the flakes stand still.
 */
@Component({
  selector: 'app-snowfall',
  template: `<canvas #canvas></canvas>`,
  styles: `
    :host {
      display: block;
      pointer-events: none;
      overflow: hidden;
    }
    canvas {
      display: block;
      width: 100%;
      height: 100%;
    }
  `,
  host: { 'aria-hidden': 'true' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SnowfallComponent {
  /** More (above 1) or fewer (below 1) flakes than the default. */
  readonly density = input(1);
  /** The flakes' colour as "r, g, b": white for dark backgrounds, a soft blue-grey shows on light ones. */
  readonly color = input('255, 255, 255');

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly canvasRef = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private flakes: Flake[] = [];
  private frame = 0;
  private width = 0;
  private height = 0;

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const canvas = this.canvasRef().nativeElement;
      const context = canvas.getContext('2d');
      if (!context) {
        return;
      }
      const reducedMotion = globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

      const resize = () => {
        const rect = this.host.nativeElement.getBoundingClientRect();
        const ratio = globalThis.devicePixelRatio || 1;
        this.width = rect.width;
        this.height = rect.height;
        canvas.width = Math.round(rect.width * ratio);
        canvas.height = Math.round(rect.height * ratio);
        context.setTransform(ratio, 0, 0, ratio, 0, 0);
        this.flakes = Array.from({ length: flakeCount(rect.width, rect.height, this.density()) }, () =>
          this.createFlake(Math.random() * rect.height));
        this.draw(context);
      };

      const observer = typeof ResizeObserver === 'undefined' ? undefined : new ResizeObserver(resize);
      observer?.observe(this.host.nativeElement);
      resize();

      let last = performance.now();
      const tick = (now: number) => {
        // Capped, so a tab that comes back from the background doesn't jump.
        const seconds = Math.min((now - last) / 1000, 0.1);
        last = now;
        this.step(seconds, now / 1000);
        this.draw(context);
        this.frame = requestAnimationFrame(tick);
      };
      if (!reducedMotion) {
        this.frame = requestAnimationFrame(tick);
      }

      destroyRef.onDestroy(() => {
        cancelAnimationFrame(this.frame);
        observer?.disconnect();
      });
    });
  }

  private createFlake(y: number): Flake {
    const radius = 1 + Math.random() * 2.5;
    return {
      x: Math.random() * this.width,
      y,
      radius,
      // Bigger flakes are closer, so they fall faster.
      speed: 15 + radius * 12 + Math.random() * 10,
      drift: 8 + Math.random() * 18,
      phase: Math.random() * Math.PI * 2,
      opacity: 0.45 + Math.random() * 0.45,
    };
  }

  private step(seconds: number, time: number): void {
    for (const flake of this.flakes) {
      flake.y += flake.speed * seconds;
      flake.x += Math.sin(time * 0.6 + flake.phase) * flake.drift * seconds;
      if (flake.y - flake.radius > this.height) {
        Object.assign(flake, this.createFlake(-flake.radius));
      }
      if (flake.x < -flake.radius) {
        flake.x += this.width;
      } else if (flake.x > this.width + flake.radius) {
        flake.x -= this.width;
      }
    }
  }

  private draw(context: CanvasRenderingContext2D): void {
    context.clearRect(0, 0, this.width, this.height);
    const color = this.color();
    for (const flake of this.flakes) {
      context.beginPath();
      context.arc(flake.x, flake.y, flake.radius, 0, Math.PI * 2);
      context.fillStyle = `rgba(${color}, ${flake.opacity})`;
      context.fill();
    }
  }
}
