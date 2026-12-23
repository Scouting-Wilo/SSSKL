import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import InviteLinksComponent from './invite-links.component';
import { InviteLinkDto, inviteUrl } from '../../../core/services/invite-link.service';

registerLocaleData(localeNl, 'nl-NL');

const link = (over: Partial<InviteLinkDto> = {}): InviteLinkDto => ({
  id: 'l1', code: 'c'.repeat(32), note: 'Opkomst', createdOn: '2026-12-23T10:00:00Z', expiresOn: '2026-12-30T10:00:00Z',
  maxUses: 20, useCount: 3, revokedOn: null, createdByName: 'Ricardo', isActive: true, ...over,
});

describe('InviteLinksComponent', () => {
  let http: HttpTestingController;
  let messages: { add: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      imports: [InviteLinksComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideNoopAnimations(), ConfirmationService,
        { provide: MessageService, useValue: messages }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function render() {
    const fixture = TestBed.createComponent(InviteLinksComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('lists working and past links', () => {
    const fixture = render();
    http.expectOne('/api/v1/invitelink').flush([link(), link({ id: 'l2', note: 'Oud', isActive: false, revokedOn: '2026-12-20T10:00:00Z' })]);
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;

    expect(text).toContain('Opkomst');
    expect(text).toContain('3 van 20 gebruikt');
    expect(text).toContain('Verlopen en ingetrokken');
    expect(text).toContain('Ingetrokken');
  });

  it('makes a link and shows it', () => {
    const fixture = render();
    http.expectOne('/api/v1/invitelink').flush([]);
    const component = fixture.componentInstance;
    component.form.setValue({ validDays: 3, maxUses: 10, note: ' Kamp ' });

    component.create();
    const req = http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/invitelink');
    expect(req.request.body).toEqual({ validDays: 3, maxUses: 10, note: 'Kamp' });
    req.flush(link({ id: 'new', note: 'Kamp' }));

    expect(component.active()[0].id).toBe('new');
    expect(component.shown()?.id).toBe('new');
  });

  it('shows a retry when loading fails', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const fixture = render();
    http.expectOne('/api/v1/invitelink').flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('builds the registration link', () => {
    expect(inviteUrl('https://ssskl.example/', 'abc')).toBe('https://ssskl.example/register?invite=abc');
  });
});
