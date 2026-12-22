import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { SEARCH_DEBOUNCE_MS, SiteSearchComponent } from './site-search.component';
import { SiteSearchService } from './site-search.service';
import { AuthService } from '../../core/auth/auth.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { SearchResultsDto } from '../../core/models/search.model';

describe('SiteSearchComponent', () => {
  let component: SiteSearchComponent;
  let search: { search: ReturnType<typeof vi.fn>; openRequests: ReturnType<typeof signal<number>> };
  let router: { navigate: ReturnType<typeof vi.fn>; navigateByUrl: ReturnType<typeof vi.fn> };
  let drawer: { open: ReturnType<typeof vi.fn> };
  let http: { get: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<any>>;

  const results: SearchResultsDto = {
    query: 'jan',
    members: [{ id: 'u1', userName: 'jan', fullName: 'Jan J', profilePictureUrl: null }],
    events: [{ id: 'e1', title: 'Jantjes feest', startDateTime: '2027-01-01T18:00:00Z', endDateTime: '2027-01-01T20:00:00Z', locationName: null }],
    quotes: [{ id: 'q1', snippet: 'Jan zei', dateSaid: '2026-01-01T00:00:00Z' }],
    products: [{ id: 'p1', name: 'Jandrink', price: 1 }],
  };

  function create() {
    TestBed.configureTestingModule({
      imports: [SiteSearchComponent],
      providers: [
        { provide: AuthService, useValue: { currentUser } },
        { provide: SiteSearchService, useValue: search },
        { provide: Router, useValue: router },
        { provide: UserProfileDrawerService, useValue: drawer },
        { provide: HttpClient, useValue: http },
      ],
    });
    TestBed.overrideComponent(SiteSearchComponent, { set: { template: '' } });
    fixture = TestBed.createComponent(SiteSearchComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }
  let fixture: ReturnType<typeof TestBed.createComponent<SiteSearchComponent>>;

  const type = (value: string) => component.onInput({ target: { value } } as unknown as Event);
  const key = (k: string, extra: Partial<KeyboardEvent> = {}) =>
    ({ key: k, preventDefault: vi.fn(), ctrlKey: false, metaKey: false, altKey: false, ...extra }) as unknown as KeyboardEvent;

  beforeEach(() => {
    vi.useFakeTimers();
    search = { search: vi.fn(() => of(results)), openRequests: signal(0) };
    router = { navigate: vi.fn(), navigateByUrl: vi.fn() };
    drawer = { open: vi.fn() };
    http = { get: vi.fn(() => of({ items: [] })) };
    currentUser = signal<any>({ id: 'me', roles: ['User'] });
  });

  afterEach(() => vi.useRealTimers());

  it('debounces the API search by 250 ms and only searches from 2 characters', () => {
    create();
    type('j');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(search.search).not.toHaveBeenCalled();

    type('ja');
    type('jan');
    expect(component.loading()).toBe(true);
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS - 1);
    expect(search.search).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(search.search).toHaveBeenCalledTimes(1);
    expect(search.search).toHaveBeenCalledWith('jan');
    expect(component.loading()).toBe(false);
    expect(component.view().map((g) => g.kind)).toEqual(['member', 'event', 'quote', 'product']);
  });

  it('matches menu pages without waiting for the API, including admin pages for admins', () => {
    currentUser.set({ id: 'me', roles: ['Admin'] });
    create();
    type('gebruik');
    expect(component.items().map((i) => i.link)).toContain('/admin/users');

    currentUser.set({ id: 'me', roles: ['User'] });
    expect(component.items().map((i) => i.link)).not.toContain('/admin/users');
  });

  it('shows the quotes page only when the quotes probe allows it', () => {
    http.get.mockReturnValue(throwError(() => ({ status: 403 })));
    create();
    component.open();
    type('quot');
    expect(component.items().map((i) => i.link)).not.toContain('/quotes');
  });

  it('moves through the results with the arrow keys and opens the active one with Enter', () => {
    create();
    component.open();
    type('jan');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);

    component.onInputKeydown(key('ArrowDown'));
    expect(component.activeIndex()).toBe(1);
    expect(component.activeOptionId()).toBe('site-search-option-1');
    component.onInputKeydown(key('ArrowUp'));
    component.onInputKeydown(key('ArrowUp'));
    expect(component.activeIndex()).toBe(3); // wraps around

    component.onInputKeydown(key('Enter'));
    expect(router.navigateByUrl).toHaveBeenCalledWith('/pos');
    expect(component.visible()).toBe(false);
  });

  it('opens each kind of result where it lives', () => {
    create();
    type('jan');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    const [member, event, quote, product] = component.items();

    component.select(member);
    expect(drawer.open).toHaveBeenCalledWith('u1');
    component.select(event);
    expect(router.navigate).toHaveBeenCalledWith(['/events', 'e1']);
    component.select(quote);
    expect(router.navigate).toHaveBeenCalledWith(['/quotes', 'q1']);

    currentUser.set({ id: 'me', roles: ['Admin'] });
    component.select(product);
    expect(router.navigateByUrl).toHaveBeenCalledWith('/admin/products');
  });

  it('says when nothing was found and when the search failed', () => {
    search.search.mockReturnValue(of({ query: 'zz', members: [], events: [], quotes: [], products: [] }));
    create();
    type('zzz');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(component.message()).toBe('Niets gevonden voor "zzz".');

    search.search.mockReturnValue(throwError(() => new Error('offline')));
    type('zzzz');
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    expect(component.message()).toBe('Zoeken is mislukt. Probeer het opnieuw.');
  });

  it('opens when another page asks for it (the Meer page)', () => {
    create();
    expect(component.visible()).toBe(false);

    search.openRequests.set(1);
    fixture.detectChanges();

    expect(component.visible()).toBe(true);
  });

  it('opens with Ctrl+K or Cmd+K and clears when closed', () => {
    create();
    const event = key('k', { ctrlKey: true });
    component.onDocumentKeydown(event);
    expect(component.visible()).toBe(true);
    expect(event.preventDefault).toHaveBeenCalled();
    expect(http.get).toHaveBeenCalledTimes(1);

    type('jan');
    component.reset();
    expect(component.query()).toBe('');

    component.close();
    component.onDocumentKeydown(key('K', { metaKey: true }));
    expect(component.visible()).toBe(true);
    component.onDocumentKeydown(key('k'));
    expect(http.get).toHaveBeenCalledTimes(1);
  });
});
