import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import ProductWishesComponent, { rankWishes } from './product-wishes.component';
import { ProductWishService } from './services/product-wish.service';
import { AuthService } from '../../core/auth/auth.service';
import { ProductWishDto } from '../../core/models/product-wish.model';

registerLocaleData(localeNl, 'nl-NL');

function wish(id: string, votes: number, extra: Partial<ProductWishDto> = {}): ProductWishDto {
  return {
    id, name: `Wens ${id}`, createdOn: `2026-12-1${id}T10:00:00Z`, createdById: 'u', createdByName: 'Anna S',
    status: 'open', voteCount: votes, hasVoted: false, canDelete: false, ...extra,
  };
}

describe('ProductWishesComponent', () => {
  let currentUser: ReturnType<typeof signal<{ readOnly?: boolean } | null>>;
  let service: Record<'getAll' | 'create' | 'toggleVote' | 'delete' | 'setStatus', ReturnType<typeof vi.fn>>;
  let messages: { add: ReturnType<typeof vi.fn> };
  let confirmation: { confirm: ReturnType<typeof vi.fn> };

  function render() {
    TestBed.configureTestingModule({
      imports: [ProductWishesComponent, NoopAnimationsModule],
      providers: [
        { provide: ProductWishService, useValue: service },
        { provide: AuthService, useValue: { currentUser } },
        { provide: MessageService, useValue: messages },
        { provide: ConfirmationService, useValue: confirmation },
      ],
    });
    const fixture = TestBed.createComponent(ProductWishesComponent);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: ReturnType<typeof render>) => fixture.nativeElement as HTMLElement;
  const buttonWithText = (fixture: ReturnType<typeof render>, label: string) =>
    Array.from(el(fixture).querySelectorAll('button')).find(b => b.textContent?.trim() === label);

  beforeEach(() => {
    currentUser = signal<{ readOnly?: boolean } | null>({});
    service = {
      getAll: vi.fn(() => of({ items: [wish('2', 5), wish('1', 1, { hasVoted: true, canDelete: true })], canManage: false })),
      create: vi.fn(() => of(wish('3', 1, { name: 'Club-Mate', hasVoted: true }))),
      toggleVote: vi.fn(() => of(wish('1', 7))),
      delete: vi.fn(() => of(undefined)),
      setStatus: vi.fn(() => of(wish('2', 5, { status: 'added' }))),
    };
    messages = { add: vi.fn() };
    confirmation = { confirm: vi.fn(options => options.accept()) };
  });

  it('ranks by votes, then oldest first', () => {
    const ranked = rankWishes([wish('3', 2), wish('1', 2), wish('2', 9)]);
    expect(ranked.map(w => w.id)).toEqual(['2', '1', '3']);
  });

  it('shows the open wishes as a ranking with vote buttons', () => {
    const fixture = render();
    expect(service.getAll).toHaveBeenCalledWith('open');
    const rows = el(fixture).querySelectorAll('li.wish');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Wens 2');
    expect(rows[0].querySelector('.rank')?.textContent?.trim()).toBe('1');
    const votes = el(fixture).querySelectorAll<HTMLButtonElement>('button.vote');
    expect(votes[1].getAttribute('aria-pressed')).toBe('true');
    expect(votes[0].getAttribute('aria-pressed')).toBe('false');
    // Members get no admin actions.
    expect(buttonWithText(fixture, 'Afwijzen')).toBeUndefined();
  });

  it('moves a wish up when its votes change', () => {
    const fixture = render();
    el(fixture).querySelectorAll<HTMLButtonElement>('button.vote')[1].click();
    fixture.detectChanges();
    expect(service.toggleVote).toHaveBeenCalledWith('1');
    expect(el(fixture).querySelectorAll('li.wish')[0].textContent).toContain('Wens 1');
  });

  it('adds a wish and puts it in the ranking', () => {
    const fixture = render();
    const component = fixture.componentInstance;
    component.form.setValue({ name: '  Club-Mate ', note: '' });
    component.create();
    fixture.detectChanges();
    expect(service.create).toHaveBeenCalledWith({ name: 'Club-Mate', note: null });
    expect(el(fixture).textContent).toContain('Club-Mate');
    expect(component.form.value.name).toBe('');
  });

  it('shows the API message when the wish already exists', () => {
    service.create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Deze wens staat er al: stem erop.' } })));
    const fixture = render();
    fixture.componentInstance.form.setValue({ name: 'Cola', note: '' });
    fixture.componentInstance.create();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: 'Deze wens staat er al: stem erop.' }));
  });

  it('lets the creator delete their wish after confirming', () => {
    const fixture = render();
    buttonWithText(fixture, 'Verwijderen')!.click();
    fixture.detectChanges();
    expect(confirmation.confirm).toHaveBeenCalled();
    expect(service.delete).toHaveBeenCalledWith('1');
    expect(el(fixture).querySelectorAll('li.wish')).toHaveLength(1);
  });

  it('gives admins the status actions, and a handled wish leaves the open list', () => {
    service.getAll.mockReturnValue(of({ items: [wish('2', 5)], canManage: true }));
    const fixture = render();
    const markAdded = Array.from(el(fixture).querySelectorAll('li.wish button')).find(b => b.textContent?.trim() === 'Toegevoegd');
    (markAdded as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(service.setStatus).toHaveBeenCalledWith('2', 'added');
    expect(el(fixture).querySelectorAll('li.wish')).toHaveLength(0);
  });

  it('loads the other lists from the filter chips', () => {
    const fixture = render();
    service.getAll.mockReturnValue(of({ items: [], canManage: false }));
    buttonWithText(fixture, 'Afgewezen')!.click();
    fixture.detectChanges();
    expect(service.getAll).toHaveBeenLastCalledWith('declined');
    expect(el(fixture).textContent).toContain('Geen afgewezen wensen.');
  });

  it('hides the form and disables voting for review accounts', () => {
    currentUser.set({ readOnly: true });
    const fixture = render();
    expect(el(fixture).querySelector('form')).toBeNull();
    expect(el(fixture).querySelector<HTMLButtonElement>('button.vote')!.disabled).toBe(true);
  });
});
