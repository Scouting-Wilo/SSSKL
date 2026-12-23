import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { BehaviorSubject, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import GiftDrawDetailComponent from './gift-draw-detail.component';
import { GiftDrawService } from './services/gift-draw.service';
import { AuthService } from '../../core/auth/auth.service';
import { GiftDrawDto } from '../../core/models/gift-draw.model';

registerLocaleData(localeNl, 'nl-NL');

function giftDraw(id: string, extra: Partial<GiftDrawDto> = {}): GiftDrawDto {
  return {
    id, name: `Trekking ${id}`, createdOn: '2026-11-20T10:00:00Z', createdById: 'org', createdByName: 'Olga O',
    isDrawn: false, participantCount: 3, isParticipant: false, canManage: false, participants: [], ...extra,
  };
}

type Methods = 'get' | 'getMembers' | 'update' | 'delete' | 'join' | 'leave' | 'addParticipant' | 'removeParticipant'
  | 'setWishlist' | 'draw' | 'reset';

describe('GiftDrawDetailComponent', () => {
  let currentUser: ReturnType<typeof signal<{ readOnly?: boolean } | null>>;
  let service: Record<Methods, ReturnType<typeof vi.fn>>;
  let messages: { add: ReturnType<typeof vi.fn> };
  let confirmation: { confirm: ReturnType<typeof vi.fn> };
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let current: GiftDrawDto;

  function render() {
    TestBed.configureTestingModule({
      imports: [GiftDrawDetailComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: params } },
        { provide: GiftDrawService, useValue: service },
        { provide: AuthService, useValue: { currentUser } },
        { provide: MessageService, useValue: messages },
        { provide: ConfirmationService, useValue: confirmation },
      ],
    });
    const fixture = TestBed.createComponent(GiftDrawDetailComponent);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: ReturnType<typeof render>) => fixture.nativeElement as HTMLElement;
  const button = (fixture: ReturnType<typeof render>, label: string) =>
    Array.from(el(fixture).querySelectorAll('button')).find(b => b.textContent?.trim() === label);

  const people = [
    { id: 'me', fullName: 'Mij M', hasWishlist: true },
    { id: 'b', fullName: 'Bert B' },
    { id: 'c', fullName: 'Cor C' },
  ];

  beforeEach(() => {
    currentUser = signal<{ readOnly?: boolean } | null>({});
    current = giftDraw('d1', { isParticipant: true, myWishlist: 'Sokken', participants: people });
    service = {
      get: vi.fn(() => of(current)),
      getMembers: vi.fn(() => of([...people, { id: 'e', fullName: 'Els E' }])),
      update: vi.fn(() => of(current)),
      delete: vi.fn(() => of(undefined)),
      join: vi.fn(() => of(current)),
      leave: vi.fn(() => of({ ...current, isParticipant: false })),
      addParticipant: vi.fn(() => of(current)),
      removeParticipant: vi.fn(() => of(current)),
      setWishlist: vi.fn(() => of({ ...current, myWishlist: 'Boek' })),
      draw: vi.fn(() => of(current)),
      reset: vi.fn(() => of(current)),
    };
    messages = { add: vi.fn() };
    confirmation = { confirm: vi.fn(options => options.accept()) };
    params = new BehaviorSubject(convertToParamMap({ id: 'd1' }));
  });

  it('shows the participants and the own wish list, and lets a member leave before the draw', () => {
    const fixture = render();
    expect(service.get).toHaveBeenCalledWith('d1');
    expect(el(fixture).textContent).toContain('Deelnemers (3)');
    expect(el(fixture).querySelector<HTMLTextAreaElement>('#wishlist')!.value).toBe('Sokken');
    expect(button(fixture, 'Loten')).toBeUndefined();

    button(fixture, 'Niet meer meedoen')!.click();
    expect(service.leave).toHaveBeenCalledWith('d1');
  });

  it('saves the wish list only after a change', () => {
    const fixture = render();
    const save = button(fixture, 'Opslaan')!;
    expect(save.disabled).toBe(true);
    const textarea = el(fixture).querySelector<HTMLTextAreaElement>('#wishlist')!;
    textarea.value = ' Boek ';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    button(fixture, 'Opslaan')!.click();
    expect(service.setWishlist).toHaveBeenCalledWith('d1', 'Boek');
  });

  it('hides the lot until the member asks to see it', () => {
    current = { ...current, isDrawn: true, recipient: { id: 'b', fullName: 'Bert B', wishlist: 'Een puzzel' } };
    const fixture = render();
    expect(el(fixture).textContent).not.toContain('Een puzzel');
    expect(button(fixture, 'Niet meer meedoen')).toBeUndefined();

    button(fixture, 'Toon mijn lootje')!.click();
    fixture.detectChanges();
    expect(el(fixture).querySelector('.lot')?.textContent).toContain('Bert B');
    expect(el(fixture).textContent).toContain('Een puzzel');
  });

  it('lets the organiser draw once three take part, and undo it', () => {
    current = { ...current, canManage: true };
    const fixture = render();
    button(fixture, 'Loten')!.click();
    expect(confirmation.confirm).toHaveBeenCalled();
    expect(service.draw).toHaveBeenCalledWith('d1');

    service.get.mockReturnValue(of({ ...current, isDrawn: true }));
    fixture.componentInstance.load();
    fixture.detectChanges();
    button(fixture, 'Trekking terugdraaien')!.click();
    expect(service.reset).toHaveBeenCalledWith('d1');
  });

  it('keeps the draw button off below three participants', () => {
    current = { ...current, canManage: true, participantCount: 2, participants: people.slice(0, 2) };
    const fixture = render();
    expect(button(fixture, 'Loten')!.disabled).toBe(true);
    expect(el(fixture).textContent).toContain('minstens 3 deelnemers');
  });

  it('lets the organiser add members who are not in yet and remove them', () => {
    current = { ...current, canManage: true };
    const fixture = render();
    const component = fixture.componentInstance;
    component.loadMembers();
    expect(component.addableMembers().map(m => m.id)).toEqual(['e']);

    component.memberToAdd.setValue('e');
    component.add();
    expect(service.addParticipant).toHaveBeenCalledWith('d1', 'e');

    el(fixture).querySelector<HTMLButtonElement>('button[aria-label="Bert B verwijderen"]')!.click();
    expect(service.removeParticipant).toHaveBeenCalledWith('d1', 'b');
  });

  it('reloads after a conflict and goes back to the list after a delete', () => {
    current = { ...current, canManage: true };
    const fixture = render();
    service.draw.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Er is al geloot.' } })));
    fixture.componentInstance.confirmDraw(current);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Er is al geloot.' }));
    expect(service.get).toHaveBeenCalledTimes(2);

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    button(fixture, 'Trekking verwijderen')!.click();
    expect(service.delete).toHaveBeenCalledWith('d1');
    expect(navigate).toHaveBeenCalledWith(['/lootjes']);
  });

  it('loads another draw when the route changes', () => {
    render();
    params.next(convertToParamMap({ id: 'd2' }));
    TestBed.tick();
    expect(service.get).toHaveBeenLastCalledWith('d2');
  });
});
