import { vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { AppVersionService } from '../../../core/services/app-version.service';
import { BrandingComponent } from './branding.component';
import { FestiveService } from '../../../core/services/festive.service';

describe('BrandingComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BrandingComponent],
      providers: [
        { provide: AuthService, useValue: { isAuthenticated: signal(false) } },
        { provide: AppVersionService, useValue: { version: signal('3.8.3') } },
        { provide: Router, useValue: { navigate: () => Promise.resolve(true) } }
      ]
    }).compileComponents();
  });

  it('should render the version from the app version service', () => {
    const fixture = TestBed.createComponent(BrandingComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('v3.8.3');
  });

  it('should hide the version when showVersion is false', () => {
    const fixture = TestBed.createComponent(BrandingComponent);
    fixture.componentRef.setInput('showVersion', false);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).not.toContain('v3.8.3');
  });

  it('navigates to the POS when signed in', () => {
    const navigate = vi.fn(() => Promise.resolve(true));
    TestBed.overrideProvider(Router, { useValue: { navigate } });
    TestBed.overrideProvider(AuthService, { useValue: { isAuthenticated: signal(true) } });
    const component = TestBed.createComponent(BrandingComponent).componentInstance;

    component.onClick();

    expect(navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('stays put when signed out', () => {
    const navigate = vi.fn(() => Promise.resolve(true));
    TestBed.overrideProvider(Router, { useValue: { navigate } });
    const component = TestBed.createComponent(BrandingComponent).componentInstance;

    component.onClick();

    expect(navigate).not.toHaveBeenCalled();
  });

  it('wears a Santa hat in the Christmas season, hidden from screen readers', () => {
    const fixture = TestBed.createComponent(BrandingComponent);
    const festive = TestBed.inject(FestiveService);
    festive.mode.set('on');
    fixture.detectChanges();
    const hat = fixture.nativeElement.querySelector('.santa-hat') as SVGElement | null;
    expect(hat).not.toBeNull();
    expect(hat?.getAttribute('aria-hidden')).toBe('true');
    expect(fixture.nativeElement.querySelector('h2').textContent.trim()).toBe('SSSKL');

    festive.mode.set('off');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.santa-hat')).toBeNull();
  });
});
