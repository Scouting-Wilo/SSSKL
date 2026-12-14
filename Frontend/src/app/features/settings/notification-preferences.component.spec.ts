import { TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from '@openng/optimus-ui/api';
import { of, Subject, throwError } from 'rxjs';
import { NotificationPreferencesComponent } from './notification-preferences.component';
import {
  NotificationPreference,
  NotificationPreferencesService,
} from '../../core/services/notification-preferences.service';

describe('NotificationPreferencesComponent', () => {
  const initial: NotificationPreference[] = [
    { type: 'Orders', pushEnabled: true },
    { type: 'Quotes', pushEnabled: false },
  ];

  async function setup(service: Partial<NotificationPreferencesService>) {
    const messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      imports: [NotificationPreferencesComponent, NoopAnimationsModule],
      providers: [
        { provide: NotificationPreferencesService, useValue: service },
        { provide: MessageService, useValue: messages },
      ],
    });
    const fixture = TestBed.createComponent(NotificationPreferencesComponent);
    fixture.detectChanges();
    // ngModel writes the switches' values asynchronously.
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, messages, el: fixture.nativeElement as HTMLElement };
  }

  const switchInput = (el: HTMLElement, type: string) => el.querySelector<HTMLInputElement>(`#push-${type}`)!;
  /** Clicks the switch itself, as a user would (Optimus UI handles the click on its host). */
  const clickSwitch = (el: HTMLElement, type: string) => switchInput(el, type).closest<HTMLElement>('p-toggleswitch')!.click();

  it('shows a labelled switch per type with the stored choice', async () => {
    const { el } = await setup({ get: () => of(initial) });

    expect(el.textContent).toContain('Bestellingen voor jou');
    expect(el.textContent).toContain('Nieuwe quotes');
    expect(switchInput(el, 'Orders').checked).toBe(true);
    expect(switchInput(el, 'Quotes').checked).toBe(false);
  });

  it('saves only the toggled type', async () => {
    const update = vi.fn(() => of([{ type: 'Orders', pushEnabled: false }, { type: 'Quotes', pushEnabled: false }] as NotificationPreference[]));
    const { fixture, el } = await setup({ get: () => of(initial), update });

    clickSwitch(el, 'Orders');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(update).toHaveBeenCalledWith([{ type: 'Orders', pushEnabled: false }]);
    expect(switchInput(el, 'Orders').checked).toBe(false);
  });

  it('restores the switch and shows an error when saving fails', async () => {
    const result = new Subject<NotificationPreference[]>();
    const { fixture, el, messages } = await setup({ get: () => of(initial), update: () => result });

    clickSwitch(el, 'Orders');
    fixture.detectChanges();
    result.error(new Error('offline'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(switchInput(el, 'Orders').checked).toBe(true);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('says so when loading fails', async () => {
    const { el } = await setup({ get: () => throwError(() => new Error('500')) });

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('konden niet worden geladen');
  });
});
