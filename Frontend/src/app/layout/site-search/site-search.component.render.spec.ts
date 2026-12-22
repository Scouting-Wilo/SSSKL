import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { SEARCH_DEBOUNCE_MS, SiteSearchComponent } from './site-search.component';
import { SiteSearchService } from './site-search.service';
import { AuthService } from '../../core/auth/auth.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { SearchResultsDto } from '../../core/models/search.model';

describe('SiteSearchComponent (rendered)', () => {
  let fixture: ComponentFixture<SiteSearchComponent>;
  let component: SiteSearchComponent;
  let search: { search: ReturnType<typeof vi.fn>; openRequests: ReturnType<typeof signal<number>> };
  let router: { navigate: ReturnType<typeof vi.fn>; navigateByUrl: ReturnType<typeof vi.fn> };
  let drawer: { open: ReturnType<typeof vi.fn> };

  const results: SearchResultsDto = {
    query: 'jan',
    members: [
      { id: 'u1', userName: 'jan', fullName: 'Jan Jansen', profilePictureUrl: '/api/v1/blob/jan.jpg' },
      { id: 'u2', userName: 'janneke', fullName: 'Janneke', profilePictureUrl: null },
    ],
    events: [
      {
        id: 'e1',
        title: 'Jantjes feest',
        startDateTime: '2027-01-01T18:00:00Z',
        endDateTime: '2027-01-01T20:00:00Z',
        locationName: 'Clubhuis',
      },
    ],
    quotes: [{ id: 'q1', snippet: 'Jan zei', dateSaid: '2026-01-01T00:00:00Z' }],
    products: [{ id: 'p1', name: 'Jandrink', price: 1.5 }],
  };

  const dialog = () => document.querySelector('.p-dialog') as HTMLElement | null;
  const input = () => document.querySelector<HTMLInputElement>('input[role="combobox"]')!;
  const options = () => Array.from(document.querySelectorAll<HTMLElement>('[role="option"]'));

  function typeInto(value: string) {
    const el = input();
    el.value = value;
    el.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(SEARCH_DEBOUNCE_MS);
    fixture.detectChanges();
  }

  function openDialog() {
    fixture.nativeElement.querySelector('button').click();
    fixture.detectChanges();
  }

  beforeEach(() => {
    vi.useFakeTimers();
    search = { search: vi.fn(() => of(results)), openRequests: signal(0) };
    router = { navigate: vi.fn(), navigateByUrl: vi.fn() };
    drawer = { open: vi.fn() };

    TestBed.configureTestingModule({
      imports: [SiteSearchComponent, NoopAnimationsModule],
      providers: [
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles: ['User'] }) } },
        { provide: SiteSearchService, useValue: search },
        { provide: Router, useValue: router },
        { provide: UserProfileDrawerService, useValue: drawer },
        { provide: HttpClient, useValue: { get: vi.fn(() => of({ items: [] })) } },
      ],
    });
    fixture = TestBed.createComponent(SiteSearchComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
    vi.useRealTimers();
  });

  it('renders a labelled search button that opens the dialog with a hint', () => {
    const button: HTMLButtonElement = fixture.nativeElement.querySelector('button');
    expect(button.getAttribute('aria-label')).toBe(component.t().site_search_open);
    expect(dialog()).toBeNull();

    openDialog();

    expect(dialog()).not.toBeNull();
    expect(input().getAttribute('aria-expanded')).toBe('false');
    expect(dialog()!.textContent).toContain(component.t().site_search_hint);
  });

  it('focuses the input when the dialog shows', () => {
    openDialog();
    component.focusInput();
    expect(document.activeElement).toBe(input());
  });

  it('renders the results grouped, with pictures, icons, dates, details and prices', () => {
    openDialog();
    typeInto('jan');

    const groups = Array.from(document.querySelectorAll('[role="group"]'));
    expect(groups.map((g) => g.getAttribute('aria-labelledby'))).toEqual([
      'site-search-group-member',
      'site-search-group-event',
      'site-search-group-quote',
      'site-search-group-product',
    ]);
    expect(document.getElementById('site-search-group-member')!.textContent!.trim()).toBe(
      component.t().site_search_group_member,
    );

    const rows = options();
    expect(rows).toHaveLength(5);
    expect(rows[0].querySelector('img')).not.toBeNull();
    expect(rows[1].querySelector('img')).toBeNull();
    expect(rows[1].querySelector('i')).not.toBeNull();
    expect(rows[0].getAttribute('aria-selected')).toBe('true');
    expect(rows[0].classList).toContain('site-search-active');
    expect(rows[2].textContent).toContain('2027');
    expect(rows[2].textContent).toContain('Clubhuis');
    expect(rows[4].textContent).toMatch(/1[.,]50/);
    expect(input().getAttribute('aria-expanded')).toBe('true');
    expect(input().getAttribute('aria-activedescendant')).toBe('site-search-option-0');
    expect(document.querySelector('[role="status"]')!.textContent).toContain('5');
  });

  it('follows the mouse and opens a clicked result', () => {
    openDialog();
    typeInto('jan');

    options()[2].dispatchEvent(new MouseEvent('mousemove'));
    fixture.detectChanges();
    expect(component.activeIndex()).toBe(2);
    expect(options()[2].getAttribute('aria-selected')).toBe('true');

    options()[0].click();
    expect(drawer.open).toHaveBeenCalledWith('u1');
    expect(component.visible()).toBe(false);
  });

  it('moves with the arrow keys in the input and scrolls the active option into view', () => {
    openDialog();
    typeInto('jan');
    const scroll = vi.fn();
    Element.prototype.scrollIntoView = scroll;

    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();

    expect(component.activeIndex()).toBe(1);
    expect(scroll).toHaveBeenCalledWith({ block: 'nearest' });
    expect(input().getAttribute('aria-activedescendant')).toBe('site-search-option-1');
  });

  it('says so when nothing is found', () => {
    search.search.mockReturnValue(of({ query: 'zz', members: [], events: [], quotes: [], products: [] }));
    openDialog();
    typeInto('zzz');

    expect(options()).toHaveLength(0);
    expect(dialog()!.textContent).toContain('Niets gevonden voor "zzz".');
  });

  it('ignores keys without results, and Enter with nothing to open', () => {
    search.search.mockReturnValue(of({ query: 'zz', members: [], events: [], quotes: [], products: [] }));
    openDialog();
    typeInto('zzz');
    const enter = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });

    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }));
    input().dispatchEvent(enter);

    expect(component.activeIndex()).toBe(0);
    expect(component.activeOptionId()).toBeNull();
    expect(enter.defaultPrevented).toBe(false);
  });

  it('opens a page result by its link', () => {
    component.select({ kind: 'page', id: '/events', label: 'Evenementen', link: '/events' });
    expect(router.navigateByUrl).toHaveBeenCalledWith('/events');
    component.select({ kind: 'page', id: 'x', label: 'Zonder link' });
    expect(router.navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('labels every group', () => {
    const t = component.t();
    expect(component.groupLabel('page')).toBe(t.site_search_group_page);
    expect(component.groupLabel('member')).toBe(t.site_search_group_member);
    expect(component.groupLabel('event')).toBe(t.site_search_group_event);
    expect(component.groupLabel('quote')).toBe(t.site_search_group_quote);
    expect(component.groupLabel('product')).toBe(t.site_search_group_product);
  });

  it('focuses the input when Ctrl+K is pressed while the dialog is open', () => {
    openDialog();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true }));
    expect(component.visible()).toBe(true);
    expect(document.activeElement).toBe(input());
  });
});
