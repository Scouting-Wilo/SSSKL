import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';
import SaldoTransferComponent, { maxSendable } from './saldo-transfer.component';
import { SaldoTransferService } from './services/saldo-transfer.service';
import { AuthService } from '../../core/auth/auth.service';

describe('SaldoTransferComponent', () => {
  let currentUser: ReturnType<typeof signal<{ saldo: number; readOnly?: boolean } | null>>;
  let service: { getRecipients: ReturnType<typeof vi.fn>; getPersonal: ReturnType<typeof vi.fn>; send: ReturnType<typeof vi.fn> };
  let auth: { currentUser: typeof currentUser; patchCurrentUser: ReturnType<typeof vi.fn>; refreshCurrentUser: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  const recipients = [{ id: 'a', fullName: 'Anna S' }, { id: 'b', fullName: 'Bram' }];

  function render(query: Record<string, string> = {}) {
    TestBed.configureTestingModule({
      imports: [SaldoTransferComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
        { provide: SaldoTransferService, useValue: service },
        { provide: AuthService, useValue: auth },
        { provide: MessageService, useValue: messages },
      ],
    });
    const fixture = TestBed.createComponent(SaldoTransferComponent);
    fixture.detectChanges();
    return fixture;
  }

  const text = (fixture: ReturnType<typeof render>) => ((fixture.nativeElement as HTMLElement).textContent ?? '').replace(/\u00a0/g, ' ');

  beforeEach(() => {
    currentUser = signal<{ saldo: number; readOnly?: boolean } | null>({ saldo: 12.5 });
    service = {
      getRecipients: vi.fn(() => of(recipients)),
      getPersonal: vi.fn(() => of({
        items: [
          { id: '1', createdOn: '2026-12-13T10:00:00Z', amount: 3, message: 'Pizza', senderId: 'a', senderName: 'Anna S', recipientId: 'me', recipientName: 'Ik', incoming: true },
          { id: '2', createdOn: '2026-12-12T10:00:00Z', amount: 2, senderId: 'me', senderName: 'Ik', recipientId: 'b', recipientName: 'Bram', incoming: false },
        ],
        totalCount: 2,
      })),
      send: vi.fn(() => of({ id: 'x' })),
    };
    auth = { currentUser, patchCurrentUser: vi.fn(), refreshCurrentUser: vi.fn() };
    messages = { add: vi.fn() };
  });

  it('caps what you can send at your saldo and the maximum', () => {
    expect(maxSendable(12.5)).toBe(12.5);
    expect(maxSendable(-4)).toBe(0);
    expect(maxSendable(5000)).toBe(1000);
    expect(maxSendable(undefined)).toBe(0);
  });

  it('shows the saldo, the form and the history', () => {
    const fixture = render();
    fixture.componentInstance.loadHistory();
    fixture.detectChanges();

    expect(text(fixture)).toContain('Saldo overmaken');
    expect(text(fixture)).toContain('€ 12,50');
    expect(text(fixture)).toContain('Van Anna S');
    expect(text(fixture)).toContain('Pizza');
    expect(text(fixture)).toContain('Naar Bram');
    expect(fixture.componentInstance.recipients().map(r => r.id)).toEqual(['a', 'b']);
  });

  it('picks the recipient from ?to=', () => {
    const component = render({ to: 'b' }).componentInstance;
    expect(component.form.controls.recipientId.value).toBe('b');
  });

  it('refuses amounts above the saldo', () => {
    const component = render().componentInstance;
    component.form.setValue({ recipientId: 'a', amount: 12.51, message: '' });
    expect(component.canReview()).toBe(false);
    component.form.setValue({ recipientId: 'a', amount: 12.5, message: '' });
    expect(component.canReview()).toBe(true);
  });

  it('checks first, then sends with one key and updates the saldo', () => {
    const fixture = render();
    const component = fixture.componentInstance;
    component.form.setValue({ recipientId: 'a', amount: 5, message: '  Bedankt ' });
    component.review();
    fixture.detectChanges();
    expect(text(fixture)).toContain('€ 5,00 sturen naar Anna S?');
    expect(text(fixture)).toContain('€ 7,50');
    expect(service.send).not.toHaveBeenCalled();

    component.send();

    expect(service.send).toHaveBeenCalledWith({ recipientId: 'a', amount: 5, message: 'Bedankt' }, expect.any(String));
    expect(auth.patchCurrentUser).toHaveBeenCalledWith({ saldo: 7.5 });
    expect(component.confirming()).toBeNull();
    expect(component.form.controls.recipientId.value).toBeNull();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
  });

  it('keeps the key when sending got no answer, so a retry is never booked twice', () => {
    service.send.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })));
    const component = render().componentInstance;
    component.form.setValue({ recipientId: 'a', amount: 5, message: '' });
    component.review();

    component.send();
    const firstKey = service.send.mock.calls[0][1];
    expect(component.confirming()).not.toBeNull();
    component.send();

    expect(service.send.mock.calls[1][1]).toBe(firstKey);
  });

  it('goes back to the form with the API message on a 409', () => {
    service.send.mockReturnValueOnce(throwError(() => new HttpErrorResponse({
      status: 409, error: { detail: 'Je saldo is niet hoog genoeg voor dit bedrag.' },
    })));
    const component = render().componentInstance;
    component.form.setValue({ recipientId: 'a', amount: 5, message: '' });
    component.review();

    component.send();

    expect(component.confirming()).toBeNull();
    expect(auth.refreshCurrentUser).toHaveBeenCalled();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Je saldo is niet hoog genoeg voor dit bedrag.' }));
  });

  it('explains when there is nothing to send or the account only looks', () => {
    currentUser.set({ saldo: -2 });
    const fixture = render();
    expect(text(fixture)).toContain('Je hebt nu geen saldo om over te maken.');
    expect((fixture.nativeElement as HTMLElement).querySelector('form')).toBeNull();

    currentUser.set({ saldo: 10, readOnly: true });
    fixture.detectChanges();
    expect(text(fixture)).toContain('Met dit account kun je geen saldo overmaken.');
  });
});
