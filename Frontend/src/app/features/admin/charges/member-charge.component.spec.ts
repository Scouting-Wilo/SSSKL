import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';
import MemberChargeComponent, { isChargeable } from './member-charge.component';
import { TopUpService } from '../../top-ups/services/top-up.service';
import { ApplicationUserService } from '../../users/services/application-user.service';

describe('MemberChargeComponent', () => {
  const members: any[] = [
    { id: 'a', userName: 'anna', fullName: 'Anna', saldo: 30, roles: ['User', 'Leiding'] },
    { id: 'b', userName: 'bram', fullName: 'Bram', saldo: 2, roles: ['User'] },
    { id: 'k', userName: 'kiosk', fullName: 'Kiosk', saldo: 0, roles: ['Kiosk'] },
    { id: 'g', userName: 'gast', fullName: 'Gast', saldo: 0, roles: ['Guest'], membershipPending: true },
    { id: 'x', userName: 'oud', fullName: 'Oud-lid', saldo: 0, roles: [], archivedOn: '2026-01-01' },
  ];
  let topUpService: { previewCharge: ReturnType<typeof vi.fn>; charge: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };

  const preview = {
    minimumSaldo: 0,
    total: 20,
    belowMinimumCount: 1,
    members: [
      { userId: 'b', fullName: 'Bram', saldo: 2, newSaldo: -8, belowMinimum: true },
      { userId: 'a', fullName: 'Anna', saldo: 30, newSaldo: 20, belowMinimum: false },
    ],
  };

  function create() {
    TestBed.configureTestingModule({
      imports: [MemberChargeComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: TopUpService, useValue: topUpService },
        { provide: MessageService, useValue: messageService },
        { provide: ApplicationUserService, useValue: { getAdminUsers: vi.fn(() => of({ items: members, totalCount: members.length })) } },
      ],
    });
    const fixture = TestBed.createComponent(MemberChargeComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    topUpService = {
      previewCharge: vi.fn(() => of(preview)),
      charge: vi.fn(() => of({ count: 2, total: 20, belowMinimumCount: 1 })),
    };
    messageService = { add: vi.fn() };
  });

  it('only lists members who can be charged', () => {
    expect(members.filter(isChargeable).map(m => m.id)).toEqual(['a', 'b']);
    const component = create().componentInstance;
    expect(component.members().map(m => m.id)).toEqual(['a', 'b']);
    expect(component.roleOptions()).toEqual(['Leiding', 'User']);
  });

  it('selects everyone with a role and filters the list by search', () => {
    const component = create().componentInstance;
    component.roleControl.setValue('Leiding');
    component.selectRole();
    expect([...component.selectedIds()]).toEqual(['a']);
    component.roleControl.setValue('User');
    component.selectRole();
    expect(component.selectedIds().size).toBe(2);

    component.searchControl.setValue('bra');
    expect(component.visibleMembers().map(m => m.id)).toEqual(['b']);
  });

  it('needs an amount, a description and members before the preview', () => {
    const component = create().componentInstance;
    expect(component.canPreview()).toBe(false);
    component.form.setValue({ amount: 10, description: 'Contributie 2027' });
    expect(component.canPreview()).toBe(false);
    component.toggle('a');
    expect(component.canPreview()).toBe(true);
    component.form.controls.amount.setValue(1001);
    expect(component.canPreview()).toBe(false);
  });

  it('asks "toch boeken" for members below the minimum and sends it along', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    component.form.setValue({ amount: 10, description: ' Contributie 2027 ' });
    component.toggle('b');
    component.toggle('a');

    component.loadPreview();
    expect(topUpService.previewCharge).toHaveBeenCalledWith({
      userIds: ['a', 'b'], amount: 10, description: 'Contributie 2027', allowBelowMinimum: false,
    });
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Bram');
    expect(el.querySelector('#charge-allow-below')).not.toBeNull();
    expect(component.canConfirm()).toBe(false);

    component.allowBelowControl.setValue(true);
    expect(component.canConfirm()).toBe(true);
    component.confirm();

    expect(topUpService.charge).toHaveBeenCalledWith({
      userIds: ['a', 'b'], amount: 10, description: 'Contributie 2027', allowBelowMinimum: true,
    });
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
    expect(component.selectedIds().size).toBe(0);
    expect(component.preview()).toBeNull();
  });

  it('throws the preview away when the selection or the form changes', () => {
    const component = create().componentInstance;
    component.form.setValue({ amount: 10, description: 'Kamp' });
    component.toggle('a');
    component.loadPreview();
    expect(component.preview()).not.toBeNull();

    component.toggle('b');
    expect(component.preview()).toBeNull();

    component.loadPreview();
    component.form.controls.amount.setValue(12);
    expect(component.preview()).toBeNull();
  });
  it('shows the API\'s message when charging is refused and a failed preview', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    component.form.setValue({ amount: 10, description: 'Kamp' });
    component.toggle('a');
    topUpService.previewCharge.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 500 })));
    component.loadPreview();
    expect(component.preview()).toBeNull();
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));

    topUpService.previewCharge.mockReturnValue(of({ ...preview, belowMinimumCount: 0, members: [preview.members[1]] }));
    component.loadPreview();
    topUpService.charge.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Lid gearchiveerd' } })));
    component.confirm();
    expect(messageService.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: 'Lid gearchiveerd' }));
    expect(component.charging()).toBe(false);
  });

  it('deselects, clears the selection and warns about too many members', () => {
    const fixture = create();
    const component = fixture.componentInstance;
    component.toggle('a');
    component.toggle('a');
    expect(component.selectedIds().size).toBe(0);
    component.roleControl.setValue(null);
    component.selectRole();
    expect(component.selectedIds().size).toBe(0);

    component.toggle('a');
    component.clearSelection();
    expect(component.selectedIds().size).toBe(0);

    for (let i = 0; i <= component.maxMembers; i++) component.toggle('m' + i);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')).not.toBeNull();
  });

  it('says when nobody matches the search', () => {
    const fixture = create();
    fixture.componentInstance.searchControl.setValue('zzz');
    fixture.detectChanges();
    expect(fixture.componentInstance.visibleMembers()).toEqual([]);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('li')).toHaveLength(1);
  });
});
