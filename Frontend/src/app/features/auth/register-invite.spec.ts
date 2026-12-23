import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { describe, it, expect, afterEach, vi } from 'vitest';
import { TurnstileService } from '../../core/services/turnstile.service';
import RegisterComponent from './register.component';

const CODE = 'a'.repeat(32);

function setup(invite: string | null) {
  TestBed.configureTestingModule({
    imports: [RegisterComponent],
    providers: [
      provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      { provide: ActivatedRoute, useValue: { snapshot: { queryParams: {}, queryParamMap: convertToParamMap(invite ? { invite } : {}) } } },
    ],
  });
  const turnstile = TestBed.inject(TurnstileService);
  (turnstile as any).configRequested = true;
  turnstile.config.set({ enabled: false, siteKey: '' });
  vi.spyOn(turnstile, 'load').mockReturnValue(new Promise(() => {}));
  const fixture = TestBed.createComponent(RegisterComponent);
  const http = TestBed.inject(HttpTestingController);
  fixture.detectChanges();
  http.match('/api/v1/public/version').forEach(r => r.flush({ version: '1.0.0' }));
  const component = fixture.componentInstance as any;
  component.registerForm.patchValue({ userName: 'kim', email: 'kim@b.nl', name: 'Kim', surname: 'B', password: 'secret1' });
  return { fixture, component, http };
}

describe('RegisterComponent with an invite link', () => {
  let http: HttpTestingController;
  afterEach(() => http.verify());

  it('checks the link, says so and sends the code with the registration', () => {
    const s = setup(CODE);
    http = s.http;
    s.http.expectOne(`/api/v1/invitelink/check/${CODE}`).flush({ valid: true, expiresOn: '2027-01-01T00:00:00Z' });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain(s.component.lang.t().register_invited);

    s.component.onSubmit();
    const req = s.http.expectOne('/api/v1/identity/register');
    expect(req.request.body.inviteCode).toBe(CODE);
    req.flush({});
    expect(s.component.successMessage()).toBe(s.component.lang.t().register_success_invited);
  });

  it('warns about a link that no longer works and registers without it', () => {
    const s = setup(CODE);
    http = s.http;
    s.http.expectOne(`/api/v1/invitelink/check/${CODE}`).flush({ valid: false, expiresOn: null });
    s.fixture.detectChanges();
    expect(s.fixture.nativeElement.textContent).toContain(s.component.lang.t().register_invite_invalid);

    s.component.onSubmit();
    const req = s.http.expectOne('/api/v1/identity/register');
    expect(req.request.body.inviteCode).toBeUndefined();
    req.flush({});
  });

  it('asks nothing without an invite', () => {
    const s = setup(null);
    http = s.http;
    expect(s.component.invite()).toBe('none');
  });
});
