import { TestBed } from '@angular/core/testing';
import { LOCALE_ID, signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { YearInReviewComponent } from './year-in-review.component';
import { YearInReviewService } from './services/year-in-review.service';
import { YearInReviewDto, YearInReviewStatusDto } from '../../core/models/year-in-review.model';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';

registerLocaleData(localeNl);

describe('YearInReviewComponent', () => {
  const review = (overrides: Partial<YearInReviewDto> = {}): YearInReviewDto => ({
    year: 2026, displayName: 'Sanne', totalOrders: 40, totalItems: 120, totalSpent: 180.5, totalTopUp: 200,
    activeDays: 31, topProducts: [
      { name: 'Cola', items: 60, spent: 60, imageUrl: null },
      { name: 'Bier', items: 40, spent: 80 },
      { name: 'Chips', items: 20, spent: 20 },
    ],
    longestStreak: 4, longestStreakFrom: '2026-03-06', longestStreakTo: '2026-03-09',
    busiestEvening: { date: '2026-03-07', items: 12, spent: 18 }, eventsAttended: 6,
    bestQuote: { id: 'q1', text: 'Wie heeft de sleutel?', votes: 9 }, rank: 3, rankOf: 42, ...overrides,
  });

  let status: YearInReviewStatusDto;
  let data: YearInReviewDto;
  let service: { getStatus: ReturnType<typeof vi.fn>; getReview: ReturnType<typeof vi.fn> };

  function render(options: { embedded?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [YearInReviewComponent],
      providers: [
        provideRouter([]),
        { provide: LOCALE_ID, useValue: 'nl-NL' },
        { provide: YearInReviewService, useValue: service },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles: ['User'] }) } },
        { provide: EmbeddedService, useValue: { isEmbedded: options.embedded ?? false } },
      ],
    });
    const fixture = TestBed.createComponent(YearInReviewComponent);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: { nativeElement: unknown }) => fixture.nativeElement as HTMLElement;
  const kinds = (fixture: ReturnType<typeof render>) => fixture.componentInstance.cards().map(c => c.kind);

  beforeEach(() => {
    status = { available: true, year: 2026, liveOn: '2026-12-20', availableUntil: '2027-02-17', isPreview: false };
    data = review();
    service = { getStatus: vi.fn(() => of(status)), getReview: vi.fn(() => of(data)) };
  });

  it('loads the review of the status year and starts on the intro', () => {
    const fixture = render();
    expect(service.getReview).toHaveBeenCalledWith(2026);
    expect(kinds(fixture)).toEqual(['intro', 'totals', 'favourite', 'streak', 'busiest', 'events', 'quote', 'rank', 'outro']);
    expect(el(fixture).textContent).toContain('Jouw 2026 bij SSSKL');
    expect(el(fixture).textContent).toContain('Hoi Sanne!');
  });

  it('skips the cards without data, and shows an empty card without orders', () => {
    data = review({ totalItems: 0, totalOrders: 0, topProducts: [], busiestEvening: null, rank: null, bestQuote: null, eventsAttended: 0 });
    const fixture = render();
    expect(kinds(fixture)).toEqual(['intro', 'empty', 'outro']);
  });

  it('moves with the buttons, the arrow keys and a swipe, within bounds', () => {
    const fixture = render();
    const component = fixture.componentInstance;
    component.previous();
    expect(component.index()).toBe(0);

    component.next();
    expect(component.index()).toBe(1);

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    expect(component.index()).toBe(2);
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    expect(component.index()).toBe(1);

    component.pointerDown({ clientX: 300 } as PointerEvent);
    component.pointerUp({ clientX: 200 } as PointerEvent);
    expect(component.index()).toBe(2);
    component.pointerDown({ clientX: 100 } as PointerEvent);
    component.pointerUp({ clientX: 200 } as PointerEvent);
    expect(component.index()).toBe(1);
    // A tap is no swipe.
    component.pointerDown({ clientX: 100 } as PointerEvent);
    component.pointerUp({ clientX: 110 } as PointerEvent);
    expect(component.index()).toBe(1);

    component.go(99);
    expect(component.index()).toBe(8);
  });

  it('renders every card', () => {
    const fixture = render();
    const texts: string[] = [];
    for (let i = 0; i < fixture.componentInstance.cards().length; i++) {
      fixture.componentInstance.go(i);
      fixture.detectChanges();
      texts.push(el(fixture).querySelector('section.card')?.textContent ?? '');
    }
    expect(texts[1]).toContain('120');
    expect(texts[1]).toContain('31 verschillende avonden');
    expect(texts[2]).toContain('Cola');
    expect(texts[2]).toContain('2. Bier');
    expect(texts[3]).toContain('6 maart');
    expect(texts[4]).toContain('zaterdag 7 maart');
    expect(texts[5]).toContain('evenementen waar je bij was');
    expect(texts[6]).toContain('Wie heeft de sleutel?');
    expect(texts[6]).toContain('9 stemmen');
    expect(texts[7]).toContain('#3');
    expect(texts[7]).toContain('van 42 leden');
    expect(texts[8]).toContain('Tot volgend jaar!');
  });

  it('marks the current segment', () => {
    const fixture = render();
    fixture.componentInstance.go(2);
    fixture.detectChanges();
    const segments = el(fixture).querySelectorAll('button.segment');
    expect(segments.length).toBe(9);
    expect(segments[2].getAttribute('aria-current')).toBe('step');
    (segments[5] as HTMLButtonElement).click();
    expect(fixture.componentInstance.index()).toBe(5);
  });

  it('shows the preview note to admins before the go-live day', () => {
    status = { ...status, isPreview: true };
    const fixture = render();
    expect(el(fixture).querySelector('.preview-note')?.textContent).toContain('zondag 20 december');
  });

  it('asks for a go-live day in the preview note when none is set', () => {
    status = { ...status, isPreview: true, liveOn: null };
    const fixture = render();
    expect(el(fixture).querySelector('.preview-note')?.textContent).toContain('Globale instellingen');
  });

  it('says when it isn\'t available, with the go-live day when it is still to come', () => {
    status = { available: false, year: 2099, liveOn: '2099-12-20', isPreview: false };
    const fixture = render();
    expect(service.getReview).not.toHaveBeenCalled();
    expect(el(fixture).textContent).toContain('Het jaaroverzicht van 2099 verschijnt op');

    TestBed.resetTestingModule();
    status = { available: false, isPreview: false };
    expect(el(render()).textContent).toContain('Het jaaroverzicht is er nu niet.');
  });

  it('says so when the review fails to load', () => {
    service.getReview = vi.fn(() => throwError(() => new Error('x')));
    expect(el(render()).textContent).toContain('kon niet worden geladen');
  });

  it('builds the share picture texts from the highlights', () => {
    const texts = render().componentInstance.shareTexts(data);
    expect(texts.title).toBe('Mijn 2026');
    expect(texts.name).toBe('Sanne');
    expect(texts.stats.map(s => s.value)).toEqual(['120', '31', 'Cola', '4 avonden', '6', '#3 van 42']);
  });

  it('leaves out the favourite and rank without orders', () => {
    const texts = render().componentInstance.shareTexts(review({ topProducts: [], rank: null, longestStreak: 1 }));
    expect(texts.stats.map(s => s.label)).toEqual(['Producten', 'Avonden', 'Langste reeks', 'Evenementen']);
    expect(texts.stats[2].value).toBe('1 avond');
  });

  it('offers sharing when the browser can share files, and downloads otherwise', async () => {
    const fixture = render();
    const component = fixture.componentInstance;
    const share = vi.fn(() => Promise.resolve());
    Object.assign(navigator, { canShare: vi.fn(() => true), share });
    component.shareBlob.set(new Blob(['x'], { type: 'image/png' }));
    component.shareUrl.set('blob:fake');
    expect(component.canShare()).toBe(true);
    await component.share();
    expect(share).toHaveBeenCalledWith(expect.objectContaining({ title: 'Jaaroverzicht 2026' }));

    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    component.download();
    expect(click).toHaveBeenCalled();
    click.mockRestore();
    Object.assign(navigator, { canShare: undefined, share: undefined });
  });

  it('shows the picture with a hint inside the app', () => {
    const fixture = render({ embedded: true });
    const component = fixture.componentInstance;
    component.shareBlob.set(new Blob(['x'], { type: 'image/png' }));
    component.shareUrl.set('blob:fake');
    component.go(8);
    fixture.detectChanges();
    expect(el(fixture).querySelector('img.share-preview')?.getAttribute('alt')).toBe('Jaaroverzicht 2026 van Sanne');
    expect(el(fixture).textContent).toContain('Houd de afbeelding ingedrukt');
    expect(el(fixture).querySelector('.download-button')).toBeNull();
  });
});
