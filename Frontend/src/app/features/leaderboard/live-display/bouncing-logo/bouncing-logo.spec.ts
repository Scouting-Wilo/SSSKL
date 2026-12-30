import { TestBed } from '@angular/core/testing';
import { BouncingLogoComponent } from './bouncing-logo.component';
import { BOUNCE_SPEED, RETRO_COLOURS, nextColourIndex, randomStart, stepBounce, withSpeed } from './bouncing-logo';

describe('stepBounce', () => {
  // A 1000 x 500 screen and a 200 x 100 logo: it can move 800 sideways and 400 down.
  const step = (x: number, y: number, vx: number, vy: number, seconds = 1) =>
    stepBounce({ x, y, vx, vy }, seconds, 1000, 500, 200, 100);

  it('moves in a straight line between the edges', () => {
    const result = step(100, 100, 50, -20);

    expect(result.state).toEqual({ x: 150, y: 80, vx: 50, vy: -20 });
    expect(result.bounced).toBe(false);
    expect(result.corner).toBe(false);
  });

  it('bounces off the right edge and keeps the distance it overshot', () => {
    const result = step(780, 100, 50, 10);

    expect(result.state.x).toBe(770);
    expect(result.state.vx).toBe(-50);
    expect(result.state.vy).toBe(10);
    expect(result.bounced).toBe(true);
    expect(result.corner).toBe(false);
  });

  it('bounces off the top and left edges', () => {
    const result = step(10, 5, -30, -15);

    expect(result.state).toEqual({ x: 20, y: 10, vx: 30, vy: 15 });
    expect(result.corner).toBe(true);
  });

  it('calls hitting two edges in the same step a corner', () => {
    const result = step(790, 390, 20, 20);

    expect(result.state).toEqual({ x: 790, y: 390, vx: -20, vy: -20 });
    expect(result.bounced).toBe(true);
    expect(result.corner).toBe(true);
  });

  it('keeps a logo that does not fit at 0 on that axis', () => {
    const result = stepBounce({ x: 0, y: 50, vx: 40, vy: 40 }, 1, 150, 500, 200, 100);

    expect(result.state.x).toBe(0);
    expect(result.state.y).toBe(90);
    expect(result.bounced).toBe(false);
  });

  it('stays inside the area after a long step', () => {
    const result = step(400, 200, 5000, 5000);

    expect(result.state.x).toBeGreaterThanOrEqual(0);
    expect(result.state.x).toBeLessThanOrEqual(800);
    expect(result.state.y).toBeGreaterThanOrEqual(0);
    expect(result.state.y).toBeLessThanOrEqual(400);
  });
});

describe('bouncing logo helpers', () => {
  it('cycles through the colours, never the same twice in a row', () => {
    let colour = 0;
    const seen = new Set<number>([colour]);
    for (let i = 0; i < RETRO_COLOURS.length * 2; i++) {
      const next = nextColourIndex(colour);
      expect(next).not.toBe(colour);
      colour = next;
      seen.add(colour);
    }
    expect(seen.size).toBe(RETRO_COLOURS.length);
  });

  it('starts inside the area heading diagonally at a speed that follows the screen size', () => {
    const start = randomStart(1000, 500, 200, 100, () => 0.75);

    expect(start).toEqual({ x: 600, y: 300, vx: BOUNCE_SPEED * 500, vy: BOUNCE_SPEED * 500 });
    expect(randomStart(1000, 500, 200, 100, () => 0.25)).toEqual({ x: 200, y: 100, vx: -60, vy: -60 });
  });

  it('keeps the direction when the screen changes size', () => {
    expect(withSpeed({ x: 1, y: 2, vx: -60, vy: 60 }, 2000, 1000)).toEqual({ x: 1, y: 2, vx: -120, vy: 120 });
  });
});

describe('BouncingLogoComponent', () => {
  it('draws the logo as decoration that never takes a tap', async () => {
    const fixture = TestBed.createComponent(BouncingLogoComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.querySelector('[data-testid="bouncing-logo"]')).not.toBeNull();
    fixture.destroy();
  });
});
