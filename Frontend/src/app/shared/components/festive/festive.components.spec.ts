import { TestBed } from '@angular/core/testing';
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
});
