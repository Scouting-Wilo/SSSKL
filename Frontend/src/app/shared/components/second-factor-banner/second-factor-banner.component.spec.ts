import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { SecondFactorBannerComponent } from './second-factor-banner.component';
import { AuthService } from '../../../core/auth/auth.service';
import { ApplicationUserDetailedDto } from '../../../core/auth/auth.service';

describe('SecondFactorBannerComponent', () => {
  const user = signal<Partial<ApplicationUserDetailedDto> | null>(null);

  async function render() {
    await TestBed.configureTestingModule({
      imports: [SecondFactorBannerComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { currentUser: user } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SecondFactorBannerComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('shows the setup links to an admin without a second factor', async () => {
    user.set({ roles: ['Admin'], secondFactorRequired: true });
    const fixture = await render();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('Beveilig je beheerdersaccount');
    const links = Array.from(el.querySelectorAll('a')).map(a => a.getAttribute('href'));
    expect(links).toEqual(['/settings?tab=security', '/settings?tab=twofactor']);
  });

  it('stays hidden otherwise', async () => {
    user.set({ roles: ['Admin'], secondFactorRequired: false });
    const fixture = await render();

    expect((fixture.nativeElement as HTMLElement).textContent?.trim()).toBe('');
  });
});
