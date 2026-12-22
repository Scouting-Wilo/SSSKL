import { TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import PaymentRequestsComponent, { matchesFilter } from './payment-requests.component';
import { PaymentRequestService } from '../services/payment-request.service';
import { PaymentRequestMember } from '../../../core/models/payment-request.model';

describe('PaymentRequestsComponent', () => {
  const members: PaymentRequestMember[] = [
    { userId: 'a', fullName: 'Anna', saldo: -12.5, phoneNumber: '+31612345678', lastRequestedOn: null },
    { userId: 'b', fullName: 'Bram', saldo: -3, phoneNumber: null, lastRequestedOn: null },
    { userId: 'c', fullName: 'Cas', saldo: 20, phoneNumber: '+31687654321', lastRequestedOn: '2026-12-01T10:00:00Z' },
  ];
  let service: {
    getOverview: ReturnType<typeof vi.fn>;
    send: ReturnType<typeof vi.fn>;
    setPhoneNumber: ReturnType<typeof vi.fn>;
  };
  let messageService: { add: ReturnType<typeof vi.fn> };

  function create(configured = true) {
    service.getOverview.mockReturnValue(of({ configured, members }));
    TestBed.configureTestingModule({
      imports: [PaymentRequestsComponent, NoopAnimationsModule],
      providers: [
        { provide: PaymentRequestService, useValue: service },
        { provide: MessageService, useValue: messageService },
      ],
    });
    const fixture = TestBed.createComponent(PaymentRequestsComponent);
    fixture.detectChanges();
    return fixture;
  }

  /** Accepts the confirmation dialog right away. */
  function autoConfirm(fixture: ReturnType<typeof create>) {
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    vi.spyOn(confirmation, 'confirm').mockImplementation((c) => {
      c.accept?.();
      return confirmation;
    });
  }

  beforeEach(() => {
    service = {
      getOverview: vi.fn(),
      send: vi.fn(() => of({ sentCount: 1, failedCount: 0, results: [{ userId: 'a', fullName: 'Anna', sent: true, amount: 12.5, error: null }] })),
      setPhoneNumber: vi.fn(() => of({ phoneNumber: '+31611111111' })),
    };
    messageService = { add: vi.fn() };
  });

  it('filters on negative saldo, missing numbers or everyone', () => {
    expect(members.filter((m) => matchesFilter(m, 'negative')).map((m) => m.userId)).toEqual(['a', 'b']);
    expect(members.filter((m) => matchesFilter(m, 'noPhone')).map((m) => m.userId)).toEqual(['b']);
    expect(members.filter((m) => matchesFilter(m, 'all'))).toHaveLength(3);
  });

  it('shows members with a negative saldo first and selects only those with a number', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    expect(component.visibleMembers().map((m) => m.userId)).toEqual(['a', 'b']);
    expect(fixture.nativeElement.textContent).toContain('+31 6 12345678');
    expect(fixture.nativeElement.textContent).toContain('Geen nummer');

    component.selectVisible();
    expect([...component.selectedIds()]).toEqual(['a']);
  });

  it('sends what they owe after confirming and keeps the failures selected', () => {
    service.send.mockReturnValue(of({
      sentCount: 0, failedCount: 1,
      results: [{ userId: 'a', fullName: 'Anna', sent: false, amount: 12.5, error: 'Dit nummer is niet bereikbaar via WhatsApp.' }],
    }));
    const fixture = create();
    autoConfirm(fixture);
    const component = fixture.componentInstance;
    component.toggle('a');

    component.confirmSend();
    fixture.detectChanges();

    expect(service.send).toHaveBeenCalledWith({ userIds: ['a'], amount: null });
    expect(component.notSent().map((r) => r.userId)).toEqual(['a']);
    expect(fixture.nativeElement.textContent).toContain('niet bereikbaar');
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'warn' }));
  });

  it('sends a fixed amount when chosen', () => {
    const fixture = create();
    autoConfirm(fixture);
    const component = fixture.componentInstance;
    component.toggle('a');
    component.amountModeControl.setValue('fixed');
    expect(component.canSend()).toBe(false);
    component.amountControl.setValue(15);

    component.confirmSend();

    expect(service.send).toHaveBeenCalledWith({ userIds: ['a'], amount: 15 });
  });

  it('cannot send while WhatsApp is not set up', () => {
    const fixture = create(false);
    const component = fixture.componentInstance;
    component.toggle('a');
    expect(component.canSend()).toBe(false);
    expect(fixture.nativeElement.textContent).toContain('nog niet gekoppeld');
  });

  it('saves a phone number normalized and updates the row', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    component.openPhoneDialog(members[1]);
    component.phoneControl.setValue('06 1111 1111');

    component.savePhone();

    expect(service.setPhoneNumber).toHaveBeenCalledWith('b', '+31611111111');
    expect(component.members().find((m) => m.userId === 'b')?.phoneNumber).toBe('+31611111111');
    expect(component.phoneMember()).toBeNull();
  });

  it('refuses an invalid phone number before calling the API, and explains a 400', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    component.openPhoneDialog(members[1]);
    component.phoneControl.setValue('123');
    component.savePhone();
    expect(service.setPhoneNumber).not.toHaveBeenCalled();

    service.setPhoneNumber.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400 })));
    component.phoneControl.setValue('06 12345678');
    component.savePhone();
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: expect.stringContaining('geldig telefoonnummer') }));
  });
});
