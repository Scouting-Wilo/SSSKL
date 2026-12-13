import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { RetentionInfoComponent, retentionDays } from './retention-info.component';
import { GlobalSettingsService } from '../admin/services/global-settings.service';

describe('RetentionInfoComponent', () => {
  async function render(values: Record<string, string | null>, fail = false) {
    const settings = {
      getSetting: vi.fn((key: string) => fail
        ? throwError(() => new Error('offline'))
        : of(values[key] == null ? null : { key, value: values[key] })),
    };
    await TestBed.configureTestingModule({
      imports: [RetentionInfoComponent],
      providers: [{ provide: GlobalSettingsService, useValue: settings }],
    }).compileComponents();
    const fixture = TestBed.createComponent(RetentionInfoComponent);
    fixture.detectChanges();
    return fixture.nativeElement.textContent as string;
  }

  it('shows the defaults when nothing is set', async () => {
    const text = await render({});

    expect(text).toContain('Notificaties worden na 180 dagen verwijderd.');
    expect(text).toContain('na 730 dagen verwijderd');
    expect(text).toContain('na 7 dagen nog niet is bevestigd');
    expect(text).toContain('Je bestellingen en opwaarderingen bewaren we zolang je account bestaat.');
  });

  it('shows the configured periods, and 0 as kept forever', async () => {
    const text = await render({ RetentionNotificationsDays: '30', RetentionAuditDays: '0' });

    expect(text).toContain('Notificaties worden na 30 dagen verwijderd.');
    expect(text).toContain('Het logboek van beheeracties wordt niet automatisch verwijderd.');
  });

  it('falls back to the defaults when the settings cannot be loaded', async () => {
    expect(await render({}, true)).toContain('Notificaties worden na 180 dagen verwijderd.');
  });

  it('reads days like the API does', () => {
    expect(retentionDays(' 14 ', 7)).toBe(14);
    expect(retentionDays('-3', 7)).toBe(7);
    expect(retentionDays('', 7)).toBe(7);
    expect(retentionDays(null, 7)).toBe(7);
  });
});
