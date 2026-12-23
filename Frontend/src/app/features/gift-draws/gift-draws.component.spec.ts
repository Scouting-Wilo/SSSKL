import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';
import GiftDrawsComponent from './gift-draws.component';
import { GiftDrawService } from './services/gift-draw.service';
import { AuthService } from '../../core/auth/auth.service';
import { GiftDrawDto } from '../../core/models/gift-draw.model';
import { fromDateOnly, toDateOnly } from './gift-draw-form.component';

registerLocaleData(localeNl, 'nl-NL');

function giftDraw(id: string, extra: Partial<GiftDrawDto> = {}): GiftDrawDto {
  return {
    id, name: `Trekking ${id}`, createdOn: '2026-11-20T10:00:00Z', createdById: 'org', createdByName: 'Olga O',
    isDrawn: false, participantCount: 3, isParticipant: false, canManage: false, participants: [], ...extra,
  };
}

describe('GiftDrawsComponent', () => {
  let currentUser: ReturnType<typeof signal<{ readOnly?: boolean } | null>>;
  let service: Record<'getAll' | 'create', ReturnType<typeof vi.fn>>;
  let messages: { add: ReturnType<typeof vi.fn> };

  function render() {
    TestBed.configureTestingModule({
      imports: [GiftDrawsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: GiftDrawService, useValue: service },
        { provide: AuthService, useValue: { currentUser } },
        { provide: MessageService, useValue: messages },
      ],
    });
    const fixture = TestBed.createComponent(GiftDrawsComponent);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: ReturnType<typeof render>) => fixture.nativeElement as HTMLElement;

  beforeEach(() => {
    currentUser = signal<{ readOnly?: boolean } | null>({});
    service = {
      getAll: vi.fn(() => of([
        giftDraw('1', { isDrawn: true, isParticipant: true, recipient: { id: 'b', fullName: 'Bert B' }, budget: 15, exchangeOn: '2026-12-05' }),
        giftDraw('2', { isParticipant: true }),
        giftDraw('3'),
      ])),
      create: vi.fn(() => of(giftDraw('9', { name: 'Kerst' }))),
    };
    messages = { add: vi.fn() };
  });

  it('converts dates without shifting the day', () => {
    expect(toDateOnly(fromDateOnly('2026-12-05'))).toBe('2026-12-05');
    expect(fromDateOnly(null)).toBeNull();
    expect(toDateOnly(null)).toBeNull();
  });

  it('lists the draws with their status, but never the drawn name', () => {
    const fixture = render();
    const rows = Array.from(el(fixture).querySelectorAll('a.draw')).map(a => a.textContent ?? '');
    expect(rows).toHaveLength(3);
    expect(rows[0]).toContain('bekijk je lootje');
    expect(rows[0]).toContain('15,00');
    expect(rows[0]).not.toContain('Bert');
    expect(rows[1]).toContain('Je doet mee');
    expect(rows[2]).toContain('Doe mee');
    expect(el(fixture).querySelector('a.draw')?.getAttribute('href')).toBe('/lootjes/1');
  });

  it('creates a draw and opens it', () => {
    const fixture = render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const input = el(fixture).querySelector<HTMLInputElement>('#new-draw-name')!;
    input.value = '  Kerst  ';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    el(fixture).querySelector<HTMLFormElement>('form')!.dispatchEvent(new Event('submit'));

    expect(service.create).toHaveBeenCalledWith({ name: 'Kerst', description: null, budget: null, exchangeOn: null, join: true });
    expect(navigate).toHaveBeenCalledWith(['/lootjes', '9']);
  });

  it('shows the API explanation when creating fails', () => {
    service.create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400, error: { detail: 'Geef de trekking een naam.' } })));
    const fixture = render();
    fixture.componentInstance.create({ name: 'x' });
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: 'Geef de trekking een naam.' }));
  });

  it('offers a retry when loading fails, and no form to review accounts', () => {
    service.getAll.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    currentUser.set({ readOnly: true });
    const fixture = render();
    expect(el(fixture).querySelector('[role="alert"]')?.textContent).toContain('Opnieuw proberen');
    expect(el(fixture).querySelector('app-gift-draw-form')).toBeNull();
  });
});
