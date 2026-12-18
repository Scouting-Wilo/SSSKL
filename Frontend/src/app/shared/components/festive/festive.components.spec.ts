import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { FestiveLightsComponent } from './festive-lights.component';
import { SnowfallComponent, flakeCount } from './snowfall.component';

describe('FestiveLightsComponent', () => {
  it('renders a string of bulbs hidden from screen readers', () => {
    const fixture = TestBed.createComponent(FestiveLightsComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.querySelectorAll('.bulb').length).toBeGreaterThan(50);
    expect(host.querySelector('svg pattern path')).not.toBeNull();
  });
});

describe('SnowfallComponent', () => {
  it('scales the number of flakes with the area, up to a maximum', () => {
    expect(flakeCount(390, 844)).toBe(20);
    expect(flakeCount(1920, 1080)).toBe(124);
    expect(flakeCount(1920, 1080, 1.5)).toBe(187);
    expect(flakeCount(3840, 2160, 2)).toBe(220);
    expect(flakeCount(0, 0)).toBe(0);
  });

  it('renders a canvas hidden from screen readers', async () => {
    const fixture = TestBed.createComponent(SnowfallComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.querySelector('canvas')).not.toBeNull();
    fixture.destroy();
  });

  describe('with a canvas', () => {
    let context: Record<string, ReturnType<typeof vi.fn>>;
    let frames: FrameRequestCallback[];

    beforeEach(() => {
      frames = [];
      context = { setTransform: vi.fn(), clearRect: vi.fn(), beginPath: vi.fn(), arc: vi.fn(), fill: vi.fn() };
      vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(context as unknown as CanvasRenderingContext2D);
      vi.stubGlobal('requestAnimationFrame', (callback: FrameRequestCallback) => frames.push(callback));
      vi.stubGlobal('cancelAnimationFrame', vi.fn());
    });

    afterEach(() => {
      vi.restoreAllMocks();
      vi.unstubAllGlobals();
    });

    /** Runs the frames requested so far (Angular may ask for some too). */
    function runFrames(time: number): void {
      const pending = frames.splice(0);
      pending.forEach((frame) => frame(time));
    }

    async function render(reducedMotion: boolean) {
      vi.stubGlobal('matchMedia', (query: string) => ({ matches: reducedMotion && query.includes('reduce') }));
      const fixture = TestBed.createComponent(SnowfallComponent);
      fixture.componentRef.setInput('color', '1, 2, 3');
      fixture.componentRef.setInput('density', 2);
      vi.spyOn(fixture.nativeElement as HTMLElement, 'getBoundingClientRect').mockReturnValue(
        { width: 800, height: 600 } as DOMRect);
      fixture.detectChanges();
      await fixture.whenStable();
      return fixture;
    }

    it('draws flakes in the colour it was given and keeps them falling', async () => {
      const fixture = await render(false);
      const drawn = context['arc'].mock.calls.length;
      expect(drawn).toBe(flakeCount(800, 600, 2));

      // A few frames, one after a long pause (capped), so flakes leave the bottom and come back at the top.
      for (let i = 1; i <= 40; i++) {
        runFrames(i === 2 ? 60_000 : i * 1000);
      }
      expect(context['arc'].mock.calls.length).toBe(drawn * 41);
      expect(context['clearRect']).toHaveBeenCalledWith(0, 0, 800, 600);
      expect(String((context as Record<string, unknown>)['fillStyle'])).toMatch(/^rgba\(1, 2, 3, 0\.\d+\)$/);
      for (const [x, y] of context['arc'].mock.calls.slice(-drawn)) {
        expect(x).toBeGreaterThanOrEqual(-4);
        expect(x).toBeLessThanOrEqual(804);
        expect(y).toBeLessThanOrEqual(604);
      }

      fixture.destroy();
      expect(cancelAnimationFrame).toHaveBeenCalled();
    });

    it('draws still flakes once with reduced motion', async () => {
      const fixture = await render(true);
      runFrames(1000);
      runFrames(2000);
      expect(context['arc'].mock.calls.length).toBe(flakeCount(800, 600, 2));
      fixture.destroy();
    });
  });
});
