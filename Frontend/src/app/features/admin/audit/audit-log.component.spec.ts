import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import AuditLogComponent, { auditChanges, formatAuditValue } from './audit-log.component';
import { AuditService } from '../services/audit.service';
import { ApplicationUserService } from '../../users/services/application-user.service';
import { AuditEntryDto } from '../../../core/models/audit.model';

describe('AuditLogComponent', () => {
  const topUp: AuditEntryDto = {
    id: 'a1', createdOn: '2026-12-08T19:30:00Z', actorId: 'admin', actorName: 'beheerder', action: 'TopUp.Created',
    category: 'TopUp', targetType: 'TopUp', targetId: 't1', targetUserId: 'u1', targetUserName: 'jan', amount: 20,
    after: '{"saldo":20}'
  };
  const priceChange: AuditEntryDto = {
    id: 'a2', createdOn: '2026-12-08T18:00:00Z', actorId: null, actorName: null, action: 'Product.Updated',
    category: 'Product', targetType: 'Product', targetName: 'Cola', before: '{"price":1.5}', after: '{"price":1.75}'
  };
  let auditService: { getEntries: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };

  async function render() {
    await TestBed.configureTestingModule({
      imports: [AuditLogComponent, NoopAnimationsModule],
      providers: [
        { provide: AuditService, useValue: auditService },
        { provide: ApplicationUserService, useValue: { getUsers: () => of({ items: [{ id: 'u1', userName: 'jan', fullName: 'Jan Jansen' }], totalCount: 1 }) } },
        { provide: MessageService, useValue: messageService },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    auditService = { getEntries: vi.fn(() => of({ items: [topUp, priceChange], totalCount: 2 })) };
    messageService = { add: vi.fn() };
  });

  it('lists the entries with actor, action, target, amount and changes', async () => {
    const fixture = await render();
    const text = (fixture.nativeElement as HTMLElement).textContent!;

    expect(auditService.getEntries).toHaveBeenCalledWith(expect.objectContaining({ skip: 0, take: 25, category: null }));
    expect(text).toContain('beheerder');
    expect(text).toContain('Opgewaardeerd');
    expect(text).toContain('jan');
    expect(text).toContain('+€');
    expect(text).toContain('Product gewijzigd');
    expect(text).toContain('Systeem');
    expect(text).toContain('1.5');
    expect(text).toContain('1.75');
  });

  it('reloads from the first page when a filter changes', async () => {
    const fixture = await render();
    auditService.getEntries.mockClear();

    fixture.componentInstance.filters.controls.category.setValue('TopUp');

    expect(auditService.getEntries).toHaveBeenCalledWith(expect.objectContaining({ category: 'TopUp', skip: 0 }));
  });

  it('sends a period as whole local days and waits for the second date', async () => {
    const fixture = await render();
    auditService.getEntries.mockClear();
    const period = fixture.componentInstance.filters.controls.period;

    period.setValue([new Date(2026, 11, 1, 15, 0), null]);
    expect(auditService.getEntries).not.toHaveBeenCalled();

    period.setValue([new Date(2026, 11, 1, 15, 0), new Date(2026, 11, 3, 9, 0)]);
    expect(auditService.getEntries).toHaveBeenCalledWith(expect.objectContaining({
      from: new Date(2026, 11, 1).toISOString(),
      to: new Date(2026, 11, 4).toISOString()
    }));
  });

  it('shows an error when loading fails', async () => {
    auditService.getEntries = vi.fn(() => throwError(() => new Error('down')));
    await render();

    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('turns before and after JSON into changes', () => {
    expect(auditChanges({ before: '{"price":1.5,"name":"Cola"}', after: '{"price":1.75,"name":"Cola Zero"}' })).toEqual([
      { key: 'price', before: '1.5', after: '1.75' },
      { key: 'name', before: 'Cola', after: 'Cola Zero' }
    ]);
    expect(auditChanges({ before: null, after: '{"saldo":20}' })).toEqual([{ key: 'saldo', before: undefined, after: '20' }]);
    expect(auditChanges({ before: 'not json', after: undefined })).toEqual([]);
  });

  it('formats empty values and booleans', () => {
    expect(formatAuditValue(null)).toBe('—');
    expect(formatAuditValue('')).toBe('—');
    expect(formatAuditValue(true)).toBe('ja');
    expect(formatAuditValue(false)).toBe('nee');
  });
});
