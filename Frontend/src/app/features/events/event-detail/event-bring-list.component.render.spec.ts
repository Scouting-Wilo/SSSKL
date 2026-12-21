import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';
import { EventBringListComponent } from './event-bring-list.component';
import { EventService } from '../services/event.service';
import { AuthService } from '../../../core/auth/auth.service';

describe('EventBringListComponent (render)', () => {
  let eventService: Record<string, ReturnType<typeof vi.fn>>;
  let messages: { add: ReturnType<typeof vi.fn> };

  function render(list: object, canAct = true) {
    eventService['getBringList'].mockReturnValue(of(list));
    TestBed.configureTestingModule({
      imports: [EventBringListComponent],
      providers: [
        { provide: EventService, useValue: eventService },
        { provide: MessageService, useValue: messages },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles: ['User'] }) } },
      ],
    });
    const fixture = TestBed.createComponent(EventBringListComponent);
    fixture.componentRef.setInput('eventId', 'e1');
    fixture.componentRef.setInput('canAct', canAct);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => {
    eventService = {
      getBringList: vi.fn(),
      addBringItem: vi.fn(() => of({ id: 'n', name: 'Chips', claimedBy: null })),
      deleteBringItem: vi.fn(() => of(void 0)),
      claimBringItem: vi.fn(() => of({ id: 'a', name: 'Bier', claimedBy: { userId: 'me', userName: 'Ik' } })),
    };
    messages = { add: vi.fn() };
  });

  it('shows nothing for an empty list the user cannot change', () => {
    const { root } = render({ items: [], canManage: false });
    expect(root.querySelector('p-card')).toBeNull();
  });

  it('lists who brings what and lets a member claim an open item', () => {
    const { fixture, root } = render({
      items: [
        { id: 'a', name: 'Bier', claimedBy: null },
        { id: 'b', name: 'Stokken', claimedBy: { userId: 'anna', userName: 'Anna' } },
      ],
      canManage: false,
    });

    expect(root.textContent).toContain('Nog open');
    expect(root.textContent).toContain('Neemt Anna mee');
    expect(root.querySelector('form')).toBeNull();

    [...root.querySelectorAll('button')].find((b) => b.textContent?.includes('Ik neem het mee'))!.click();
    fixture.detectChanges();

    expect(eventService['claimBringItem']).toHaveBeenCalledWith('e1', 'a', true);
    expect(root.textContent).toContain('Jij neemt dit mee');
  });

  it('lets organisers add and remove items', () => {
    const { fixture, root } = render({ items: [], canManage: true });
    const component = fixture.componentInstance;

    component.newItem.setValue(' Chips ');
    component.add();
    fixture.detectChanges();
    expect(eventService['addBringItem']).toHaveBeenCalledWith('e1', 'Chips');
    expect(root.textContent).toContain('Chips');

    component.remove(component.items()[0]);
    expect(eventService['deleteBringItem']).toHaveBeenCalledWith('e1', 'n');
    expect(component.items()).toEqual([]);
  });

  it('says when someone else was first and reloads', () => {
    const { fixture } = render({ items: [{ id: 'a', name: 'Bier', claimedBy: null }], canManage: false });
    eventService['claimBringItem'].mockReturnValue(throwError(() => ({ status: 409 })));

    fixture.componentInstance.claim({ id: 'a', name: 'Bier' }, true);

    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Iemand anders neemt dit al mee.' }));
    expect(eventService['getBringList']).toHaveBeenCalledTimes(2);
  });

  it('lets organisers free items others claimed and lets you give yours back', () => {
    const { fixture, root } = render({
      items: [
        { id: 'a', name: 'Bier', claimedBy: { userId: 'me', userName: 'Ik' } },
        { id: 'b', name: 'Stokken', claimedBy: { userId: 'anna', userName: 'Anna' } },
      ],
      canManage: true,
    });
    const buttons = () => [...root.querySelectorAll('button')];

    buttons().find((b) => b.textContent?.includes('Toch niet'))?.click();
    buttons().find((b) => b.textContent?.includes('Vrijgeven'))?.click();
    buttons().filter((b) => b.getAttribute('aria-label')?.includes('Stokken'))[0]?.click();
    fixture.detectChanges();

    expect(eventService['claimBringItem']).toHaveBeenCalledWith('e1', 'a', false);
    expect(eventService['claimBringItem']).toHaveBeenCalledWith('e1', 'b', false);
    expect(eventService['deleteBringItem']).toHaveBeenCalledWith('e1', 'b');
  });

  it('reports failures to load, add, claim and remove', () => {
    eventService['getBringList'].mockReturnValue(throwError(() => ({ status: 500 })));
    TestBed.configureTestingModule({
      imports: [EventBringListComponent],
      providers: [
        { provide: EventService, useValue: eventService },
        { provide: MessageService, useValue: messages },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles: ['User'] }) } },
      ],
    });
    const fixture = TestBed.createComponent(EventBringListComponent);
    fixture.componentRef.setInput('eventId', 'e1');
    fixture.componentRef.setInput('canAct', true);
    fixture.detectChanges();
    const component = fixture.componentInstance;
    expect(component.items()).toEqual([]);

    eventService['addBringItem'].mockReturnValue(throwError(() => ({ status: 500 })));
    eventService['claimBringItem'].mockReturnValue(throwError(() => ({ status: 500 })));
    eventService['deleteBringItem'].mockReturnValue(throwError(() => ({ status: 500 })));
    component.newItem.setValue('  ');
    component.add();
    component.newItem.setValue('Chips');
    component.add();
    component.claim({ id: 'a', name: 'Bier' }, true);
    component.remove({ id: 'a', name: 'Bier' });

    expect(eventService['addBringItem']).toHaveBeenCalledTimes(1);
    expect(component.adding()).toBe(false);
    expect(messages.add).toHaveBeenCalledTimes(3);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Dat lukte niet. Probeer het opnieuw.' }));
  });
});
